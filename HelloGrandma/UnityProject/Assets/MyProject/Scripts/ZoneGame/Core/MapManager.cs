using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.UIElements;
using Random = UnityEngine.Random;

public class MapManager : MonoBehaviour
{
    public static MapManager instance { get; private set; }

    [Header("Map Seed")]
    [SerializeField] private bool useFixedSeed = false;
    [SerializeField] private int fixedSeed = 12345;

    public int MapSeed { get; private set; }
    
    public bool IsMapReady { get; private set; } = false;

    private readonly HashSet<ulong> readyPlayers = new();

    public bool ArePlayersRegistered =>
        player1 != null && player2 != null;

    public Vector2Int grandmaPos;

    public Vector2Int startPos;

    public Vector2Int wolfDenPos;

    public const int mapWidth = 7;
    public const int mapHeight = 7;
    private const int MinAccessibleTilesBeforeRiver = 10;

    public ZoneData[,] map = new ZoneData[mapHeight, mapWidth];

    [SerializeField] private Vector3 player1RealPos;
    [SerializeField] private Vector3 player2RealPos;

    private const string ZonePrefabPath = "Prefabs/Zones/";

    private Player player1;
    private Player player2;

    private bool roleSelectorInitializationRequested = false;

    public Player Player1 => player1;
    public Player Player2 => player2;


    public Wolf wolf;

    public Owl owl;

    public event Action<Vector2Int> OnChestOpened;

    public EnemyType enemyType = EnemyType.None;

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

    public void RegisterPlayer(Player player, bool isServer)
    {
        if (player1 == null)
        {
            player1 = player;
            player1.name = player.IsOwner ? PlayerPrefs.GetString("PlayerName", "Player 1") : "Esperando jugador...";
        }
        else if (player2 == null && player != player1)
        {
            player2 = player;
            player2.name = player.IsOwner ? PlayerPrefs.GetString("PlayerName", "Player 2") : "Esperando jugador...";
        }

        if (RoleSelectorUI.Instance != null)
            RoleSelectorUI.Instance.RefreshPlayers();

        if (isServer &&
            player1 != null &&
            !roleSelectorInitializationRequested)
        {
            roleSelectorInitializationRequested = true;
            player1.InitRoleSelector();
        }

        if (isServer && ArePlayersRegistered && !IsMapReady)
        {
            MakeRandomMap();
            //TestMapGeneration();
        }
    }

    public void RegisterPlayerReady(Player player)
    {
        readyPlayers.Add(player.OwnerClientId);

        if (readyPlayers.Count != 2)
            return;

        player1.RequestPlayerNameRpc();
        player2.RequestPlayerNameRpc();
    }

    public void UnregisterPlayer(Player player)
    {
        if (player == player1)
        {
            player1 = null;
        }
        else if (player == player2)
        {
            player2 = null;
        }

        IsMapReady = false;

        readyPlayers.Remove(player.OwnerClientId);

        if (RoleSelectorUI.Instance != null)
            RoleSelectorUI.Instance.RefreshPlayers();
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
    
    public Player GetOtherPlayer(Player player)
    {
        if (player == player1)
            return player2;

        if (player == player2)
            return player1;

        return null;
    }

    public Player GetPlayerById(ulong playerId)
    {
        if (player1 != null && playerId == player1.OwnerClientId)
            return player1;

        if (player2 != null && playerId == player2.OwnerClientId)
            return player2;

        return null;
    }

    public Player GetLocalPlayer()
    {
        if (Player1 != null && Player1.IsOwner)
            return Player1;

        if (Player2 != null && Player2.IsOwner)
            return Player2;

        return null;
    }

    public void MakeRandomMap()
    {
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
        Debug.Log(
            $"Configured Enemy: {enemyType}"
        );

        try
        {
            GenerateMap();
        }
        finally
        {
            Random.state = previousState;
        }
    }

    public void GenerateMap()
    {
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

                PutRabbinDenInMap();

                GenerateRequiredZones();

                FillOtherZones();

                ResourcesGenerator.Instance.Init();
                
                //startPos = GoTo(ZoneType.GrandmaHouse, startPos);
                
                
                /*
                UnlockDiscoveredZone(
                    new ZoneType[] { ZoneType.MomHouse, ZoneType.Village, ZoneType.RabbitDen },
                    new Player[] { player1, player2 });
                */

                player1.NetworkMapPos.Value = startPos;
                player2.NetworkMapPos.Value = startPos;

                PrintMap();
                CreateInitialZones();
                IsMapReady = true;
                SendMapToClient();

                return;
            }
        }

        Debug.LogError(
            "Can't generate a valid map in 100 attempts."
        );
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
                Debug.Log("Wolf is the main enemy");
                wolf.Init();
                break;

