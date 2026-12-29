using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using Random = UnityEngine.Random;

public class MapManager : MonoBehaviour
{
    public static MapManager instance { get; private set; }

    [Header("Map Seed")]
    [SerializeField] private bool useFixedSeed = false;
    [SerializeField] private int fixedSeed = 12345;

    private bool isGeneratingMap;

    public int MapSeed { get; private set; }
    
    public bool IsMapReady { get; private set; } = false;

    public bool ArePlayersRegistered => PlayerManager.Instance != null &&
                                        PlayerManager.Instance.ArePlayersRegistered;

    public Vector2Int grandmaPos;

    public Vector2Int startPos;

    public Vector2Int wolfDenPos;

    public const int mapWidth = 7;
    public const int mapHeight = 7;
    private const int MinAccessibleTilesBeforeRiver = 10;

    public ZoneData[,] map = new ZoneData[mapHeight, mapWidth];

    [SerializeField] private Vector3 player1RealPos;
    [SerializeField] private Vector3 player2RealPos;

    public Wolf wolf;

    public Owl owl;

    public event Action<Vector2Int> OnChestOpened;

    public EnemyType enemyType = EnemyType.None;

    public Predicate<ZoneData[,]> HasCompleteMap =
        map => map != null && map.Cast<ZoneData>().All(zone => zone != null);

