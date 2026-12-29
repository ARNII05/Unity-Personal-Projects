using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Unity.Netcode;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public bool IsGameStarted { get; private set; } = false;

    public bool gameEnded = false;

    public float gameTime = 0;

    private Player player;

    public void Init(Player player)
    {
        this.player = player;
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public void Update()
    {
        if (player == null)
            return;

        if (gameEnded || !player.IsServer || !IsGameStarted)
            return;

        gameTime += Time.deltaTime;
    }

    public bool TryStartGame()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer ||
            IsGameStarted)
            return false;

        PlayerManager playerManager = PlayerManager.Instance;
        
        if (playerManager == null || !playerManager.ArePlayersRegistered ||
            !playerManager.ArePlayersMapReady)
            return false;

        Player serverPlayer = playerManager.ServerPlayer;
        Player clientPlayer = playerManager.ClientPlayer;

        if (serverPlayer == null || clientPlayer == null ||
            serverPlayer.Role.Value == PlayerRole.None ||
            clientPlayer.Role.Value == PlayerRole.None)
            return false;

        MarkGameStarted();

        serverPlayer.PrepareStartingItemsOnServer();
        clientPlayer.PrepareStartingItemsOnServer();

        clientPlayer.GiveStartingItemClientRpc(
            clientPlayer.inventory.Items.Select(item => item.Item).ToArray(),
            clientPlayer.inventory.Items.Select(item => item.Amount).ToArray());

        serverPlayer.StartGameClientRpc();
        clientPlayer.StartGameClientRpc();

        serverPlayer.State.Value = PlayerState.Normal;
        clientPlayer.State.Value = PlayerState.Normal;

        return true;
    }
    
    private void MarkGameStarted()
    {
        IsGameStarted = true;
    }
}