            case EnemyType.Owl:
                Debug.Log("Owl is the main enemy");
                owl.Init();
                break;
            
            default:
                Debug.Log("Main enemy is None");
                break;
        }
    }

    private void UnlockDiscoveredZone(ZoneType[] zoneTypes, Player[] players)
    {
        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                ZoneData zone = map[y, x];

                if (zoneTypes.Contains(zone.type))
                {
                    foreach (var player in players)
                    {
                        player.discoveredZones.Add(new Vector2Int(x, y));
                    }
                }
            }
        }
    }

    private void TestMapGeneration()
    {
        const int testCount = 20;
        const int maxAttempts = 100;

        for (int test = 0; test < testCount; test++)
        {
            bool success = false;

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                map = new ZoneData[mapHeight, mapWidth];

                GenerateStartPositions();
                InitPlayersInfo();
                ImplementRiver();

                if (!HasEnoughAccessibleTilesBeforeRiver())
                    continue;

                PutWolfDenPos(startPos, grandmaPos);
                ImplementCamps();
                PutRabbinDenInMap();
                GenerateRequiredZones();
                FillOtherZones();

                Debug.Log($"===== MAPA {test + 1} =====");
                PrintMap(false);
                PrintZoneCount();

                success = true;
                break;
            }

            if (!success)
                Debug.LogWarning($"No se pudo generar el mapa {test + 1}");
        }
    }

    private void PrintZoneCount()
    {
        Dictionary<ZoneType, int> zones = new();

        foreach (ZoneData zone in map)
        {
            zones[zone.type] = zones.GetValueOrDefault(zone.type) + 1;
        }

        foreach (var zone in zones)
        {
            Debug.Log($"{zone.Key} => {zone.Value}");
        }
    }

    private Vector2Int GoTo(ZoneType zoneType, Vector2Int initialPos)
    {
        List<Vector2Int> zoneTypePositions = new();

        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                ZoneData zone = map[y, x];

                if (zone.type == zoneType)
                    zoneTypePositions.Add(new(x, y));
            }
        }

        int nearestDistance = int.MaxValue;
        Vector2Int nearestPos = new(-1, -1);

        foreach (var pos in zoneTypePositions)
        {
            int distance = Mathf.Abs(pos.x - initialPos.x) +
                Mathf.Abs(pos.y - initialPos.y);

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestPos = pos;
            }
        }

        return nearestPos == new Vector2Int(-1, -1) ? startPos : nearestPos;
    }

    private void GenerateStartPositions()
    {
        startPos = new Vector2Int(
            Random.Range(0, mapWidth),
            Random.Range(0, mapHeight)
        );

        grandmaPos = GrandmaHousePos(startPos);

        map[startPos.y, startPos.x] = new MomHouse();
        map[grandmaPos.y, grandmaPos.x] = new GrandmaHouse();
    }

    private void SendMapToClient()
    {
        ZoneType[] zoneTypes =
            new ZoneType[mapWidth * mapHeight];

        List<ItemType> chestItemTypesList =
            new();

        List<int> chestAmountsList =
            new();

        int[] chestItemCounts =
            new int[mapWidth * mapHeight];

        int index = 0;

        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                ZoneData zone = map[y, x];

                zoneTypes[index] = zone.type;

                int itemCount = zone.chestInventory.Items.Count;

                chestItemCounts[index] = itemCount;

                foreach (var item in
                         zone.chestInventory.Items)
                {
                    chestItemTypesList.Add(item.Item);
                    chestAmountsList.Add(item.Amount);
                }

                index++;
            }
        }

        player1.SendMapClientRpc(
            zoneTypes,
            chestItemTypesList.ToArray(),
            chestAmountsList.ToArray(),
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

                map[y, x] = zone;

                index++;
            }
        }

        InitPlayersInfo();

        CreateInitialZones();

        IsMapReady = true;

        PrintMap();
    }

    private void InitPlayersInfo()
    {
        if (player1 == null ||
            player2 == null)
        {
            return;
        }

        player1.transform.position =
            player1RealPos;

        player2.transform.position =
            player2RealPos;
    }

    private void CreateInitialZones()
    {
        if (player1 == null ||
            player2 == null)
        {
            return;
        }

        CreatePlayerZone(player1);

        CreatePlayerZone(player2);
    }

    public void CreatePlayerZone(Player player, Direction direction = Direction.South)
    {
        if (player.currentZone != null)
        {
            Destroy(player.currentZone);
        }

        Vector2Int position = player.NetworkMapPos.Value;

        ZoneData zoneData = map[position.y, position.x];

        GameObject prefab = LoadZone(zoneData.type);

        if (prefab == null)
            return;

        Vector3 zonePosition = zoneData.GetPlayerZonePosition(player == player1);

        GameObject zone = Instantiate(
            prefab,
            zonePosition,
            Quaternion.identity
        );

        player.currentZone = zone;

        Zone currentZone = zone.GetComponent<Zone>();

        Chest[] chests = zone.GetComponentsInChildren<Chest>(true);

        foreach (Chest chest in chests)
        {
            chest.Init(GameObject.Find("ChestPanel").GetComponent<ChestUI>(), zoneData.chestOpened);
            chest.inventory = zoneData.chestInventory;
        }

        if (player.IsOwner)
        {
            if (chests.Length > 0)
                chests[0].chestUI.SetInventory(
                    zoneData.chestInventory);

            if (player.discoveredZones.Add(position))
                player.UpdateDiscoveredZonesStatsRpc(position);
        }

        currentZone.Setup(
            position,
            map
        );

        if (NetworkManager.Singleton.IsServer &&
            zoneData.type == ZoneType.HorizontalRiver &&
            zoneData.firstRiverDirection == Direction.None &&
            (direction == Direction.North || direction == Direction.South))
        {
            player1.SendFirstRiverDirectionServerRpc(
                position,
                direction switch
                {
                    Direction.North => Direction.South,
                    Direction.South => Direction.North,
                    _ => direction
                });
        }

        if (zoneData.type == ZoneType.HorizontalRiver ||
            zoneData.type == ZoneType.VerticalRiver)
        {
            River actualRiver = zone.GetComponent<River>();
            actualRiver.Init(position);
        }

        if (zoneData.type == ZoneType.Swamp)
        {
            SwampZone swamp = zone.GetComponent<SwampZone>();
            swamp.Init(position, player);
        }
    }

    private GameObject LoadZone(ZoneType zoneType)
    {
        GameObject prefab =
            Resources.Load<GameObject>(
                ZonePrefabPath + zoneType.ToString()
            );

        if (prefab != null) return prefab;

        return Resources.Load<GameObject>(
                ZonePrefabPath + "MomHouse");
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

    private void PutRabbinDenInMap()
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

        List<Vector2Int> rabbitDenPos = new();

        for (int attempt = 0; attempt < maxDistributionAttempts; attempt++)
        {
            rabbitDenPos.Clear();

            int positionAttempts = 0;

            while (rabbitDenPos.Count < maxZones &&
                   positionAttempts < maxPositionAttempts)
            {
                positionAttempts++;

                Vector2Int actualPos = new(
                    Random.Range(0, mapWidth),
                    Random.Range(0, mapHeight)
                );

                bool IsTooClose(Vector2Int actualPos)
                {
                    foreach (Vector2Int position in rabbitDenPos)
                    {
                        int distance = Mathf.Abs(position.y - actualPos.y)
                                     + Mathf.Abs(position.x - actualPos.x);

                        if (distance < minDistance)
                            return true;
                    }

                    return false;
                }

                if (IsTooClose(actualPos) || map[actualPos.y, actualPos.x] != null)
                    continue;

                rabbitDenPos.Add(actualPos);
            }

            if (rabbitDenPos.Count == maxZones)
                break;
        }

        foreach (var pos in rabbitDenPos)
            map[pos.y, pos.x] = new RabbitDen();

        Debug.Log($"Se han colocado {rabbitDenPos.Count} madrigueras del conejo de {maxZones} máximas disponibles");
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
                    (map[y, x].type == ZoneType.HorizontalRiver ||
                     map[y, x].type == ZoneType.VerticalRiver))
                {
                    continue;
                }

                int startDistance =
                    Mathf.Abs(startPos.x - x) +
                    Mathf.Abs(startPos.y - y);

                int grandmaDistance =
                    Mathf.Abs(grandmaPos.x - x) +
                    Mathf.Abs(grandmaPos.y - y);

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

        map[wolfDenPos.y, wolfDenPos.x] = new WolfDen();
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
                    (map[y, x].type == ZoneType.HorizontalRiver ||
                     map[y, x].type == ZoneType.VerticalRiver))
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

            map[position.y, position.x] = ZoneVault.GenerateZone(zoneType);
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
                ZoneType.RabbitDen))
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

                map[y, x] = ZoneVault.GenerateZone(selectedType);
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
                    int distance = Mathf.Abs(position.y - actualPos.y)
                                 + Mathf.Abs(position.x - actualPos.x);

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
                    map[pos.y, pos.x] = new Camp();

                Debug.Log($"Se han colocado {maxCamps} campamentos al intento {attempt}");
                return;
            }
        }

        Debug.LogWarning("No se ha encontrado una distribución válida de campamentos.");
    }

    private bool WolfCanLeaveDen(List<Vector2Int> campsPos)
    {
         Direction[] directions =
         {
            Direction.North,
            Direction.South,
            Direction.East,
            Direction.West
         };

        foreach (Direction direction in directions)
        {
            var moveResult = CanSwapZone(wolfDenPos, direction);

            if (!moveResult.canMove)
                continue;

            if (campsPos.Contains(moveResult.newPos))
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
            if (pos.x < 0 || pos.x >= mapWidth ||
                pos.y < 0 || pos.y >= mapHeight)
                return false;

            if (visited[pos.y, pos.x])
                return false;

            ZoneData zone = map[pos.y, pos.x];

            return zone == null ||
                zone.type is not (ZoneType.VerticalRiver or ZoneType.HorizontalRiver);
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
            map[y, x] =
                ZoneVault.GenerateZone(
                    riverType
                );
        }
    }

    private void PrintMap(bool showPIconOnMap = true)
    {
        StringBuilder mapLayout =
            new();

        mapLayout.AppendLine(
            "\n=== MAP GRID (7x7) ==="
        );

        for (
            int y = mapHeight - 1;
            y >= 0;
            y--)
        {
            for (
                int x = 0;
                x < mapWidth;
                x++)
            {
                Vector2Int currentPos =
                    new(x, y);

                if (
                    player1 != null &&
                    currentPos ==
                    player1.NetworkMapPos.Value &&
                    showPIconOnMap)
                {
                    mapLayout.Append("[P]");
                }
                else if (
                    currentPos == grandmaPos)
                {
                    mapLayout.Append("[A]");
                }
                else if (
                    map[y, x] != null)
                {
                    string zoneName =
                        map[y, x]
                            .GetType()
                            .Name;

                    string tag =
                        zoneName.Length >= 2
                            ? zoneName.Substring(
                                0,
                                2)
                            : zoneName.PadRight(2);

                    mapLayout.Append(
                        $"[{tag}]"
                    );
                }
                else
                {
                    mapLayout.Append("[??]");
                }
            }

            mapLayout.AppendLine();
        }

        Debug.Log(
            mapLayout.ToString()
        );
    }

    public void OnSwapingZone(
        Player player,
        Direction direction,
        Side side)
    {
        PlayerMoveResult moveResult =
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

        UIManager.Instance.PlayZoneTransition(
            () =>
            {
                player.NearbyObjects.ClearNearbyObjects();
                
                Vector3 entryPosition =
                    GetPlayerEntryPoint(
                        player,
                        direction,
                        newPos,
                        side
                    );

                if (player.TryGetComponent<NetworkTransform>(out var networkTransform))
                {
                    networkTransform.Teleport(
                        entryPosition,
                        player.transform.rotation,
                        player.transform.localScale
                    );
                }
                else
                {
                    player.transform.position = entryPosition;
                }

                player.SetNetworkMapPosServerRpc(
                    newPos,
                    direction
                );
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
        ZoneData currentZoneData =
            map[newPos.y, newPos.x];

        Vector3[] entryPoints =
            currentZoneData.GetPlayerEntryPoint(
                player == player1
            );

        return currentZoneData.GetEntryPoint(
            direction,
            entryPoints,
            side
        );
    }

    private PlayerMoveResult CanSwapZone(
        Vector2Int position,
        Direction direction)
    {
        if (map[position.y, position.x].blockedDirections.Contains(direction))
            return new PlayerMoveResult(false, position);

        Vector2Int newPos = position;

        switch (direction)
        {
            case Direction.North:
                newPos.y++;
                break;

            case Direction.South:
                newPos.y--;
                break;

            case Direction.East:
                newPos.x++;
                break;

            case Direction.West:
                newPos.x--;
                break;
        }

        return new PlayerMoveResult(
            newPos.x >= 0 &&
            newPos.x < mapWidth &&
            newPos.y >= 0 &&
            newPos.y < mapHeight,
            newPos
        );
    }

    public void TeleportPlayer(
        Player player,
        Vector2Int newPos)
    {
        Vector3 tpPos = map[newPos.y, newPos.x].GetPlayerTpPosition(player == player1);

        player.transform.position = tpPos;

        player.SetNetworkMapPosServerRpc(
            newPos,
            Direction.East,
            false
        );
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

    private struct PlayerMoveResult
    {
        public bool canMove;
        public Vector2Int newPos;

        public PlayerMoveResult(
            bool canMove,
            Vector2Int newPos)
        {
            this.canMove = canMove;
            this.newPos = newPos;
        }
    }
}

public enum EnemyType
{
    Wolf,
    Owl,
    None
}