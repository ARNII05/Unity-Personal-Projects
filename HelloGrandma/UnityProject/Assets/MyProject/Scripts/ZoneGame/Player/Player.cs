using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(CraftingSystem))]
[RequireComponent(typeof(OtherPlayerVisual))]
[RequireComponent(typeof(PlayerNearbyObjects))]
[RequireComponent(typeof(ChestTransferSystem))]
[RequireComponent(typeof(PlayerAnimationController))]
[RequireComponent(typeof(PlayerInputHandler))]
[RequireComponent(typeof(PlayerRoleSelectionVisuals))]
public class Player : NetworkBehaviour
{
    private OtherPlayerVisual otherPlayerVisualController;
    private PlayerNearbyObjects nearbyObjects;
    private ChestTransferSystem chestTransferSystem;
    private PlayerAnimationController playerAnimationController;
    private PlayerInputHandler playerInputHandler;
    private PlayerRoleSelectionVisuals roleSelectionVisuals;
    private PauseMenuUI pauseMenuUI;

    private PlayerStats stats;

    public PlayerStats Stats => stats;
    public Chest nearbyChest => nearbyObjects.NearbyChest;
    public PlayerNearbyObjects NearbyObjects => nearbyObjects;
    public GameObject currentZone;

    public Inventory inventory = new();
    public CraftingSystem craftingSystem;
    private InventoryUI inventoryUI;
    private BuffsUI buffsUI;
    private Direction lastDirection;
    private ZoneGameControls controls;
    private WolfUI wolfUI;

    private Chest openedChest;

    private bool gameplayInitialized, gameplayInitializing;
    private Coroutine gameplayInitializationCoroutine;
    private Coroutine mapReceiveCoroutine;

    public InventoryUI GetInventoryUI() => inventoryUI;

    public HashSet<Vector2Int> discoveredZones = new();

    public event Action OnChestInventoryChanged;

    private readonly HashSet<Vector2Int> discoveredZonesStats = new();

    public PlayerState LocalState { get; private set; } = PlayerState.Normal;

    private const float forgottenCrossroadsTeleportCooldown = 60f;
    private float nextForgottenCrossroadsTeleportTime;
    private float nextLocalForgottenCrossroadsTeleportTime;
    private bool forgottenCrossroadsTeleportPending;
    private Vector2Int pendingForgottenCrossroadsTeleportPosition;
    private float pendingForgottenCrossroadsTeleportDeadline;
    private bool zoneTransitionPending;
    private bool returnToNormalPending;
    private Vector2Int pendingZonePosition;
    private Direction pendingZoneDirection;
    private float pendingZoneTransitionDeadline;

