using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using static DebugConsole;
using static Lobby;

public class DelveGameManager : GameManager
{
    private NetworkVariable<Phase> phase = new NetworkVariable<Phase>(Phase.Battle);

    [SerializeField] private CardSelection cardSelection;
    private enum Phase
    {
        Battle,
        GameOver
    }

    private int playersAlive = 0;

    [SerializeField] private Transform[] playerSpawns;
    [SerializeField] private Transform[] chestSpawns;
    [SerializeField] private Animator uiAnimator;
    [SerializeField] private Cinemachine.CinemachineVirtualCamera lastKillCamera;

    public CardSelection CardSelection { get => cardSelection; }

    public override void OnNetworkSpawn()
    {
        DebugConsole.OnCommand((Command command) =>
        {
            if (command.args.Length != 2) return;
            Card card = CardRegistry.Instance.GetByID(command.args[1]);
            if (card == null) return;
            AddCardToPlayer(card);
            Debug.Log("Card added");
        }, "card", "add");

        base.OnNetworkSpawn();
    }
    protected override void Update()
    {
        base.Update();
    }

    protected override void OnPlayerSpawned(NetworkObject player)
    {
        ResetTeamForPlayerClientRpc(player.NetworkObjectId);
        var stats = player.GetComponent<PlayerStats>();
        stats.OnServerDeath += (id) =>
        {
            playersAlive--;
            CheckForEndOfGame(id);
        };
    }

    [ClientRpc]
    private void ResetTeamForPlayerClientRpc(ulong uid)
    {
        var player = NetworkManager.Singleton.SpawnManager.SpawnedObjects[uid];
        player.GetComponent<TeamController>()?.SetTeam(Team.Solo);
    }

    protected override void OnServerSetupFinished()
    {
        if (IsServer)
            SpawnAllPlayersInArena();
    }

    private void CheckForEndOfGame(ulong lastID)
    {
        StartCoroutine(BattlePhaseEnd(lastID));
    }

    private IEnumerator BattlePhaseEnd(ulong id)
    {
        ShowLastKillClientRPC(id);
        yield return new WaitForSeconds(4f * Time.timeScale);
        phase.Value = Phase.GameOver;
        Win(Team.None);
    }

    [ClientRpc]
    private void ShowLastKillClientRPC(ulong lastID)
    {
        lastKillCamera.gameObject.SetActive(true);
        var networkObject = NetworkManager.Singleton.SpawnManager.SpawnedObjects[lastID];
        lastKillCamera.Follow = networkObject.transform;
        Time.timeScale = 0.5f;
    }

    private void SpawnAllPlayersInArena()
    {
        var spawns = playerSpawns.ToList();
        for (int i = 0; i < Lobby.Instance.PlayerCount; i++)
        {
            var id = NetworkManager.Singleton.ConnectedClientsIds[i];
            int random = UnityEngine.Random.Range(0,spawns.Count);
            var location = spawns[random].position;
            SpawnPlayerOnPositionClientRpc(location, new ClientRpcParams() { Send = new ClientRpcSendParams() { TargetClientIds = new ulong[] { id } } });
            spawns.RemoveAt(random);
        }
    }

    [ClientRpc]
    private void SpawnPlayerOnPositionClientRpc(Vector3 pos, ClientRpcParams param)
    {
        var player = NetworkManager.Singleton.LocalClient.PlayerObject;
        player.transform.position = pos;
    }

    public void AddCardToPlayer(Card card)
    {
        AddCardToPlayerServerRPC(card.ID, PlayerController.LocalPlayer.NetworkObjectId);
    }

    [ServerRpc(RequireOwnership = false)]
    private void AddCardToPlayerServerRPC(string cardID, ulong player)
    {
        AddCardToPlayerClientRPC(cardID, player);
    }

    [ClientRpc]
    private void AddCardToPlayerClientRPC(string cardID, ulong playerID)
    {
        var card = CardRegistry.Instance.GetByID(cardID);
        var player = NetworkManager.Singleton.SpawnManager.SpawnedObjects[playerID].GetComponent<CharacterStats>();
        card.Select(player);
    }
}
