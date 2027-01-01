using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

public class PlayerManager : MonoBehaviour
{
    private static PlayerManager instance;
    public static PlayerManager Instance => instance;

    private readonly List<Player> players = new();
    private readonly HashSet<ulong> readyPlayers = new();
    private readonly HashSet<ulong> mapReadyPlayers = new();
    private bool playerNamesRequested;
    private MapManager subscribedMapManager;

    [SerializeField] private Vector3 serverPlayerScenePosition;

    [SerializeField] private Vector3 clientPlayerScenePosition;

    public IReadOnlyList<Player> Players => players;
    public Player ServerPlayer { get; private set; }
    public Player ClientPlayer { get; private set; }
    public int PlayerCount => players.Count;
    public bool ArePlayersRegistered => players.Count == 2 && ServerPlayer != null && ClientPlayer != null;
    public bool ArePlayersMapReady =>
        ArePlayersRegistered &&
        MapManager.Instance != null &&
        MapManager.Instance.IsMapReady &&
        mapReadyPlayers.Contains(ServerPlayer.OwnerClientId) &&
        mapReadyPlayers.Contains(ClientPlayer.OwnerClientId);

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }

        instance = this;
    }

    private void OnEnable()
    {
        SubscribeToMapManager();
    }

    private void Start()
    {
        SubscribeToMapManager();
    }

    private void OnDisable()
    {
        if (subscribedMapManager != null)
            subscribedMapManager.OnChestOpened -= RefreshPlayerChestVisuals;

        subscribedMapManager = null;
    }

    private void SubscribeToMapManager()
    {
        MapManager mapManager = MapManager.Instance;
        if (!isActiveAndEnabled || mapManager == null || subscribedMapManager == mapManager)
            return;

        if (subscribedMapManager != null)
            subscribedMapManager.OnChestOpened -= RefreshPlayerChestVisuals;

        subscribedMapManager = mapManager;
        subscribedMapManager.OnChestOpened += RefreshPlayerChestVisuals;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }

    public bool RegisterPlayer(Player player)
    {
        if (player == null || !player.IsSpawned || NetworkManager.Singleton == null ||
            players.Count >= 2 || GetPlayerById(player.OwnerClientId) != null)
            return false;

        players.Add(player);

        if (player.OwnerClientId == NetworkManager.ServerClientId)
            ServerPlayer = player;
        else
            ClientPlayer = player;

        string fallbackName = GameLocalization.Get(
            LocalizationKeys.UITable,
            player.OwnerClientId == NetworkManager.ServerClientId
                ? LocalizationKeys.Role.PlayerOne
                : LocalizationKeys.Role.PlayerTwo);
        string waitingName = GameLocalization.Get(
            LocalizationKeys.UITable,
            LocalizationKeys.Role.WaitingPlayer);

        player.name = player.IsOwner
            ? PlayerPrefs.GetString("PlayerName", fallbackName)
            : waitingName;

        if (RoleSelectorUI.Instance != null)
            RoleSelectorUI.Instance.RefreshPlayers();

        RequestPlayerNamesIfReady();
        TryGenerateMapWhenPlayersAreRegistered();
        return true;
    }

    private void TryGenerateMapWhenPlayersAreRegistered()
    {
        if (NetworkManager.Singleton == null ||
            !NetworkManager.Singleton.IsServer ||
            !ArePlayersRegistered)
            return;

        MapManager mapManager = MapManager.Instance;

        if (mapManager == null || mapManager.IsMapReady)
            return;

        mapManager.MakeRandomMap();
    }

    public bool UnregisterPlayer(Player player)
    {
        if (player == null)
            return false;

        readyPlayers.Remove(player.OwnerClientId);

        if (!players.Remove(player))
            return false;

        mapReadyPlayers.Clear();

        if (ServerPlayer == player)
            ServerPlayer = null;

        if (ClientPlayer == player)
            ClientPlayer = null;

        playerNamesRequested = false;

        if (RoleSelectorUI.Instance != null)
            RoleSelectorUI.Instance.RefreshPlayers();

        return true;
    }

    public bool RegisterPlayerMapReady(Player player, ulong senderClientId)
    {
        if (player == null || !player.IsServer || !player.IsSpawned ||
            !players.Contains(player) || senderClientId != player.OwnerClientId ||
            MapManager.Instance == null || !MapManager.Instance.IsMapReady)
            return false;

        bool wasAdded = mapReadyPlayers.Add(senderClientId);
        if (wasAdded && RoleSelectorUI.Instance != null)
            RoleSelectorUI.Instance.RefreshPlayers();

        return wasAdded;
    }

    public void ResetMapReadyPlayers()
    {
        mapReadyPlayers.Clear();
    }

    public void RegisterPlayerReady(Player player)
    {
        if (player == null || !player.IsServer || !player.IsSpawned)
            return;

        readyPlayers.Add(player.OwnerClientId);
        RequestPlayerNamesIfReady();
    }

    private void RequestPlayerNamesIfReady()
    {
        if (playerNamesRequested || !ArePlayersRegistered)
            return;

        foreach (Player player in players)
            if (player == null || !player.IsServer || !readyPlayers.Contains(player.OwnerClientId))
                return;

        playerNamesRequested = true;
        foreach (Player player in players)
            player.RequestPlayerNameRpc();
    }

    public Player GetPlayerById(ulong clientId)
    {
        foreach (Player player in players)
            if (player != null && player.OwnerClientId == clientId)
                return player;

        return null;
    }

    public Player GetLocalPlayer()
    {
        foreach (Player player in players)
            if (player != null && player.IsOwner)
                return player;

        return null;
    }

    public Player GetOtherPlayer(Player player)
    {
        if (player == null || !players.Contains(player))
            return null;

        foreach (Player other in players)
            if (other != null && other != player)
                return other;

        return null;
    }

    public void RefreshPlayerChestVisuals(Vector2Int position)
    {
        foreach (Player player in Players)
            player?.RefreshChestVisuals(position);
    }

    public bool InitializePlayerScenePositions()
    {
        if (!ArePlayersRegistered || NetworkManager.Singleton == null)
            return false;

        ServerPlayer.transform.position = serverPlayerScenePosition;
        ClientPlayer.transform.position = clientPlayerScenePosition;
        return true;
    }

    public bool SetPlayersMapPosition(Vector2Int position)
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer ||
            !ArePlayersRegistered)
            return false;

        foreach (Player player in Players)
        {
            if (player == null)
                return false;

            player.NetworkMapPos.Value = position;
        }

        return true;
    }
}