    public NetworkVariable<PlayerState> State = new(
        PlayerState.Normal,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public NetworkVariable<bool> IsWalking = new(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner
    );

    public NetworkVariable<int> NetworkDirection = new(
        0,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner
    );

    public NetworkVariable<Vector2Int> NetworkMapPos = new(
        Vector2Int.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public NetworkVariable<PlayerRole> Role = new(
        PlayerRole.None,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );


    private void Awake()
    {
        controls = new ZoneGameControls();
        craftingSystem = GetComponent<CraftingSystem>();
        otherPlayerVisualController = GetComponent<OtherPlayerVisual>();
        nearbyObjects = GetComponent<PlayerNearbyObjects>();
        chestTransferSystem = GetComponent<ChestTransferSystem>();
        playerAnimationController = GetComponent<PlayerAnimationController>();
        playerInputHandler = GetComponent<PlayerInputHandler>();
        playerInputHandler.Initialize(controls);
        roleSelectionVisuals = GetComponent<PlayerRoleSelectionVisuals>();
        stats = new PlayerStats();
    }

    private void Update()
    {
        if (IsServer &&
            forgottenCrossroadsTeleportPending &&
            Time.time >= pendingForgottenCrossroadsTeleportDeadline)
        {
            forgottenCrossroadsTeleportPending = false;
            returnToNormalPending = false;
            State.Value = PlayerState.Normal;
        }

        if (IsServer &&
            zoneTransitionPending &&
            Time.time >= pendingZoneTransitionDeadline)
        {
            zoneTransitionPending = false;
            returnToNormalPending = false;
            State.Value = PlayerState.Normal;
        }

        if (!IsOwner)
            return;

        playerInputHandler.HandleInput();

        if (otherPlayerVisualController != null)
            otherPlayerVisualController.UpdateVisual();
    }

    public Chest GetOpenedChest()
    {
        return openedChest;
    }

    public void OpenPauseMenu()
    {
        pauseMenuUI.ShowPauseMenu();
    }

    public void ClosePauseMenu()
    {
        pauseMenuUI.ResumeGame();
    }

    public void OpenInventory()
    {
        inventoryUI.ToggleInventory();
    }

    public void CloseInventory()
    {
        inventoryUI.ToggleInventory();
    }

    public void OpenBuffsUI()
    {
        buffsUI.ToggleBuffsUI();
    }

    public void CloseBuffsUI()
    {
        buffsUI.ToggleBuffsUI();
    }

    public void OpenChest()
    {
        openedChest = nearbyObjects.NearbyChest;

        if (openedChest == null)
            return;

        openedChest.OnOpen(this);
    }

    public void CloseChest()
    {
        if (openedChest == null)
            return;

        openedChest.chestUI.CloseInventory();

        openedChest = null;
    }

    public void CloseWolfUI()
    {
        wolfUI.CloseUI();
    }

    public void InteractWithRiver()
    {
        RiverInteractionServerRpc(NetworkMapPos.Value);
    }

    public void InteractWithCursedRocks(Direction dir)
    {
        EnemyManager.Instance.Owl.BreakCursedRocksRpc(dir);
    }

    public void SetState(PlayerState newState)
    {
        if (!IsOwner)
            return;

        LocalState = newState;

        if (CursorManager.Instance != null)
            CursorManager.Instance.UpdateCursor(newState);
        
        if (InteractionTooltipUI.Instance != null)
            InteractionTooltipUI.Instance.UpdateVisibility(newState);

        if (newState != PlayerState.Transitioning &&
            newState != PlayerState.InSwamp &&
            newState != PlayerState.Endgame)
            SetNewStateRpc(newState);
    }

    public void SetLocalState(PlayerState newState)
    {
        if (!IsOwner)
            return;

        LocalState = newState;

        if (CursorManager.Instance != null)
            CursorManager.Instance.UpdateCursor(newState);
        
        if (InteractionTooltipUI.Instance != null)
            InteractionTooltipUI.Instance.UpdateVisibility(newState);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void SetNewStateRpc(PlayerState newState, RpcParams rpcParams = default)
    {
        if (rpcParams.Receive.SenderClientId != OwnerClientId ||
            !IsClientRequestedState(newState) ||
            !IsAllowedClientStateTransition(State.Value, newState))
            return;

        if (newState == PlayerState.Normal &&
            (zoneTransitionPending || forgottenCrossroadsTeleportPending))
        {
            returnToNormalPending = true;
            return;
        }

        State.Value = newState;
    }

    private bool IsClientRequestedState(PlayerState state)
    {
        return state is
            PlayerState.Normal or
            PlayerState.SelectingRole or
            PlayerState.UsingBestiary or
            PlayerState.UsingMap or
            PlayerState.ForgottenCrossroadsMapUI or
            PlayerState.Trade or
            PlayerState.GrandmaDialogueInteraction or
            PlayerState.CaughtByWolf or
            PlayerState.Inventory or
            PlayerState.BuffsUI or
            PlayerState.ChestInventory or
            PlayerState.PauseMenu or
            PlayerState.AncientChestUI or
            PlayerState.MissingLogsUI;
    }

    private bool IsAllowedClientStateTransition(PlayerState current, PlayerState next)
    {
        if (next == PlayerState.Normal)
            return current != PlayerState.Endgame;

        if (current == next)
            return true;

        if (current == PlayerState.Normal ||
            current == PlayerState.CaughtByWolf)
            return true;

        return (current, next) switch
        {
            (PlayerState.SelectingRole, PlayerState.PauseMenu) => true,
            (PlayerState.PauseMenu, PlayerState.SelectingRole) => true,
            _ => false
        };
    }

    public void SetStateFromServer(PlayerState newState)
    {
        if (!IsServer)
            return;

        State.Value = newState;
    }

    public bool CanForgottenCrossroadsTeleport()
    {
        return Time.time >= nextLocalForgottenCrossroadsTeleportTime;
    }

    public float GetForgottenCrossroadsTeleportRemainingTime()
    {
        return Mathf.Max(0f, nextLocalForgottenCrossroadsTeleportTime - Time.time);
    }

    public void StartForgottenCrossroadsTeleportCooldown()
    {
        nextLocalForgottenCrossroadsTeleportTime = Time.time + forgottenCrossroadsTeleportCooldown;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void UpdateDiscoveredZonesStatsRpc(
        Vector2Int position,
        RpcParams rpcParams = default)
    {
        if (!IsServer ||
            rpcParams.Receive.SenderClientId != OwnerClientId ||
            position != NetworkMapPos.Value ||
            BoundsUtils.IsOutOfBounds(position, MapManager.mapWidth, MapManager.mapHeight) ||
            MapManager.Instance.map[position.y, position.x] == null)
            return;
        
        discoveredZones.Add(position);

        bool isNew = discoveredZonesStats.Add(position);

        if (!isNew)
            return;

        Stats.SaveStats(StatsType.DiscoveredZones, 1);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void GetPurificationsFragmentsRpc()
    {
        SendPurificationFragmentsToClients();
    }

    public void SendPurificationFragmentsToClients()
    {
        if (!IsServer)
            return;

        Player otherPlayer = PlayerManager.Instance.GetOtherPlayer(this);

        if (otherPlayer == null)
            return;

        int totalFragments = inventory.GetCombinedAmount(
            otherPlayer.inventory,
            ItemType.PurificationFragment
        );

        SendFragmentsToClientRpc(totalFragments);
        otherPlayer.SendFragmentsToClientRpc(totalFragments);
    }

    [Rpc(SendTo.Owner, InvokePermission = RpcInvokePermission.Server)]
    private void SendFragmentsToClientRpc(int totalFragments)
    {
        if (inventory.Has(ItemType.Bestiary))
            BestiaryUI.Instance.SetTotalFragments(totalFragments);

        if (Role.Value == PlayerRole.Builder)
            inventoryUI.GetCraftingUI().UpdatePurificationButton(totalFragments);
    }

    public bool AddBuff(ItemType buff)
    {
        if (!IsServer)
            return false;

        if (!inventory.Add(buff))
            return false;

        AddBuffClientRpc(buff, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));

        return true;
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    private void AddBuffClientRpc(ItemType buff, RpcParams rpcParams = default)
    {
        if (IsServer)
            return;

        inventory.Add(buff);
    }


    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void TradeItemRpc(ItemType item, ItemType itemToAdd, ItemType itemToRemove, int actualAmount, TradeMode tradeMode)
    {
        Vector2Int pos = NetworkMapPos.Value;

        if (BoundsUtils.IsOutOfBounds(pos, MapManager.mapWidth, MapManager.mapHeight))
            return;

        ZoneData zone = MapManager.Instance.map[pos.y, pos.x];

        if (zone == null)
            return;

        if (ZoneVault.GetZoneType(zone) != ZoneType.Village || State.Value != PlayerState.Trade)
            return;

        PurchaseResult result = PurchaseSystem.Instance.TradeItem(item, itemToAdd, itemToRemove, 
            actualAmount, tradeMode, this, pos);

        SetInventory();

        if (result == PurchaseResult.Success)
        {
            ReproduceSFXSoundClientRpc(SFXType.Trading);
            PurchaseSystem.Instance.UpdateStock(pos, tradeMode, item, actualAmount);
        }

        TradeItemClientRpc(result, item, actualAmount, tradeMode, pos);
    }

    [Rpc(SendTo.Everyone)]
    private void TradeItemClientRpc(PurchaseResult result, ItemType item, int actualAmount, TradeMode tradeMode, Vector2Int pos)
    {
        bool purchaseIsASuccess = result == PurchaseResult.Success;

        if (purchaseIsASuccess && !IsServer)
            PurchaseSystem.Instance.UpdateStock(pos, tradeMode, item, actualAmount);

        TradeUI.Instance.tradeObjects.UpdateUI(true);

        if (IsOwner)
            TradeUI.Instance.tradeObjects.WriteOnAdviceText(result, true);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void RiverInteractionServerRpc(Vector2Int pos)
    {
        if (pos != NetworkMapPos.Value ||
            BoundsUtils.IsOutOfBounds(pos, MapManager.mapWidth, MapManager.mapHeight))
            return;

        ZoneData zone = MapManager.Instance.map[pos.y, pos.x];

        if (zone == null ||
            (ZoneVault.GetZoneType(zone) != ZoneType.HorizontalRiver &&
             ZoneVault.GetZoneType(zone) != ZoneType.VerticalRiver))
            return;

        if (currentZone == null || !currentZone.TryGetComponent<River>(out var river))
            return;

        InteractResult interactResult = river.Interact(this);

        if (interactResult != InteractResult.Success)
        {
            ShowMissingLogsClientRpc(
                CraftingSystem.logsForBridge - inventory.GetAmount(ItemType.Log),
                inventory.GetAmount(ItemType.Log),
                interactResult);
            return;
        }

        if (!inventory.Remove(ItemType.Log, CraftingSystem.logsForBridge))
            return;

        SetInventory();

        ReproduceSFXSoundClientRpc(SFXType.CraftingLog);

        RiverInteractionClientRpc(pos);
    }

    [Rpc(SendTo.Owner)]
    private void ShowMissingLogsClientRpc(int missingLogs, int playerLogs, InteractResult interactResult)
    {
        MissingLogsUI.Instance.ShowMissingLogs(missingLogs, playerLogs, interactResult);
    }

    [Rpc(SendTo.Everyone)]
    private void RiverInteractionClientRpc(Vector2Int position)
    {
        MapManager.Instance.map[position.y, position.x].riverBridged = true;

        Player localPlayer = PlayerManager.Instance.GetLocalPlayer();

        if (localPlayer == null)
            return;

        if (localPlayer.NetworkMapPos.Value != position)
            return;

        if (localPlayer.currentZone == null)
            return;

        if (!localPlayer.currentZone.TryGetComponent<River>(
                out var riverZone))
            return;

        riverZone.SwapGameObjectStatus();
    }

    public void CreateCurrentZone(Direction direction = Direction.South)
    {
        Player player = this;
        PlayerManager playerManager = PlayerManager.Instance;
        Player hostPlayer = playerManager?.Players.FirstOrDefault(
            candidate => candidate != null &&
                         candidate.OwnerClientId == NetworkManager.ServerClientId);

        if (player.currentZone != null)
        {
            Destroy(player.currentZone);
        }

        Vector2Int position = player.NetworkMapPos.Value;

        ZoneData zoneData = MapManager.Instance.map[position.y, position.x];

        GameObject prefab = ZoneVault.GetZonePrefab(ZoneVault.GetZoneType(zoneData));

        if (prefab == null)
            return;

        Vector3 zonePosition = zoneData.GetPlayerZonePosition(player == hostPlayer);

        GameObject zone = Instantiate(
            prefab,
            zonePosition,
            Quaternion.identity
        );

        player.currentZone = zone;

        Zone currentZone = zone.GetComponent<Zone>();

        Chest[] chests = zone.GetComponentsInChildren<Chest>(true);

        if (chests != null)
        {
            foreach (Chest chest in chests)
            {
                if (chest == null)
                    continue;
                
                chest.Init(GameObject.Find("ChestPanel").GetComponent<ChestUI>(), zoneData.chestOpened);
                chest.inventory = zoneData.chestInventory;
            }
        }

        if (player.IsOwner)
        {
            if (chests.Length > 0 && chests[0] != null)
                chests[0].chestUI.SetInventory(
                    zoneData.chestInventory);

            if (player.discoveredZones.Add(position))
                player.UpdateDiscoveredZonesStatsRpc(position);
        }

        currentZone.Setup(
            position,
            MapManager.Instance.map
        );

        if (hostPlayer != null &&
            NetworkManager.Singleton.IsServer &&
            ZoneVault.GetZoneType(zoneData) == ZoneType.HorizontalRiver &&
            zoneData.firstRiverDirection == Direction.None &&
            (direction == Direction.North || direction == Direction.South))
        {
            hostPlayer.SendFirstRiverDirectionServerRpc(
                position,
                direction switch
                {
                    Direction.North => Direction.South,
                    Direction.South => Direction.North,
                    _ => direction
                });
        }

        if (ZoneVault.GetZoneType(zoneData) == ZoneType.HorizontalRiver ||
            ZoneVault.GetZoneType(zoneData) == ZoneType.VerticalRiver)
        {
            River actualRiver = zone.GetComponent<River>();
            actualRiver.Init(position);
        }

        if (ZoneVault.GetZoneType(zoneData) == ZoneType.Swamp)
        {
            SwampZone swamp = zone.GetComponent<SwampZone>();
            swamp.Init(position, player);
        }
    }

    public void ChangeZone()
    {
        if (LocalState == PlayerState.Transitioning)
            return;

        Direction direction = nearbyObjects.CurrentBorderZone.direction;
        Side side = nearbyObjects.CurrentBorderZone.side;

        var moveResult = MapManager.Instance.CanSwapZone(NetworkMapPos.Value, direction);
        if (!moveResult.canMove)
        {
            LogManager.Log($"Cannot move {direction}. Out of bounds.");
            return;
        }

        Vector2Int newPos = moveResult.newPos;
        if (State.Value == PlayerState.Transitioning)
            return;

        RequestZoneTransitionServerRpc(direction, newPos);
        UIManager.Instance.PlayZoneTransition(
            () =>
            {
                NearbyObjects.ClearNearbyObjects();
                SetNetworkMapPosServerRpc(newPos, direction, side);
            },
            this
        );
    }

    public void InteractWithGrandma()
    {
        GrandmaUI.Instance.OpenPanel();
    }

    public void InteractWithTrade()
    {
        TradeUI.Instance.OpenUI();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void TryToRemoveAncientRelicsRpc(ChestType chestType, Vector2Int position)
    {
        AncientRelicsResult result =
            chestTransferSystem.TryToRemoveAncientRelics(
                chestType, position, out int amountOfAncientRelics);

        if (result == AncientRelicsResult.NotEnoughRelics)
        {
            ShowAncientChestUIRpc(amountOfAncientRelics);
            return;
        }

        if (result != AncientRelicsResult.Success)
            return;

        SetInventory();

        Player otherPlayer = PlayerManager.Instance.GetOtherPlayer(this);

        if (otherPlayer != null)
            otherPlayer.SetInventory();

        UpdateOpenedChestClientRpc(position);
        OpenChestClientRpc(position);

        ReproduceSFXSoundClientRpc(SFXType.AncientChest);
    }

    [Rpc(SendTo.Owner)]
    private void ShowAncientChestUIRpc(int amountOfAncientRelics)
    {
        AncientChestUI.Instance.ShowPanel(amountOfAncientRelics);
    }

    [Rpc(SendTo.Owner)]
    private void OpenChestClientRpc(Vector2Int position)
    {
        if (!IsServer)
        {
            Ruins ruinsZone = (Ruins)MapManager.Instance.map[position.y, position.x];
            ruinsZone.ancientRelicsRemoved = true;
        }

        nearbyChest.chestUI.InitPlayer(this);
        nearbyChest.chestUI.ToggleInventory();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void UpdateOpenedChestServerRpc()
    {
        UpdateOpenedChestClientRpc(NetworkMapPos.Value);
    }

    [Rpc(SendTo.Everyone)]
    private void UpdateOpenedChestClientRpc(Vector2Int position)
    {
        MapManager.Instance.MarkChestOpened(position);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void SendItemsToChestServerRpc(ItemType item, int amount)
    {
        if (!chestTransferSystem.TrySendItemsToChest(
                item, amount, out Vector2Int pos))
            return;

        SetInventory();

        ReproduceSFXSoundClientRpc(SFXType.ItemPickup);

        SendItemsToChestClientRpc(item, amount, pos);

        if (item == ItemType.PurificationFragment)
            SendPurificationFragmentsToClients();
    }

    [Rpc(SendTo.Everyone)]
    private void SendItemsToChestClientRpc(
        ItemType item, int amount, Vector2Int pos)
    {
        if (!IsServer)
        {
            ZoneData zone = MapManager.Instance.map[pos.y, pos.x];
            zone.chestInventory.Add(item, amount);
        }

        OnChestInventoryChanged?.Invoke();

        if (item == ItemType.PurificationFragment && MapManager.instance != null)
            MapUI.Instance.UpdateMap();

        Player localPlayer = PlayerManager.Instance.GetLocalPlayer();

        if (localPlayer != null && localPlayer.NetworkMapPos.Value == pos)
        {
            Chest chest = localPlayer.currentZone.GetComponentInChildren<Chest>();

            if (chest != null)
                chest.chestUI.chestInventoryUI.ChangeButtonStatus(true);
        }

        if (IsOwner)
            inventoryUI.ChangeButtonStatus(true);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void SendItemsToPlayerServerRpc(ItemType item, int amount)
    {
        if (!chestTransferSystem.TrySendItemsToPlayer(
                item, amount, out Vector2Int pos, out int finalAmount))
            return;

        SetInventory();

        ReproduceSFXSoundClientRpc(SFXType.ItemPickup);

        stats.SaveStats(StatsType.ItemsPicked, finalAmount);

        SendItemsToPlayerClientRpc(item, amount, pos);

        int extraAmount = finalAmount - amount;

        if (extraAmount > 0)
            ShowLuckBonusRpc(extraAmount);

        if (item == ItemType.PurificationFragment)
            SendPurificationFragmentsToClients();
    }

    [Rpc(SendTo.Everyone)]
    private void SendItemsToPlayerClientRpc(ItemType item, int amount, Vector2Int pos)
    {
        if (!IsServer)
        {
            ZoneData zone = MapManager.Instance.map[pos.y, pos.x];
            zone.chestInventory.Remove(item, amount);
        }

        OnChestInventoryChanged?.Invoke();

        if (item == ItemType.PurificationFragment && MapManager.instance != null)
            MapUI.Instance.UpdateMap();

        Player localPlayer = PlayerManager.Instance.GetLocalPlayer();

        if (localPlayer != null && localPlayer.NetworkMapPos.Value == pos)
        {
            Chest chest = localPlayer.currentZone.GetComponentInChildren<Chest>();

            if (chest != null)
                chest.chestUI.chestInventoryUI.ChangeButtonStatus(true);
        }

        if (IsOwner)
            inventoryUI.ChangeButtonStatus(true);
    }

    [Rpc(SendTo.Owner)]
    private void ShowLuckBonusRpc(int extraAmount)
    {
        inventoryUI.UpdateLuckyItems(extraAmount);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void CraftCoreItemServerRpc()
    {
        if (!craftingSystem.TryCraftCoreItem())
            return;

        ReproduceSFXSoundClientRpc(Role.Value == PlayerRole.Gardener
            ? SFXType.CraftingBouquet
            : SFXType.CraftingLog);

        stats.SaveStats(StatsType.ObjectsCrafted, 1);

        SetInventory();
    }

    [Rpc(SendTo.Owner)]
    public void ReproduceSFXSoundClientRpc(SFXType soundType)
    {
        AudioClip audioClip = GameSounds.GetSFXSound(soundType);

        if (audioClip != null)
            AudioManager.Instance.PlaySFXSound(audioClip);
        else
            Debug.LogWarning("AudioClip is null");
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void RequestZoneTransitionServerRpc(
        Direction direction,
        Vector2Int requestedPosition,
        RpcParams rpcParams = default)
    {
        if (!IsServer ||
            rpcParams.Receive.SenderClientId != OwnerClientId ||
            State.Value != PlayerState.Normal)
            return;

        if (!TryGetAdjacentPosition(NetworkMapPos.Value, direction, out Vector2Int expectedPosition) ||
            expectedPosition != requestedPosition)
            return;

        zoneTransitionPending = true;
        returnToNormalPending = false;
        pendingZonePosition = expectedPosition;
        pendingZoneDirection = direction;
        pendingZoneTransitionDeadline = Time.time + 30f;
        State.Value = PlayerState.Transitioning;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void SetNetworkMapPosServerRpc(
        Vector2Int requestedPosition,
        Direction direction,
        Side side,
        RpcParams rpcParams = default)
    {
        if (!IsServer ||
            rpcParams.Receive.SenderClientId != OwnerClientId ||
            !zoneTransitionPending ||
            State.Value != PlayerState.Transitioning ||
            direction != pendingZoneDirection ||
            requestedPosition != pendingZonePosition ||
            !TryGetAdjacentPosition(NetworkMapPos.Value, direction, out Vector2Int expectedPosition) ||
            expectedPosition != requestedPosition ||
            !Enum.IsDefined(typeof(Side), side))
            return;

        zoneTransitionPending = false;
        lastDirection = direction;
        NetworkMapPos.Value = expectedPosition;
        ApplyZoneMoveVisualClientRpc(
            expectedPosition,
            direction,
            side,
            RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));

        if (returnToNormalPending)
        {
            returnToNormalPending = false;
            State.Value = PlayerState.Normal;
        }
    }

    private void ApplyZoneMoveVisual(
        Vector2Int position,
        Direction direction,
        Side side)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null ||
            BoundsUtils.IsOutOfBounds(position, MapManager.mapWidth, MapManager.mapHeight) ||
            mapManager.map[position.y, position.x] == null)
            return;

        Vector3 target = mapManager.GetPlayerEntryPoint(this, direction, position, side);
        ApplyVisualPosition(target);
    }

    private void ApplyForgottenCrossroadsTeleportVisual(Vector2Int position)
    {
        MapManager mapManager = MapManager.Instance;
        if (mapManager == null ||
            BoundsUtils.IsOutOfBounds(position, MapManager.mapWidth, MapManager.mapHeight) ||
            mapManager.map[position.y, position.x] == null)
            return;

        ApplyVisualPosition(mapManager.GetPlayerTeleportPoint(this, position));
    }

    private void ApplyVisualPosition(Vector3 target)
    {
        if (TryGetComponent<NetworkTransform>(out var networkTransform))
        {
            networkTransform.Teleport(target, transform.rotation, transform.localScale);
            return;
        }

        transform.position = target;
    }

    public void RefreshChestVisuals(Vector2Int position)
    {
        if (NetworkMapPos.Value != position || currentZone == null)
            return;

        foreach (Chest chest in currentZone.GetComponentsInChildren<Chest>())
            chest.RefreshVisual();
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    private void ApplyZoneMoveVisualClientRpc(
        Vector2Int position,
        Direction direction,
        Side side,
        RpcParams rpcParams = default)
    {
        ApplyZoneMoveVisual(position, direction, side);
    }

    private bool TryGetAdjacentPosition(
        Vector2Int currentPosition,
        Direction direction,
        out Vector2Int nextPosition)
    {
        Vector2Int offset = DirectionUtils.GetDirectionOffset(direction);

        nextPosition = currentPosition + offset;
        ZoneData[,] map = MapManager.Instance.map;

        if (offset == Vector2Int.zero ||
            BoundsUtils.IsOutOfBounds(currentPosition, MapManager.mapWidth, MapManager.mapHeight) ||
            BoundsUtils.IsOutOfBounds(nextPosition, MapManager.mapWidth, MapManager.mapHeight) ||
            map[currentPosition.y, currentPosition.x] == null ||
            map[nextPosition.y, nextPosition.x] == null ||
            map[currentPosition.y, currentPosition.x].blockedDirections.Contains(direction))
            return false;

        return true;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void BeginForgottenCrossroadsTeleportServerRpc(
        Vector2Int requestedPosition,
        RpcParams rpcParams = default)
    {
        if (!IsServer ||
            rpcParams.Receive.SenderClientId != OwnerClientId ||
            (State.Value != PlayerState.Normal &&
             State.Value != PlayerState.ForgottenCrossroadsMapUI) ||
            Time.time < nextForgottenCrossroadsTeleportTime ||
            forgottenCrossroadsTeleportPending ||
            !CanForgottenCrossroadsTeleportTo(requestedPosition))
            return;

        nextForgottenCrossroadsTeleportTime = Time.time + forgottenCrossroadsTeleportCooldown;
        pendingForgottenCrossroadsTeleportPosition = requestedPosition;
        forgottenCrossroadsTeleportPending = true;
        pendingForgottenCrossroadsTeleportDeadline = Time.time + 30f;
        State.Value = PlayerState.Transitioning;
    }

    private bool CanForgottenCrossroadsTeleportTo(Vector2Int position)
    {
        if (position == NetworkMapPos.Value ||
            BoundsUtils.IsOutOfBounds(position, MapManager.mapWidth, MapManager.mapHeight) ||
            !discoveredZones.Contains(position))
            return false;

        ZoneData destination = MapManager.Instance.map[position.y, position.x];
        if (destination == null ||
            ZoneVault.GetZoneType(destination) is ZoneType.HorizontalRiver or ZoneType.VerticalRiver)
            return false;

        return EnemyManager.Instance.Owl == null ||
               EnemyManager.Instance.Owl.IsZoneCursed(NetworkMapPos.Value) ==
               EnemyManager.Instance.Owl.IsZoneCursed(position);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void CompleteForgottenCrossroadsTeleportServerRpc(RpcParams rpcParams = default)
    {
        if (!IsServer ||
            rpcParams.Receive.SenderClientId != OwnerClientId ||
            !forgottenCrossroadsTeleportPending ||
            Time.time >= pendingForgottenCrossroadsTeleportDeadline ||
            (State.Value != PlayerState.Transitioning &&
             State.Value != PlayerState.Normal) ||
            !CanForgottenCrossroadsTeleportTo(pendingForgottenCrossroadsTeleportPosition))
            return;

        Vector2Int acceptedPosition = pendingForgottenCrossroadsTeleportPosition;
        forgottenCrossroadsTeleportPending = false;
        NetworkMapPos.Value = acceptedPosition;
        ApplyForgottenCrossroadsTeleportClientRpc(
            acceptedPosition,
            RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));

        if (returnToNormalPending)
        {
            returnToNormalPending = false;
            State.Value = PlayerState.Normal;
        }
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    private void ApplyForgottenCrossroadsTeleportClientRpc(Vector2Int position, RpcParams rpcParams = default)
    {
        ApplyForgottenCrossroadsTeleportVisual(position);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Server)]
    public void SendFirstRiverDirectionServerRpc(
        Vector2Int position,
        Direction direction)
    {
        if (direction is not (Direction.North or Direction.South) ||
            BoundsUtils.IsOutOfBounds(position, MapManager.mapWidth, MapManager.mapHeight))
            return;

        ZoneData zoneData = MapManager.Instance.map[position.y, position.x];

        if (zoneData == null ||
            ZoneVault.GetZoneType(zoneData) != ZoneType.HorizontalRiver ||
            zoneData.firstRiverDirection != Direction.None)
            return;

        zoneData.firstRiverDirection = direction;

        SendFirstRiverDirectionClientRpc(
            position,
            direction
        );
    }

    [Rpc(SendTo.Everyone)]
    private void SendFirstRiverDirectionClientRpc(
        Vector2Int position,
        Direction direction)
    {
        MapManager mapManager = MapManager.Instance;

        mapManager.map[position.y, position.x].firstRiverDirection = direction;

        foreach (Player player in PlayerManager.Instance.Players)
        {
            if (player == null ||
                player.NetworkMapPos.Value != position ||
                player.currentZone == null)
                continue;

            if (player.currentZone.TryGetComponent<River>(out var river))
                river.UpdateHorizontalRiver();
        }
    }

    public override void OnNetworkSpawn()
    {
        base.OnNetworkSpawn();

        NetworkMapPos.OnValueChanged += OnNetworkMapPosChanged;
        IsWalking.OnValueChanged += OnWalkingChanged;
        NetworkDirection.OnValueChanged += OnDirectionChanged;

        SceneManager.sceneLoaded += OnSceneLoaded;

        TryInitializeGameplay();

        if (IsOwner)
            SetLocalState(State.Value);
    }

    public override void OnNetworkDespawn()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        NetworkMapPos.OnValueChanged -= OnNetworkMapPosChanged;
        IsWalking.OnValueChanged -= OnWalkingChanged;
        NetworkDirection.OnValueChanged -= OnDirectionChanged;

        if (PlayerManager.Instance != null && PlayerManager.Instance.UnregisterPlayer(this))
            MapManager.Instance?.InvalidateMap();

        if (gameplayInitializationCoroutine != null)
        {
            StopCoroutine(gameplayInitializationCoroutine);
            gameplayInitializationCoroutine = null;
        }

        if (mapReceiveCoroutine != null)
        {
            StopCoroutine(mapReceiveCoroutine);
            mapReceiveCoroutine = null;
        }

        gameplayInitialized = false;
        gameplayInitializing = false;

        base.OnNetworkDespawn();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "ZoneMap")
        {
            TryInitializeGameplay();
        }
    }

    private void TryInitializeGameplay()
    {
        if (gameplayInitialized || gameplayInitializing || !IsSpawned)
            return;

        if (SceneManager.GetActiveScene().name != "ZoneMap")
            return;

        gameplayInitializing = true;
        gameplayInitializationCoroutine = StartCoroutine(WaitForMapManager());
    }

    private IEnumerator WaitForMapManager()
    {
        yield return null;
        while (IsSpawned && (MapManager.Instance == null || PlayerManager.Instance == null))
            yield return null;

        gameplayInitializationCoroutine = null;

        if (gameplayInitialized || !IsSpawned ||
            SceneManager.GetActiveScene().name != "ZoneMap")
        {
            gameplayInitializing = false;
            yield break;
        }

        gameplayInitializing = false;
        gameplayInitialized = true;

        InitializeGameplay();
    }

    private void InitializeGameplay()
    {
        if (IsOwner)
            InitializeOwnerGameplay();

        if (!PlayerManager.Instance.RegisterPlayer(this))
            return;

        if (IsServer && PlayerManager.Instance.ArePlayersRegistered && !MapManager.Instance.IsMapReady)
            MapManager.Instance.MakeRandomMap();

        if (IsOwner)
            StartCoroutine(InitRoleSelectorWhenReady());
    }

    private void InitializeOwnerGameplay()
    {
        controls.Gameplay.Enable();

        RoleSelectorUI.Instance.InitPlayer(this);

        GameObject inventoryPanel =
            GameObject.Find("InventoryPanel");

        inventoryUI =
            inventoryPanel.GetComponent<InventoryUI>();

        inventoryUI.SetPlayer(this);

        buffsUI = GameObject.Find("BuffsPanel").GetComponent<BuffsUI>();

        buffsUI.SetPlayer(this);

        TradeUI.Instance.Init(this);

        wolfUI =
            GameObject.Find("WolfManager").GetComponent<WolfUI>();

        pauseMenuUI = GameObject.Find("PausePanel").GetComponent<PauseMenuUI>();

        pauseMenuUI.InitPlayer(this);

        AncientChestUI.Instance.InitPlayer(this);

        InteractionTooltipUI.Instance.Init(this);

        MissingLogsUI.Instance.Init(this);

        ProgressNotificationUI.Instance.Init(this);

        GameManager.Instance.Init(this);

        if (otherPlayerVisualController != null)
            otherPlayerVisualController.Initialize(this);
    }

    public void InitRoleSelector()
    {
        StartCoroutine(InitRoleSelectorWhenReady());
    }

    private IEnumerator InitRoleSelectorWhenReady()
    {
        while (RoleSelectorUI.Instance == null ||
               MapManager.Instance == null ||
               !RoleSelectorUI.Instance.IsPlayerInitialized)
        {
            yield return null;
        }

        if (IsOwner)
            NotifyPlayerReadyRpc();

        RoleSelectorUI.Instance.InitRoleSelector();
    }

    public override void OnDestroy()
    {
        controls?.Dispose();
        base.OnDestroy();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void DeselectRoleServerRpc(PlayerRole playerRole)
    {
        if (Role.Value != playerRole)
            return;

        Role.Value = PlayerRole.None;

        SelectRoleClientRpc(
            playerRole,
            OwnerClientId,
            SelectionRolType.Deselect
        );
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    public void SelectRoleServerRpc(PlayerRole playerRole)
    {
        if (playerRole == PlayerRole.None)
            return;

        if (Role.Value != PlayerRole.None)
            return;

        Player otherPlayer = PlayerManager.Instance.GetOtherPlayer(this);

        if (otherPlayer != null && otherPlayer.Role.Value == playerRole)
            return;

        Role.Value = playerRole;

        SelectRoleClientRpc(
            playerRole,
            OwnerClientId,
            SelectionRolType.Select
        );
    }

    [Rpc(SendTo.Everyone)]
    public void SelectRoleClientRpc(
        PlayerRole playerRole,
        ulong playerId,
        SelectionRolType selectionRolType)
    {
        if (RoleSelectorUI.Instance == null ||
            !RoleSelectorUI.Instance.IsPlayerInitialized ||
            MapManager.Instance == null ||
            PlayerManager.Instance.GetPlayerById(playerId) == null)
        {
            return;
        }

        RoleSelectorUI.Instance.CommonActions(
            playerId,
            playerRole,
            selectionRolType
        );

        if (NetworkManager.Singleton.LocalClientId != playerId)
        {
            roleSelectionVisuals.UpdateDifferentPlayer(
                playerRole,
                selectionRolType,
                name
            );
        }
        else
        {
            roleSelectionVisuals.UpdateSamePlayer(
                playerRole,
                selectionRolType
            );
        }
    }

    public void RefreshDifferentPlayerRole(
        PlayerRole playerRole,
        string playerName)
    {
        roleSelectionVisuals.UpdateDifferentPlayer(
            playerRole,
            SelectionRolType.Select,
            playerName
        );
    }

    [Rpc(SendTo.Everyone)]
    public void ShowRecoverySystemPanelInfoClientRpc(ItemType[] items, int[] amounts)
    {
        RecoverySystemUI recoverySystemUI = ResourcesGenerator.Instance.GetRecoverySystemUI();

        StartCoroutine(recoverySystemUI.ShowRecoverySystemPanelInfo(items, amounts));

        AudioManager.Instance.PlaySFXSound(GameSounds.GetSFXSound(SFXType.Notification), volume: 0.4f);
    }

    [Rpc(SendTo.NotServer)]
    public void SyncChestItemsRpc(
        Vector2Int[] positions,
        ItemType[] itemTypes,
        int[] amounts)
    {
        if (positions.Length != itemTypes.Length ||
            positions.Length != amounts.Length)
            return;

        ZoneData[,] map = MapManager.Instance.map;

        for (int i = 0; i < positions.Length; i++)
        {
            Vector2Int pos = positions[i];

            if (BoundsUtils.IsOutOfBounds(pos, MapManager.mapWidth, MapManager.mapHeight))
                continue;

            map[pos.y, pos.x].chestInventory.Add(itemTypes[i], amounts[i]);
        }
    }

    public bool StartGame()
    {
        if (Role.Value == PlayerRole.None)
            return false;

        Player otherPlayer =
            PlayerManager.Instance.GetOtherPlayer(this);

        if (otherPlayer == null)
            return false;

        if (otherPlayer.Role.Value == PlayerRole.None)
            return false;

        GameManager.Instance.MarkGameStarted();

        GiveStartingItemsOnServer();
        otherPlayer.GiveStartingItemsOnServer();

        otherPlayer.GiveStartingItemClientRpc(otherPlayer.inventory.Items.Select(item => item.Item).ToArray(),
            otherPlayer.inventory.Items.Select(item => item.Amount).ToArray());

        StartGameClientRpc();
        otherPlayer.StartGameClientRpc();

        State.Value = PlayerState.Normal;
        otherPlayer.State.Value = PlayerState.Normal;

        return true;
    }

    private void GiveStartingItemsOnServer()
    {
        inventory.ClearItems();

        if (Role.Value == PlayerRole.Gardener)
        {
            inventory.Add(ItemType.Bestiary, 1);
            BestiaryUI.Instance.Init(this);
        }
        else if (Role.Value == PlayerRole.Builder)
        {
            inventory.Add(ItemType.Map, 1);
            MapUI.Instance.Init(this);
        }
        
        switch (MapManager.Instance.enemyType)
        {
            case EnemyType.Wolf:
                inventory.Add(ItemType.Meat, 1);
                break;

            case EnemyType.Owl:
                inventory.Add(ItemType.RunicKey, 1);
                break;
        }
    }

    [Rpc(SendTo.Owner)]
    private void GiveStartingItemClientRpc(ItemType[] itemTypes, int[] amounts)
    {
        inventory.SetContents(itemTypes, amounts);

        if (Role.Value == PlayerRole.Gardener)
        {
            BestiaryUI.Instance.Init(this);
        }
        else if (Role.Value == PlayerRole.Builder)
        {
            MapUI.Instance.Init(this);
        }
    }

    [Rpc(SendTo.Owner)]
    private void StartGameClientRpc()
    {
        LocalState = PlayerState.Normal;

        if (CursorManager.Instance != null)
            CursorManager.Instance.UpdateCursor(LocalState);
        
        if (InteractionTooltipUI.Instance != null)
            InteractionTooltipUI.Instance.UpdateVisibility(LocalState);

        RoleSelectorUI.Instance.CloseLobby();

        inventoryUI.InitCraftingUI();

        ForgottenCrossroadsMapUI.Instance.Init(this);

        GrandmaUI.Instance.Init(this);

        EnemyManager.Instance.InitializeMainEnemy(MapManager.Instance.enemyType);

        AudioManager.Instance.PlayMusic(GameSounds.GetMusicSound(MusicName.ForestAmbience));
    }

    public void SetInventory()
    {
        if (!IsServer || OwnerClientId == NetworkManager.ServerClientId)
            return;

        ItemType[] items = inventory.Items.Select(item => item.Item).ToArray();
        int[] amounts = inventory.Items.Select(item => item.Amount).ToArray();

        SetInventoryClientRpc(items, amounts, RpcTarget.Single(OwnerClientId, RpcTargetUse.Temp));
    }

    [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
    private void SetInventoryClientRpc(
        ItemType[] items,
        int[] amounts,
        RpcParams rpcParams = default)
    {
        inventory.SetContents(items, amounts);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void NotifyPlayerReadyRpc()
    {
        PlayerManager.Instance.RegisterPlayerReady(this);
    }

    [Rpc(SendTo.Owner)]
    public void RequestPlayerNameRpc()
    {
        if (!IsOwner)
            return;

        string playerName = PlayerPrefs.GetString("PlayerName", "Esperando jugador...");

        name = playerName;
        SyncPlayerNameRpc(playerName);
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
    private void SyncPlayerNameRpc(string playerName)
    {
        name = playerName;
        UpdatePlayerNameRpc(playerName);

        if (RoleSelectorUI.Instance != null)
            RoleSelectorUI.Instance.RefreshPlayers();
    }

    [Rpc(SendTo.NotServer, InvokePermission = RpcInvokePermission.Server)]
    private void UpdatePlayerNameRpc(string playerName)
    {
        name = playerName;

        if (RoleSelectorUI.Instance != null)
            RoleSelectorUI.Instance.RefreshPlayers();
    }

    private void OnWalkingChanged(bool oldValue, bool newValue)
    {
        playerAnimationController.UpdateAnimator();
    }

    private void OnDirectionChanged(int oldValue, int newValue)
    {
        playerAnimationController.UpdateAnimator();
    }

    private void OnNetworkMapPosChanged(
        Vector2Int oldPos,
        Vector2Int newPos)
    {
        MapManager mapManager = MapManager.Instance;

        if (mapManager == null)
            return;

        if (!IsOwner)
        {
            Player localPlayer = PlayerManager.Instance.GetLocalPlayer();

            if (localPlayer != null &&
                localPlayer.otherPlayerVisualController != null)
            {
                localPlayer.otherPlayerVisualController.HideTemporarily(0.15f);
            }
        }

        if (!MapManager.Instance.IsMapReady)
            return;

        CreateCurrentZone(lastDirection);
    }

    [Rpc(SendTo.NotServer)]
    public void SendMapClientRpc(
        ZoneType[] zoneTypes,
        ItemType[] chestItemTypes,
        int[] chestAmounts,
        int[] chestItemCounts,
        Vector2Int[] positions,
        EnemyType enemyType)
    {
        if (mapReceiveCoroutine != null || (MapManager.Instance != null && MapManager.Instance.IsMapReady))
            return;

        mapReceiveCoroutine = StartCoroutine(ReceiveMapWhenReady(
            zoneTypes,
            chestItemTypes,
            chestAmounts,
            chestItemCounts,
            positions,
            enemyType
        ));
    }

    private IEnumerator ReceiveMapWhenReady(
        ZoneType[] zoneTypes,
        ItemType[] chestItemTypes,
        int[] chestAmounts,
        int[] chestItemCounts,
        Vector2Int[] positions,
        EnemyType enemyType)
    {
        yield return null;
        while (IsSpawned && (MapManager.Instance == null || PlayerManager.Instance == null || !PlayerManager.Instance.ArePlayersRegistered))
            yield return null;

        mapReceiveCoroutine = null;
        if (!IsSpawned || MapManager.Instance == null || MapManager.Instance.IsMapReady)
            yield break;

        MapManager.Instance.ReceiveMapFromServer(
            zoneTypes,
            chestItemTypes,
            chestAmounts,
            chestItemCounts,
            positions,
            enemyType
        );
    }
}

public enum PlayerRole
{
    None,
    Gardener,
    Builder
}

public enum SelectionRolType
{
    Select,
    Deselect
}

public enum PlayerState
{
    Normal,
    SelectingRole,
    UsingBestiary,
    UsingMap,
    ForgottenCrossroadsMapUI,
    Trade,
    GrandmaDialogueInteraction,
    CaughtByWolf,
    InSwamp,
    Inventory,
    BuffsUI,
    Transitioning,
    ChestInventory,
    PauseMenu,
    AncientChestUI,
    MissingLogsUI,
    Endgame
}
