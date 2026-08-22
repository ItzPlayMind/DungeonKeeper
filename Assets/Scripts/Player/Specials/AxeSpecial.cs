using System.Collections;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using static DescriptionCreator;

public class AxeSpecial : AbstractSpecial
{
    [SerializeField] private int returnDamage = 5;
    [SerializeField] private float returnDamageMultiplier = 0.5f;
    [SerializeField] private NetworkObject axePrefab;
    [SerializeField] private float axeSpeed = 5;
    [SerializeField] private float axeReturnSpeed = 50;
    [SerializeField] private float axeDistance = 5;
    [DescriptionCreator.DescriptionVariable("white")]
    private int slowDuration = 2;
    [DescriptionCreator.DescriptionVariable("white")]
    private int slowAmount = 25;
    [DescriptionCreator.DescriptionVariable("white")]
    [SerializeField] private int cDReduce = 2;
    Vector2 mouseWorldPos;
    Vector2 originalPos;
    [SerializeField] Rigidbody2D axe;
    bool returning = false;
    private int targetsHit = 0;
    private bool isDestroyed = false;

    [DescriptionVariable(detail = "{BaseReturnDamage} + Special Damage * {returnDamageMultiplier}")]
    private int ReturnDamage { get => returnDamage + (int)(characterStats.stats.specialDamage.Value * returnDamageMultiplier); }

    [DescriptionVariable]
    private int BaseReturnDamage { get => returnDamage; }
    //public override bool CanMoveWhileUsing() => true;

    protected override void _OnSpecialFinish(PlayerController controller)
    {
        isDestroyed = false;
        SpawnAxeServerRPC(OwnerClientId, gameObject.layer);
    }

    [ServerRpc]
    private void SpawnAxeServerRPC(ulong owner, int layer)
    {
        var networkObject = Instantiate(axePrefab, transform.position, Quaternion.identity);
        networkObject.SpawnWithOwnership(owner);
        SpawnAxeClientRPC(networkObject.NetworkObjectId, layer);
    }

    [ClientRpc]
    private void SpawnAxeClientRPC(ulong id, int layer)
    {
        if (!IsLocalPlayer)
            return;
        var axeNetwork = NetworkManager.Singleton.SpawnManager.SpawnedObjects[id];
        axeNetwork.GetComponentInChildren<SpriteRenderer>().material = GameManager.instance.UNLIT_MATERIAL;
        axeNetwork.gameObject.layer = layer;
        axe = axeNetwork.GetComponent<Rigidbody2D>();
        Vector2 dir = (mouseWorldPos - (Vector2)transform.position).normalized;
        var projectile = axe.GetComponent<Projectile>();
        projectile.onCollisionEnter += (GameObject collider, ref bool _) =>
        {
            if (collider == gameObject)
                return;
            if (controller.TeamController.HasSameTeam(collider.gameObject)) return;
            if (collider.tag == "Special") return;
            var stats = collider.GetComponent<CharacterStats>();
            if (stats != null)
            {
                if(!returning)
                    DealDamage(stats, Damage, axe.velocity.normalized * 10);
                else
                    DealDamage(stats, ReturnDamage, axe.velocity.normalized * 3);
                targetsHit++;
                if (!HasUpgradeUnlocked(0))
                {
                    if (!returning)
                        axe.velocity = Vector2.zero;
                    returning = true;
                    projectile.ResetHits();
                }
                if (HasUpgradeUnlocked(1))
                {
                    var effectManager = stats.GetComponent<EffectManager>();
                    if(effectManager != null)
                    {
                        if (effectManager.HasEffect("slow"))
                        {
                            effectManager.EndEffect("slow");
                            effectManager.AddEffect("stunned", slowDuration, slowAmount, characterStats);
                        }
                        else
                        {
                            effectManager.AddEffect("slow", slowDuration, slowAmount, characterStats);
                        }
                    }
                }
            }
            else
            {
                if (!returning)
                    axe.velocity = Vector2.zero;
                returning = true;
                projectile.ResetHits();
            }
        };
        axe.AddForce(dir * axeSpeed, ForceMode2D.Impulse);
    }

    protected override void _Update()
    {
        if (!IsLocalPlayer)
            return;
        if (axe == null)
            return;
        if (Vector2.Distance(axe.transform.position, originalPos) > axeDistance)
        {
            returning = true;
            axe.GetComponent<Projectile>().ResetHits();
            axe.velocity = Vector2.zero;
        }
        if (returning && !isDestroyed)
        {
            var dir = (transform.position - axe.transform.position).normalized;
            axe.velocity = dir * axeReturnSpeed;
            if (Vector2.Distance(axe.transform.position, transform.position) <= 0.2)
            {
                StartCooldown();
                if (HasUpgradeUnlocked(2))
                {
                    ReduceCooldown(targetsHit * cDReduce);
                }
                targetsHit = 0;
                isDestroyed = true;
                DespawnAxeServerRPC(axe.GetComponent<NetworkObject>().NetworkObjectId);
            }
        }
    }

    [ServerRpc]
    private void DespawnAxeServerRPC(ulong id)
    {
        Destroy(NetworkManager.Singleton.SpawnManager.SpawnedObjects[id].gameObject);
    }

    protected override void _OnSpecialPress(PlayerController controller)
    {
        Use();
        isUsing = false;
        returning = false;
        originalPos = transform.position;
        this.mouseWorldPos = Camera.main.ScreenToWorldPoint(InputManager.Instance.MousePosition);
    }
}