    public static MapManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<MapManager>();
            }

            return instance;
        }
    }

    private void Awake()
    {
        if (instance == null)
        {
            instance = this;
        }
        else if (instance != this)
        {
            Destroy(gameObject);
        }

        CleanMap();
    }

    public void InvalidateMap()
    {
        IsMapReady = false;
    }

    private void CleanMap()
    {
        Zone[] zones = FindObjectsByType<Zone>(
            FindObjectsInactive.Include,
            FindObjectsSortMode.None
        );

        foreach (var zone in zones)
        {
            Destroy(zone.gameObject);
        }
    }
    
    // Forwarders retained until the remaining two-player systems are migrated.
    public Player GetOtherPlayer(Player player) => PlayerManager.Instance != null
        ? PlayerManager.Instance.GetOtherPlayer(player) : null;

    public Player GetPlayerById(ulong playerId) => PlayerManager.Instance != null
        ? PlayerManager.Instance.GetPlayerById(playerId) : null;

    public Player GetLocalPlayer() => PlayerManager.Instance != null
        ? PlayerManager.Instance.GetLocalPlayer() : null;

    public void MakeRandomMap()
    {
        if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsServer ||
            !ArePlayersRegistered || IsMapReady || isGeneratingMap)
            return;

        if (NetworkManager.Singleton.IsServer)
        {
            int? selectedSeed = PersistentNetworkManager.Instance.SelectedSeed;

            useFixedSeed = selectedSeed.HasValue;
            fixedSeed = selectedSeed.GetValueOrDefault();

            enemyType = PersistentNetworkManager.Instance.SelectedEnemy;
        }

        MapSeed = useFixedSeed
            ? fixedSeed
            : Random.Range(0, int.MaxValue);

        Random.State previousState = Random.state;

        Random.InitState(MapSeed);
        
        Debug.Log($"Map Seed: {MapSeed}");

        isGeneratingMap = true;
        try
        {
            GenerateMap();
        }
        finally
        {
            Random.state = previousState;
            isGeneratingMap = false;
        }
    }

    private void GenerateMap()
    {
        PlayerManager playerManager = PlayerManager.Instance;
        if (playerManager == null)
            return;

        Player hostPlayer = playerManager.GetPlayerById(NetworkManager.ServerClientId);
        if (hostPlayer == null)
            return;

        Player clientPlayer = playerManager.GetOtherPlayer(hostPlayer);
        if (clientPlayer == null)
            return;

        const int maxAttempts = 100;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            map = new ZoneData[mapHeight, mapWidth];

            PurchaseSystem.Instance.ResetStocks();

            GenerateStartPositions();

            InitPlayersInfo();

            ImplementRiver();

            if (HasEnoughAccessibleTilesBeforeRiver())
            {
                SetMainEnemy();

                ImplementCamps();

                PutForgottenCrossroadsInMap();

                GenerateRequiredZones();

                FillOtherZones();

                if (!HasCompleteMap(map))
                {
                    Debug.LogWarning("Generated map contains empty positions. Retrying map generation.");
                    continue;
                }

                ResourcesGenerator.Instance.Init();

                //startPos = MapDebugTools.GoTo(map, zone => ZoneVault.GetZoneType(zone) == ZoneType.GrandmaHouse, startPos);

                hostPlayer.NetworkMapPos.Value = startPos;
                clientPlayer.NetworkMapPos.Value = startPos;

                MapDebugTools.PrintMap(map, hostPlayer, grandmaPos);
                CreateInitialZones();
                IsMapReady = true;
                SendMapToClient();

                return;
            }
        }

        Debug.LogError("Can't generate a valid map in 100 attempts.");
    }

    public void SetMainEnemy()
    {
        if (enemyType == EnemyType.None)
        {
            int index = Random.Range(0, 2);

            enemyType = index == 0 ? EnemyType.Wolf : EnemyType.Owl;
        }

        if (enemyType == EnemyType.Owl)
            return;

        if (enemyType == EnemyType.Wolf)
            PutWolfDenPos(startPos, grandmaPos);
    }

    public void InitMainEnemy()
    {
        switch (enemyType)
        {
            case EnemyType.Wolf:
                wolf.Init();
                break;

            case EnemyType.Owl:
                owl.Init();
                break;
            
            default:
                Debug.LogError("Main enemy is None");
                break;
        }
    }

    private void SetZoneAt(Vector2Int position, ZoneData zoneData)
    {
        if (zoneData != null)
            zoneData.position = position;

        map[position.y, position.x] = zoneData;
    }

    private void GenerateStartPositions()
    {
        startPos = new Vector2Int(
            Random.Range(0, mapWidth),
            Random.Range(0, mapHeight)
        );

        grandmaPos = GrandmaHousePos(startPos);

        SetZoneAt(startPos, new MomHouse());
        SetZoneAt(grandmaPos, new GrandmaHouse());
    }

    private void SendMapToClient()
    {
        PlayerManager playerManager = PlayerManager.Instance;
        if (playerManager == null)
            return;

        Player hostPlayer = playerManager.GetPlayerById(NetworkManager.ServerClientId);
        if (hostPlayer == null)
            return;

        MapSerializationUtils.PrepareMapData(
            map,
            mapWidth,
            mapHeight,
            out ZoneType[] zoneTypes,
            out ItemType[] chestItemTypes,
            out int[] chestAmounts,
            out int[] chestItemCounts
        );

        hostPlayer.SendMapClientRpc(
            zoneTypes,
            chestItemTypes,
            chestAmounts,
            chestItemCounts,
            new[] { startPos, grandmaPos, wolfDenPos },
            enemyType
        );
    }

    public void ReceiveMapFromServer(
        ZoneType[] zoneTypes,
        ItemType[] chestItemTypes,
        int[] chestAmounts,
        int[] chestItemCounts,
        Vector2Int[] positions,
        EnemyType enemyType)
    {
        if (IsMapReady)
            return;

        startPos = positions[0];
        grandmaPos = positions[1];
        wolfDenPos = positions[2];
        this.enemyType = enemyType;

        int index = 0;
        int chestItemIndex = 0;

        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                ZoneData zone =
                    ZoneVault.GenerateZone(zoneTypes[index]);

                if (zone == null)
                {
                    index++;
                    continue;
                }

                zone.chestInventory = new Inventory();

                int itemCount = chestItemCounts[index];

                for (int i = 0; i < itemCount; i++)
                {
                    ItemType item =
                        chestItemTypes[chestItemIndex];

                    int amount =
                        chestAmounts[chestItemIndex];

                    zone.chestInventory.Add(
                        item,
                        amount
                    );

                    chestItemIndex++;
                }

                SetZoneAt(new Vector2Int(x, y), zone);

                index++;
            }
        }

        InitPlayersInfo();

        CreateInitialZones();

        IsMapReady = true;
    }

    private void InitPlayersInfo()
    {
        PlayerManager playerManager = PlayerManager.Instance;
        if (playerManager == null)
            return;

        Player hostPlayer = playerManager.GetPlayerById(NetworkManager.ServerClientId);
        if (hostPlayer == null)
            return;

        Player clientPlayer = playerManager.GetOtherPlayer(hostPlayer);
        if (clientPlayer == null)
            return;

        hostPlayer.transform.position =
            player1RealPos;

        clientPlayer.transform.position =
            player2RealPos;
    }

    private void CreateInitialZones()
    {
        PlayerManager playerManager = PlayerManager.Instance;
        if (playerManager == null)
            return;

        Player hostPlayer = playerManager.GetPlayerById(NetworkManager.ServerClientId);
        if (hostPlayer == null)
            return;

        Player clientPlayer = playerManager.GetOtherPlayer(hostPlayer);
        if (clientPlayer == null)
            return;

        CreatePlayerZone(hostPlayer);

        CreatePlayerZone(clientPlayer);
    }

    public void CreatePlayerZone(Player player, Direction direction = Direction.South)
    {
        PlayerManager playerManager = PlayerManager.Instance;
        Player hostPlayer = playerManager != null
            ? playerManager.GetPlayerById(NetworkManager.ServerClientId)
            : null;

        if (player.currentZone != null)
        {
            Destroy(player.currentZone);
        }

        Vector2Int position = player.NetworkMapPos.Value;

        ZoneData zoneData = map[position.y, position.x];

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
            map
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

    private Vector2Int GrandmaHousePos(Vector2Int startPos)
    {
        const int minAxisDistance = 2;

        List<Vector2Int> possiblePositions = new();

        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                Vector2Int pos = new(x, y);

                if (pos == startPos)
                    continue;

                int dx = Mathf.Abs(startPos.x - x);
                int dy = Mathf.Abs(startPos.y - y);

                if (dx >= minAxisDistance &&
                    dy >= minAxisDistance)
                {
                    possiblePositions.Add(pos);
                }
            }
        }

        return possiblePositions[
            Random.Range(0, possiblePositions.Count)
        ];
    }

    private void PutForgottenCrossroadsInMap()
    {
        const int minDistance = 4;
        const int maxDistributionAttempts = 100;
        const int maxPositionAttempts = 100;

        int random = Random.Range(0, 100);

        int maxZones = random switch
        {
            < 20 => 2, //20%
            < 60 => 3, //40%
            _ => 4     //40%
        };

        List<Vector2Int> forgottenCrossroadsPositions = new();

        for (int attempt = 0; attempt < maxDistributionAttempts; attempt++)
        {
            forgottenCrossroadsPositions.Clear();

            int positionAttempts = 0;

            while (forgottenCrossroadsPositions.Count < maxZones &&
                   positionAttempts < maxPositionAttempts)
            {
                positionAttempts++;

                Vector2Int actualPos = new(
                    Random.Range(0, mapWidth),
                    Random.Range(0, mapHeight)
                );

                bool IsTooClose(Vector2Int actualPos)
                {
                    foreach (Vector2Int position in forgottenCrossroadsPositions)
                    {
                        int distance = GridUtils.ManhattanDistance(position, actualPos);

                        if (distance < minDistance)
                            return true;
                    }

                    return false;
                }

                if (IsTooClose(actualPos) || map[actualPos.y, actualPos.x] != null)
                    continue;

                forgottenCrossroadsPositions.Add(actualPos);
            }

            if (forgottenCrossroadsPositions.Count == maxZones)
                break;
        }

        foreach (var pos in forgottenCrossroadsPositions)
            SetZoneAt(pos, new ForgottenCrossroads());
    }

    private void PutWolfDenPos(Vector2Int startPos, Vector2Int grandmaPos)
    {
        const int minDistance = 3;

        List<Vector2Int> possiblePositions = new();

        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                Vector2Int pos = new(x, y);

                if (pos == startPos || pos == grandmaPos)
                    continue;

                if (map[y, x] != null &&
                    (ZoneVault.GetZoneType(map[y, x]) == ZoneType.HorizontalRiver ||
                     ZoneVault.GetZoneType(map[y, x]) == ZoneType.VerticalRiver))
                {
                    continue;
                }

                int startDistance =
                    GridUtils.ManhattanDistance(startPos, pos);

                int grandmaDistance =
                    GridUtils.ManhattanDistance(grandmaPos, pos);

                if (startDistance >= minDistance &&
                    grandmaDistance >= minDistance)
                {
                    possiblePositions.Add(pos);
                }
            }
        }

        if (possiblePositions.Count == 0)
        {
            possiblePositions = GetFallbackWolfDenPositions(
                startPos,
                grandmaPos
            );
        }

        if (possiblePositions.Count == 0)
        {
            Debug.LogError("No hay ninguna posición posible para WolfDen.");
            return;
        }

        wolfDenPos = possiblePositions[
            Random.Range(0, possiblePositions.Count)
        ];

        SetZoneAt(wolfDenPos, new WolfDen());
    }

    private List<Vector2Int> GetFallbackWolfDenPositions(
        Vector2Int startPos,
        Vector2Int grandmaPos)
    {
        List<Vector2Int> possiblePositions = new();

        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                Vector2Int pos = new(x, y);

                if (pos == startPos || pos == grandmaPos)
                    continue;

                if (map[y, x] != null &&
                    (ZoneVault.GetZoneType(map[y, x]) == ZoneType.HorizontalRiver ||
                     ZoneVault.GetZoneType(map[y, x]) == ZoneType.VerticalRiver))
                {
                    continue;
                }

                possiblePositions.Add(pos);
            }
        }

        return possiblePositions;
    }

    private void GenerateRequiredZones()
    {
        ZoneType[] requiredZones =
        {
            ZoneType.Village,
            ZoneType.Ruins,
            ZoneType.FlowerField,
            ZoneType.Swamp
        };

        foreach (ZoneType zoneType in requiredZones)
        {
            List<Vector2Int> emptyPositions = new();

            for (int y = 0; y < mapHeight; y++)
            {
                for (int x = 0; x < mapWidth; x++)
                {
                    if (map[y, x] == null)
                        emptyPositions.Add(new Vector2Int(x, y));
                }
            }

            if (emptyPositions.Count == 0)
            {
                Debug.LogError($"No space for {zoneType}");
                return;
            }

            Vector2Int position =
                emptyPositions[Random.Range(0, emptyPositions.Count)];

            SetZoneAt(position, ZoneVault.GenerateZone(zoneType));
        }
    }

    private void FillOtherZones()
    {
        List<ZoneType> allowedFillTypes = new();

        Dictionary<ZoneType, int> maxZones = new()
        {
            { ZoneType.FlowerField, 9 },
            { ZoneType.Swamp, 6 },
            { ZoneType.Village, 3 }
        };

        Dictionary<ZoneType, int> generatedZones = new()
        {
            { ZoneType.FlowerField, 1 },
            { ZoneType.Swamp, 1 },
            { ZoneType.Village, 1 }
        };

        foreach (ZoneType type in System.Enum.GetValues(typeof(ZoneType)))
        {
            if (type is not (
                ZoneType.MomHouse or
                ZoneType.GrandmaHouse or
                ZoneType.VerticalRiver or
                ZoneType.HorizontalRiver or
                ZoneType.WolfDen or
                ZoneType.Camp or
                ZoneType.Ruins or
                ZoneType.ForgottenCrossroads or
                ZoneType.None))
            {
                allowedFillTypes.Add(type);
            }
        }

        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                if (map[y, x] != null)
                    continue;

                int randomIndex = Random.Range(0, allowedFillTypes.Count);

                ZoneType selectedType = allowedFillTypes[randomIndex];

                if (!generatedZones.TryAdd(selectedType, 1))
                    generatedZones[selectedType]++;

                if (maxZones.TryGetValue(selectedType, out int maxAmount) &&
                    generatedZones[selectedType] >= maxAmount)
                {
                    allowedFillTypes.Remove(selectedType);
                }

                SetZoneAt(new Vector2Int(x, y), ZoneVault.GenerateZone(selectedType));
            }
        }
    }

    private void ImplementCamps()
    {
        const int minDistance = 3;
        const int maxCamps = 5;
        const int maxDistributionAttempts = 100;
        const int maxPositionAttempts = 100;

        List<Vector2Int> campsPos = new();

        for (int attempt = 0; attempt < maxDistributionAttempts; attempt++)
        {
            campsPos.Clear();

            int positionAttempts = 0;

            while (campsPos.Count < maxCamps &&
                   positionAttempts < maxPositionAttempts)
            {
                positionAttempts++;

                Vector2Int actualPos = new(
                    Random.Range(0, mapWidth),
                    Random.Range(0, mapHeight)
                );

                bool tooClose = false;

                foreach (var position in campsPos)
                {
                    int distance = GridUtils.ManhattanDistance(
                        position,
                        actualPos
                    );

                    if (distance < minDistance)
                    {
                        tooClose = true;
                        break;
                    }
                }

                if (tooClose || map[actualPos.y, actualPos.x] != null)
                    continue;

                campsPos.Add(actualPos);
            }

            if (campsPos.Count < maxCamps)
                continue;

            if (enemyType != EnemyType.Wolf || WolfCanLeaveDen(campsPos))
            {
                foreach (var pos in campsPos)
                    SetZoneAt(pos, new Camp());

                return;
            }
        }

        Debug.LogWarning("Could not find a valid camp distribution");
    }

    private bool WolfCanLeaveDen(List<Vector2Int> campsPos)
    {
        IReadOnlyList<Direction> directions = DirectionUtils.CardinalDirections;

        foreach (Direction direction in directions)
        {
            Vector2Int nextPos =
                wolfDenPos + DirectionUtils.GetDirectionOffset(direction);

            if (BoundsUtils.IsOutOfBounds(nextPos, mapWidth, mapHeight))
                continue;

            if (campsPos.Contains(nextPos))
                continue;

            return true;
        }

        return false;
    }

    private void ImplementRiver()
    {
        int minX = Mathf.Min(startPos.x, grandmaPos.x);
        int maxX = Mathf.Max(startPos.x, grandmaPos.x);

        int minY = Mathf.Min(startPos.y, grandmaPos.y);
        int maxY = Mathf.Max(startPos.y, grandmaPos.y);

        List<bool> possibleOrientations = new();

        if (minY + 1 < maxY)
            possibleOrientations.Add(true);

        if (minX + 1 < maxX)
            possibleOrientations.Add(false);

        if (possibleOrientations.Count == 0)
        {
            return;
        }

        bool horizontalRiver =
            possibleOrientations[
                Random.Range(0, possibleOrientations.Count)
            ];

        if (horizontalRiver)
        {
            int riverY = Random.Range(minY + 1, maxY);

            for (int x = 0; x < mapWidth; x++)
            {
                PlaceRiverTile(x, riverY, startPos, ZoneType.HorizontalRiver);
            }
        }
        else
        {
            int riverX = Random.Range(minX + 1, maxX);

            for (int y = 0; y < mapHeight; y++)
            {
                PlaceRiverTile(riverX, y, startPos, ZoneType.VerticalRiver);
            }
        }
    }

    private bool HasEnoughAccessibleTilesBeforeRiver()
    {
        bool[,] visited = new bool[mapHeight, mapWidth];
        Queue<Vector2Int> queue = new();

        queue.Enqueue(startPos);
        visited[startPos.y, startPos.x] = true;

        int accessibleTiles = 0;

        Vector2Int[] directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            accessibleTiles++;

            foreach (Vector2Int direction in directions)
            {
                Vector2Int next = current + direction;

                if (!IsValidPosition(next))
                    continue;

                visited[next.y, next.x] = true;
                queue.Enqueue(next);
            }
        }

        bool IsValidPosition(Vector2Int pos)
        {
            if (BoundsUtils.IsOutOfBounds(pos, mapWidth, mapHeight))
                return false;

            if (visited[pos.y, pos.x])
                return false;

            ZoneData zone = map[pos.y, pos.x];

            return zone == null ||
                ZoneVault.GetZoneType(zone) is not (ZoneType.VerticalRiver or ZoneType.HorizontalRiver);
        }

        return accessibleTiles >= MinAccessibleTilesBeforeRiver;
    }

    private void PlaceRiverTile(
        int x,
        int y,
        Vector2Int startPos,
        ZoneType riverType)
    {
        Vector2Int pos =
            new(x, y);

        if (
            pos != startPos &&
            pos != grandmaPos)
        {
            SetZoneAt(pos, ZoneVault.GenerateZone(riverType));
        }
    }

    public void OnSwapingZone(
        Player player,
        Direction direction,
        Side side)
    {
        var moveResult =
            CanSwapZone(
                player.NetworkMapPos.Value,
                direction
            );

        if (!moveResult.canMove)
        {
            LogManager.Log(
                $"Cannot move {direction}. Out of bounds."
            );

            return;
        }

        Vector2Int newPos =
            moveResult.newPos;

        if (player.State.Value == PlayerState.Transitioning)
            return;

        player.RequestZoneTransitionServerRpc(direction, newPos);

        UIManager.Instance.PlayZoneTransition(
            () =>
            {
                player.NearbyObjects.ClearNearbyObjects();
                
                player.SetNetworkMapPosServerRpc(newPos, direction, side);
            },
            player
        );
    }

    public Vector3 GetPlayerEntryPoint(
        Player player,
        Direction direction,
        Vector2Int newPos,
        Side side)
    {
        PlayerManager playerManager = PlayerManager.Instance;
        Player hostPlayer = playerManager != null
            ? playerManager.GetPlayerById(NetworkManager.ServerClientId)
            : null;

        ZoneData currentZoneData =
            map[newPos.y, newPos.x];

        Vector3[] entryPoints =
            currentZoneData.GetPlayerEntryPoint(
                player == hostPlayer
            );

        return currentZoneData.GetEntryPoint(
            direction,
            entryPoints,
            side
        );
    }

    private (bool canMove, Vector2Int newPos) CanSwapZone(
        Vector2Int position,
        Direction direction)
    {
        if (map[position.y, position.x]
            .blockedDirections.Contains(direction))
            return (false, position);

        Vector2Int? nextPos = GridUtils.GetNeighborPosition(
            map,
            position,
            direction,
            zone => true
        );

        return nextPos.HasValue
            ? (true, nextPos.Value)
            : (false, position);
    }

    public void TeleportPlayer(Player player)
    {
        player.CompleteForgottenCrossroadsTeleportServerRpc();
    }

    public void ApplyZoneMoveVisual(Player player, Vector2Int position, Direction direction, Side side)
    {
        if (player == null ||
            BoundsUtils.IsOutOfBounds(position, mapWidth, mapHeight) ||
            map[position.y, position.x] == null)
            return;

        Vector3 target = GetPlayerEntryPoint(player, direction, position, side);
        if (player.TryGetComponent<NetworkTransform>(out var networkTransform))
        {
            networkTransform.Teleport(
                target,
                player.transform.rotation,
                player.transform.localScale
            );
        }
        else
        {
            player.transform.position = target;
        }
    }

    public void ApplyForgottenCrossroadsTeleportVisual(Player player, Vector2Int position)
    {
        PlayerManager playerManager = PlayerManager.Instance;
        Player hostPlayer = playerManager != null
            ? playerManager.GetPlayerById(NetworkManager.ServerClientId)
            : null;

        if (player == null ||
            BoundsUtils.IsOutOfBounds(position, mapWidth, mapHeight) ||
            map[position.y, position.x] == null)
            return;

        Vector3 target = map[position.y, position.x]
            .GetPlayerTpPosition(player == hostPlayer);

        if (player.TryGetComponent<NetworkTransform>(out var networkTransform))
        {
            networkTransform.Teleport(target, player.transform.rotation, player.transform.localScale);
        }
        else
        {
            player.transform.position = target;
        }
    }

    public void UpdateChestUINetworking(Vector2Int position)
    {
        map[position.y, position.x].chestOpened = true;

        Player actualPlayer = GetLocalPlayer();

        Player otherPlayer = GetOtherPlayer(actualPlayer);

        UpdateChestSprite(actualPlayer, position);
        UpdateChestSprite(otherPlayer, position);

        OnChestOpened?.Invoke(position);
    }

    private void UpdateChestSprite(Player player, Vector2Int position)
    {
        if (player == null)
            return;

        if (player.NetworkMapPos.Value != position)
            return;

        Chest[] chests = player.currentZone.GetComponentsInChildren<Chest>();

        if (chests == null)
            return;

        foreach (var chest in chests)
        {
            chest.GetComponent<SpriteRenderer>().sprite =
                chest.GetSprite();
        }
    }
}

public enum EnemyType
{
    Wolf,
    Owl,
    None
}