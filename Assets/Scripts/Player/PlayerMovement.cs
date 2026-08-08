using System;
using System.Collections.Generic;
using System.Data.SqlTypes;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Server-authoritative player movement with client-side prediction and reconciliation.
///
/// Flow:
///   1. Local client captures input, runs prediction, enqueues it, and sends it to the server via RPC.
///   2. Server applies the same physics logic and broadcasts the resulting authoritative state.
///   3. Local client reconciles: it replays unacknowledged inputs on top of the last confirmed
///      server state. If the error exceeds a threshold it snaps; otherwise it smoothly interpolates.
///
/// Remote clients receive the authoritative state and interpolate toward it.
/// </summary>
public class PlayerMovement : NetworkBehaviour
{
    // -------------------------------------------------------------------------
    // Inspector
    // -------------------------------------------------------------------------
    [SerializeField] private float attackingSpeedMultiplier = 0.1f;

    [Header("Movement Feel")]
    [SerializeField] private float accelerationRate = 12f;
    [SerializeField] private float decelerationRate = 18f; // higher = stops faster, less "ice"
    [Header("Reconciliation")]
    [Tooltip("Positional error (in units) below which we smoothly correct rather than snap.")]
    [SerializeField] private float reconcileSnapThreshold = 2f;
    [Tooltip("How quickly the predicted position smoothly corrects toward the server position (units/s).")]
    [SerializeField] private float reconcileLerpSpeed = 20f;

    [Header("Remote Interpolation")]
    [Tooltip("How quickly remote clients interpolate toward the latest server state.")]
    [SerializeField] private float remoteInterpSpeed = 15f;

    // -------------------------------------------------------------------------
    // Component references
    // -------------------------------------------------------------------------
    private PlayerAttack attack;
    private AbstractSpecial special;
    private Rigidbody2D rb;
    private PlayerStats stats;

    // -------------------------------------------------------------------------
    // Stagger state (replicated via server)
    // -------------------------------------------------------------------------
    private float speedAfterDamage = 1f;
    private float staggerTime = 0f;

    public bool canMove =>
        (special != null && !special.isUsing) ||
        (special != null && special.isUsing && special.CanMoveWhileUsing());

    // -------------------------------------------------------------------------
    // External force (knockback, abilities, etc.)
    // Queue forces here instead of calling rb.AddForce directly from other systems.
    // -------------------------------------------------------------------------
    private Vector2 pendingExternalForce = Vector2.zero;

    /// <summary>
    /// Call this from any external system (knockback, explosions, abilities) instead of rb.AddForce.
    /// Forces are consumed on the next tick and sent to the server deterministically.
    /// </summary>
    public void AddExternalForce(Vector2 force)
    {
        pendingExternalForce = force;
    }

    // -------------------------------------------------------------------------
    // Prediction / reconciliation
    // -------------------------------------------------------------------------

    /// <summary>One buffered client input frame.</summary>
    private struct InputFrame : INetworkSerializable
    {
        public uint Tick;
        public Vector2 MoveInput;
        public bool IsAttacking;
        public bool IsUsingSpecial;
        public float SpeedAfterDamage;
        public Vector2 ExternalForce; // Knockback, abilities, etc.
        public bool CanMove;
        public float Speed;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Tick);
            serializer.SerializeValue(ref MoveInput);
            serializer.SerializeValue(ref SpeedAfterDamage);
            serializer.SerializeValue(ref ExternalForce);
            serializer.SerializeValue(ref IsAttacking);
            serializer.SerializeValue(ref IsUsingSpecial);
            serializer.SerializeValue(ref CanMove);
            serializer.SerializeValue(ref Speed);
        }

        public override string ToString()
        {
            string result = "";
            result += Tick + "\n";
            result += MoveInput + "\n";
            result += IsAttacking + "\n";
            result += IsUsingSpecial + "\n";
            result += SpeedAfterDamage + "\n";
            result += ExternalForce + "\n";
            result += CanMove + "\n";
            result += Speed + "\n";
            return result;
        }
    }

    /// <summary>Authoritative state snapshot sent from server to owning client.</summary>
    private struct StateSnapshot : INetworkSerializable
    {
        public uint LastProcessedTick;
        public Vector2 Position;
        public Vector2 Velocity;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref LastProcessedTick);
            serializer.SerializeValue(ref Position);
            serializer.SerializeValue(ref Velocity);
        }

        public override string ToString()
        {
            string result = "";
            result += LastProcessedTick + "\n";
            result += Position + "\n";
            result += Velocity + "\n";
            return result;
        }
    }

    // Ring buffer of unacknowledged inputs kept for replay.
    private readonly Queue<InputFrame> pendingInputs = new Queue<InputFrame>();
    private uint currentTick = 0;

    // Latest state confirmed by the server.
    private StateSnapshot lastServerState;
    private bool hasServerState = false;

    // Smooth reconciliation offset (world-space correction applied on top of replayed position).
    private Vector2 reconcileOffset = Vector2.zero;

    // Remote client: target state for interpolation.
    private Vector2 remoteTargetPosition;
    private bool remoteInitialized = false; 
    private Vector2 remoteVelocity;

    // -------------------------------------------------------------------------
    // Unity lifecycle
    // -------------------------------------------------------------------------

    private void Awake()
    {
        attack = GetComponent<PlayerAttack>();
        special = GetComponent<AbstractSpecial>();
        rb = GetComponent<Rigidbody2D>();
        stats = GetComponent<PlayerStats>();
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        if (!IsServer && !IsOwner)
        {
            // Remote clients should not simulate physics; the server drives positions.
            rb.isKinematic = true;
        }
    }

    private void Update()
    {
        // Advance stagger recovery on every peer.
        if (speedAfterDamage < 1f)
            speedAfterDamage = Math.Min(1f, speedAfterDamage + Time.deltaTime / staggerTime);
    }

    private void FixedUpdate()
    {
        if (IsOwner)
            OwnerFixedUpdate();

        // Remote clients interpolate toward the server-broadcast target.
        if (!IsServer && !IsOwner && remoteInitialized)
        {
            remoteTargetPosition += remoteVelocity * Time.deltaTime;

            // ...then just smooth out small error instead of racing to catch up.
            transform.position = Vector2.Lerp(
                transform.position,
                remoteTargetPosition,
                1f - Mathf.Exp(-remoteInterpSpeed * Time.deltaTime));
        }
    }

    // -------------------------------------------------------------------------
    // Owner (local client)
    // -------------------------------------------------------------------------

    private void OwnerFixedUpdate()
    {
        if (hasServerState)
        {
            Reconcile();
            hasServerState = false;
        }

        if (reconcileOffset.sqrMagnitude > 0.0001f)
        {
            Vector2 newOffset = Vector2.MoveTowards(
                reconcileOffset, Vector2.zero, reconcileLerpSpeed * Time.fixedDeltaTime);

            // Remove only the portion of the offset we're bleeding off this frame.
            rb.position += newOffset - reconcileOffset; // negative — pulls position back toward true state
            reconcileOffset = newOffset;
        }
    }

    /// <summary>
    /// Submit movement input for this tick. Call from your input manager during FixedUpdate.
    /// </summary>
    public void Move(Vector2 input)
    {
        if (!enabled) return;
        if (!IsOwner) return;

        // Consume any pending external forces this tick.
        Vector2 externalForce = pendingExternalForce;
        pendingExternalForce = Vector2.zero;

        var frame = new InputFrame
        {
            Tick = currentTick++,
            MoveInput = input,
            IsAttacking = attack != null && attack.isAttacking,
            IsUsingSpecial = special != null && special.isUsing,
            CanMove = canMove,
            Speed = stats.stats.speed.Value,                 
            SpeedAfterDamage = speedAfterDamage,
            ExternalForce = externalForce,
        };

        // Apply locally (prediction).
        ApplyInput(frame);

        // Buffer for replay.
        pendingInputs.Enqueue(frame);

        // Prune very old inputs (safety valve).
        while (pendingInputs.Count > 128)
            pendingInputs.Dequeue();

        // Send to server.
        SubmitInputServerRpc(frame);
    }

    public void Stop()
    {
        if (!IsOwner && !IsServer) return;
        rb.velocity = Vector2.zero;
    }

    // -------------------------------------------------------------------------
    // Server RPC — receives input, runs authoritative simulation, broadcasts state
    // -------------------------------------------------------------------------

    [ServerRpc]
    private void SubmitInputServerRpc(InputFrame frame)
    {
        ApplyInput(frame);

        // Broadcast authoritative state back to the owning client.
        var state = new StateSnapshot
        {
            LastProcessedTick = frame.Tick,
            Position = rb.position,
            Velocity = rb.velocity,
        };
        if(state.Velocity != Vector2.zero)
            Debug.Log("SERVER: " + state);
        ReceiveStateClientRpc(state);

        // Broadcast position to all other clients for remote interpolation.
        BroadcastStateClientRpc(rb.position, rb.velocity);
    }

    // -------------------------------------------------------------------------
    // Client RPCs — receive server state
    // -------------------------------------------------------------------------

    /// <summary>Received by the owning client to trigger reconciliation.</summary>
    [ClientRpc]
    private void ReceiveStateClientRpc(StateSnapshot state)
    {
        if (!IsOwner) return;
        lastServerState = state;
        hasServerState = true;
    }

    /// <summary>Received by non-owning clients to update their interpolation target.</summary>
    [ClientRpc]
    private void BroadcastStateClientRpc(Vector2 position, Vector2 velocity)
    {
        if (IsOwner || IsServer) return;
        remoteTargetPosition = position;
        remoteInitialized = true;
        remoteVelocity = velocity;
    }

    // -------------------------------------------------------------------------
    // Reconciliation
    // -------------------------------------------------------------------------

    private void Reconcile()
    {
        // Discard inputs older than the last acknowledged tick.
        while (pendingInputs.Count > 0 && pendingInputs.Peek().Tick <= lastServerState.LastProcessedTick)
            pendingInputs.Dequeue();

        // Store current predicted position to measure error.
        Vector2 currentPosition = rb.position;
        Vector2 currentVelocity = rb.velocity;

        // Rewind to the server-confirmed state.
        rb.position = lastServerState.Position;
        rb.velocity = lastServerState.Velocity;

        // Replay all inputs that the server has not yet processed.
        foreach (var frame in pendingInputs)
        {
            ApplyInput(frame);
            rb.position += rb.velocity * Time.fixedDeltaTime; // manual integration — physics engine won't step per iteration here
        }

        // Only correct if there is a meaningful error.
        float error = Vector2.Distance(rb.position, currentPosition);
        if (error < 0.001f)
        {
            // Prediction was good enough — restore and skip correction.
            rb.position = currentPosition;
            rb.velocity = currentVelocity;
            return;
        }

        if (error > reconcileSnapThreshold)
            reconcileOffset = Vector2.zero;
        else
            reconcileOffset = currentPosition - rb.position;

        // Apply the full offset immediately so this frame looks unchanged visually.
        rb.position += reconcileOffset;
    }

    // -------------------------------------------------------------------------
    // Shared physics step (runs on both client for prediction and server for authority)
    // -------------------------------------------------------------------------

    private void ApplyInput(InputFrame frame)
    {
        Vector2 velocity = rb.velocity;
        Vector2 targetVelocity = Vector2.zero;

        var speed = new Vector2(frame.Speed, Mathf.Max(frame.Speed - 10f, 0f));
        if (frame.IsAttacking && !frame.IsUsingSpecial)
            speed *= attackingSpeedMultiplier;

        if (frame.CanMove && frame.MoveInput != Vector2.zero)
            targetVelocity = frame.MoveInput * frame.SpeedAfterDamage * (speed / 50) * rb.mass;

        // Accelerate faster toward input, decelerate faster to a stop — no engine drag involved.
        float rate = (targetVelocity == Vector2.zero) ? decelerationRate : accelerationRate;
        float t = 1f - Mathf.Exp(-rate * Time.fixedDeltaTime);
        velocity = Vector2.Lerp(velocity, targetVelocity, t);

        if (frame.ExternalForce != Vector2.zero)
            velocity += (frame.ExternalForce / rb.mass) * Time.fixedDeltaTime;

        rb.velocity = velocity;
    }

    // -------------------------------------------------------------------------
    // Stagger (initiated by server, replicated to clients)
    // -------------------------------------------------------------------------

    public void Stagger(float time)
    {
        if (IsServer)
        {
            ApplyStaggerClientRpc(time);
            ApplyStaggerLocally(time);
        }
    }

    [ClientRpc]
    private void ApplyStaggerClientRpc(float time) => ApplyStaggerLocally(time);

    private void ApplyStaggerLocally(float time)
    {
        speedAfterDamage = 0.01f;
        staggerTime = Mathf.Max(time, 0.001f);
    }

    // -------------------------------------------------------------------------
    // Called when the player's team is assigned (hook for external systems)
    // -------------------------------------------------------------------------
    public void OnTeamAssigned() { }
}