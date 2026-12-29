using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using Random = UnityEngine.Random;

public class Owl : NetworkBehaviour
{
    private bool readyToMove = false;
    
    private const float minCurseInterval = 75f;
    private const float maxCurseInterval = 105f;
    private const float cursingDuration = 10f;

    private const float minExpansionInterval = 45f;
    private const float maxExpansionInterval = 60f;

    private float expansionTime;

    private const int zonesPerCurse = 4;

    private int mapWidth;
    private int mapHeight;

    private float time = 0;

    private ZoneData[,] map;

    private readonly HashSet<Vector2Int> cursedZones = new();

    private bool isCurseActive = false, isPreparingCurse;

    private OwlUI owlUI;

    public event Action OnCurseStateChanged;

    private readonly NetworkVariable<int> cursedZonesCount = new();

    public int CursedZonesCount => cursedZonesCount.Value;

    private IReadOnlyList<Player> Players => PlayerManager.Instance.Players;

    public event NetworkVariable<int>.OnValueChangedDelegate OnCursedZonesCountChanged
    {
        add => cursedZonesCount.OnValueChanged += value;
        remove => cursedZonesCount.OnValueChanged -= value;
    }

    public bool IsZoneCursed(Vector2Int pos) => cursedZones.Contains(pos);

    public NetworkVariable<OwlState> State = new(
        OwlState.Resting,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public void Init()
    {
        if (IsServer)
        {
            readyToMove = false;

            PlayerManager playerManager = PlayerManager.Instance;
            if (playerManager == null || Players.Count != 2)
                return;

            Player hostPlayer = playerManager.GetPlayerById(NetworkManager.ServerClientId);
            Player clientPlayer = playerManager.GetOtherPlayer(hostPlayer);

            if (hostPlayer == null || clientPlayer == null)
                return;
        }

        map = MapManager.Instance.map;
        mapHeight = MapManager.mapHeight;
        mapWidth = MapManager.mapWidth;

        if (IsServer)
        {
            readyToMove = true;
            ResetCurseTimer();
            ResetExpansionTimer();
        }
    }
    
    private void ResetCurseTimer()
    {
        time = Random.Range(minCurseInterval, maxCurseInterval);
        //time = 10f; // For testing purposes
    }

    private void ResetExpansionTimer()
    {
        expansionTime = Random.Range(minExpansionInterval, maxExpansionInterval);
        //expansionTime = 15f;
    }

    private void Awake()
    {
        owlUI = GameObject.Find("OwlPanel").GetComponent<OwlUI>();
    }

    private void Update()
    {
        if (!IsServer || !readyToMove
            || isPreparingCurse || State.Value == OwlState.Cursing)
            return;

        if (isCurseActive)
        {
            expansionTime -= Time.deltaTime;

            if (expansionTime <= 0 &&
                Players.All(player => player.State.Value != PlayerState.Transitioning))
            {
                AddNewCursedZone();
            }

            return;
        }

        time -= Time.deltaTime;

        if (time <= 0)
        {
            StartCoroutine(CursingZoneCoroutine());
        }
    }

    private IEnumerator CursingZoneCoroutine()
    {
        State.Value = OwlState.Cursing;

        yield return new WaitForSeconds(cursingDuration);

        OrganizeCursedZones();
    }

    private void OrganizeCursedZones()
    {
        if (isPreparingCurse)
            return;

        isPreparingCurse = true;
        StartCoroutine(OrganizeCursedZonesCoroutine());
    }

    private void AddNewCursedZone()
    {
        HashSet<Vector2Int> candidates = new();

        foreach (Vector2Int pos in cursedZones.ToList())
        {
            foreach (var item in DirectionUtils.CardinalDirections)
            {
                Vector2Int offset = DirectionUtils.GetDirectionOffset(item);

                Vector2Int next = pos + offset;

                if (next.x < 0 || next.x >= mapWidth ||
                    next.y < 0 || next.y >= mapHeight)
                    continue;

                if (cursedZones.Contains(next))
                    continue;

                ZoneData nextZone = map[next.y, next.x];

                if (ZoneVault.GetZoneType(nextZone) is ZoneType.Camp)
                    continue;

                HashSet<Vector2Int> expandedZones = new(cursedZones)
                {
                    next
                };

                List<ZoneData> rivers = map.Cast<ZoneData>()
                 .Where(zone =>
                 {
                     ZoneType type = ZoneVault.GetZoneType(zone);

                     return (type == ZoneType.HorizontalRiver ||
                             type == ZoneType.VerticalRiver)
                             && expandedZones.Contains(zone.position);
                 })
                 .ToList();

                if (!Players.All(player => HasAvailableExit(player, expandedZones, rivers)) ||
                    !CampsHaveAvailableExit(expandedZones))
                    continue;

                if (!Players.All(player =>
                {
                    Vector2Int pos = player.NetworkMapPos.Value;

                    return !expandedZones.Contains(pos) ||
                           CanPlayerReachAllCursedZones(pos, expandedZones, next);
                }))
                    continue;

                candidates.Add(next);
            }
        }

        if (candidates.Count == 0)
        {
            ResetExpansionTimer();
            Debug.LogWarning("Owl could not find a valid cursed zone");
            return;
        }

        Vector2Int newCursedZone = candidates.ElementAt(
            Random.Range(0, candidates.Count));

        cursedZonesCount.Value++;

        AddNewCursedZoneRpc(newCursedZone);

        ResetExpansionTimer();
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    private void AddNewCursedZoneRpc(Vector2Int newCursedZone)
    {
        ZoneData actualZone = map[newCursedZone.y, newCursedZone.x];

        foreach (Direction direction in DirectionUtils.CardinalDirections)
        {
            Vector2Int next = newCursedZone + DirectionUtils.GetDirectionOffset(direction);

            if (next.x < 0 || next.x >= mapWidth ||
                next.y < 0 || next.y >= mapHeight)
                continue;

            ZoneData nextZone = map[next.y, next.x];

            Direction oppositeDirection = DirectionUtils.GetOppositeDirection(direction);

            if (cursedZones.Contains(next))
            {
                actualZone.blockedDirections.Remove(direction);
                nextZone.blockedDirections.Remove(oppositeDirection);

                continue;
            }

            actualZone.blockedDirections.Add(direction);
            nextZone.blockedDirections.Add(oppositeDirection);
        }

        cursedZones.Add(newCursedZone);

        owlUI.PlayCurseStartAnimation();

        OnCurseStateChanged?.Invoke();

        UpdatePlayerCurrentZone();
    }

    private IEnumerator OrganizeCursedZonesCoroutine()
    {
        yield return new WaitUntil(() =>
            Players.All(player => player.State.Value != PlayerState.Transitioning)
        );

        const int maxAttempts = 20;
        bool success = false;

        for (int i = 0; i < maxAttempts; i++)
        {
            Vector2Int startPos = GetCurseStartPosition();
            List<Vector2Int> generatedZones = GenerateCurseShape(startPos);

            if (generatedZones.Count != zonesPerCurse)
                continue;

            HashSet<Vector2Int> cursed = new(generatedZones);

            List<ZoneData> rivers = map.Cast<ZoneData>()
             .Where(zone =>
             {
                 ZoneType type = ZoneVault.GetZoneType(zone);

                 return (type == ZoneType.HorizontalRiver ||
                         type == ZoneType.VerticalRiver)
                         && cursed.Contains(zone.position);
             })
             .ToList();

            if (!Players.All(player => HasAvailableExit(player, cursed, rivers)) ||
                !CampsHaveAvailableExit(cursed))
                continue;

            if (!Players.All(player =>
            {
                Vector2Int pos = player.NetworkMapPos.Value;

                return !cursed.Contains(pos) ||
                       CanPlayerReachAllCursedZones(pos, cursed);
            }))
                continue;

            if (!DistributePurificationFragments(generatedZones))
            {
                RemoveFragments();
                continue;
            }

            ResetExpansionTimer();
            isCurseActive = true;
            State.Value = OwlState.WaitingForPurification;
            cursedZonesCount.Value += generatedZones.Count;
            
            ApplyCurseRpc(generatedZones.ToArray());

            success = true;
            break;
        }

        if (!success)
        {
            Debug.LogWarning("Owl could not find a valid curse region");

            State.Value = OwlState.Resting;
            ResetCurseTimer();
        }
        else
        {
            StartCoroutine(ClearCurseByAmulet());
        }

        isPreparingCurse = false;
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    private void ApplyCurseRpc(Vector2Int[] zones)
    {
        cursedZones.Clear();
        cursedZones.UnionWith(zones);

        foreach (Vector2Int pos in zones)
        {
            ZoneData actualZone = map[pos.y, pos.x];

            foreach (Direction dir in DirectionUtils.CardinalDirections)
            {
                Vector2Int next = pos + DirectionUtils.GetDirectionOffset(dir);

                if (BoundsUtils.IsOutOfBounds(next, mapWidth, mapHeight))
                    continue;

                if (cursedZones.Contains(next))
                    continue;

                ZoneData nextZone = map[next.y, next.x];

                actualZone.blockedDirections.Add(dir);

                nextZone.blockedDirections.Add(DirectionUtils.GetOppositeDirection(dir));
            }
        }

        owlUI.PlayCurseStartAnimation();

        OnCurseStateChanged?.Invoke();

        UpdatePlayerCurrentZone();
    }

    private bool CanPlayerReachAllCursedZones(
        Vector2Int playerPos,
        HashSet<Vector2Int> cursedZones,
        Vector2Int? pendingCursedZone = null)
    {
        if (!cursedZones.Contains(playerPos))
            return false;

        Queue<Vector2Int> positionsToVisit = new();
        positionsToVisit.Enqueue(playerPos);

        HashSet<Vector2Int> visitedPositions = new() { playerPos };

        while (positionsToVisit.Count > 0)
        {
            Vector2Int actualPos = positionsToVisit.Dequeue();

            foreach (Direction direction in DirectionUtils.CardinalDirections)
            {
                Vector2Int? nextPos = GridUtils.GetNeighborPosition(
                    map,
                    actualPos,
                    direction,
                    zone => cursedZones.Contains(zone.position)
                );

                if (!nextPos.HasValue)
                    continue;

                bool connectionWillBeOpened =
                    pendingCursedZone.HasValue &&
                    (
                        (actualPos == pendingCursedZone.Value &&
                         cursedZones.Contains(nextPos.Value)) ||

                        (nextPos.Value == pendingCursedZone.Value &&
                         cursedZones.Contains(actualPos))
                    );

                if (!connectionWillBeOpened &&
                    map[actualPos.y, actualPos.x].blockedDirections.Contains(direction))
                    continue;

                if (!visitedPositions.Add(nextPos.Value))
                    continue;

                positionsToVisit.Enqueue(nextPos.Value);
            }
        }

        return visitedPositions.Count == cursedZones.Count;
    }

    private bool CampsHaveAvailableExit(HashSet<Vector2Int> cursed)
    {
        foreach (ZoneData zone in map)
        {
            if (ZoneVault.GetZoneType(zone) != ZoneType.Camp)
                continue;

            if (!HasAtLeastOneExit(zone.position, cursed))
                return false;
        }

        return true;
    }

    private IEnumerator ClearCurseByAmulet()
    {
        if (!Players.Any(player => CanPurify(player)))
            yield break;

        yield return new WaitForSeconds(5f);

        if (!isCurseActive)
            yield break;

        PurifyCurse(isTalisman: true);
    }

    private bool CanPurify(Player player)
    {
        ItemType itemType = player.inventory.TryToGet(ItemType.AncestralTalisman);

        return Random.Range(0, 100) < ItemVault.GetBuffValue(itemType, BuffApplierType.Owl);
    }

    private bool HasAvailableExit(Player player, 
        HashSet<Vector2Int> cursed, 
        List<ZoneData> rivers)
    {
        Vector2Int playerPos = player.NetworkMapPos.Value;

        if (!HasAtLeastOneExit(playerPos, cursed))
            return false;

        if (!cursed.Contains(playerPos))
            return true;

        int riverCount = rivers.Count;
        int riversBridged = rivers.Count(r => r.riverBridged);

        if (riverCount == riversBridged)
            return true;
        
        if (player.Role.Value != PlayerRole.Builder)
            return false;

        int missingLogs = riverCount - riversBridged;

        int availableLogs = player.inventory.GetAmount(ItemType.Log);
        int availableBranches = player.inventory.GetAmount(ItemType.Branch);

        int logsToCraft = Mathf.Max(0, missingLogs - availableLogs);

        int requiredBranches = logsToCraft * CraftingSystem.branchesForLog;

        if (availableBranches < requiredBranches)
            return false;

        return true;
    }

    private bool HasAtLeastOneExit(Vector2Int pos, HashSet<Vector2Int> cursed)
    {
        foreach (Vector2Int dir in new Vector2Int[] { Vector2Int.up,
            Vector2Int.down, Vector2Int.left, Vector2Int.right })
        {
            Vector2Int next = pos + dir;
            
            if (next.x < 0 || next.x >= mapWidth ||
                next.y < 0 || next.y >= mapHeight)
                continue;

            if (cursed.Contains(pos) != cursed.Contains(next))
                continue;

            ZoneData nextZone = map[next.y, next.x];

            if ((ZoneVault.GetZoneType(nextZone) == ZoneType.HorizontalRiver
                || ZoneVault.GetZoneType(nextZone) == ZoneType.VerticalRiver) && !nextZone.riverBridged)
                continue;

            return true;
        }
        
        return false;
    }

    private Vector2Int GetCurseStartPosition()
    {
        List<(Vector2Int pos, int weight)> candidates = new();

        foreach (ZoneData zone in map)
        {
            Vector2Int pos = zone.position;

            if (ZoneVault.GetZoneType(zone) == ZoneType.Camp)
                continue;

            int distance = Players.Min(player =>
                GridUtils.ManhattanDistance(pos, player.NetworkMapPos.Value));

            //int distance = GridUtils.ManhattanDistance(pos, p2Pos);

            int weight = distance switch
            {
                0 => 30,
                1 => 20,
                2 => 10,
                3 => 3,
                _ => 1
            };

            candidates.Add((pos, weight));
        }

        int totalWeight = candidates.Sum(c => c.weight);
        int random = Random.Range(0, totalWeight);

        foreach (var (pos, weight) in candidates)
        {
            random -= weight;

            if (random < 0)
                return pos;
        }

        return PlayerManager.Instance.GetPlayerById(NetworkManager.ServerClientId).NetworkMapPos.Value;
    }

    private void RemoveFragments()
    {
        foreach (var zone in map)
        {
            int fragmentsAmount = zone.chestInventory.GetAmount(ItemType.PurificationFragment);

            if (fragmentsAmount > 0)
                zone.chestInventory.Remove(ItemType.PurificationFragment, fragmentsAmount);
        }

        if (!IsServer)
            return;

        foreach (Player player in Players)
        {
            int amount = player.inventory.GetAmount(ItemType.PurificationFragment);

            if (amount <= 0)
                continue;

            if (player.inventory.Remove(ItemType.PurificationFragment, amount))
                player.SetInventory();
        }

        PlayerManager.Instance.GetPlayerById(NetworkManager.ServerClientId)
            .SendPurificationFragmentsToClients();
    }

    private bool DistributePurificationFragments(List<Vector2Int> generatedZones)
    {
        (int inside, int outside) = GetFragmentsDistribution(generatedZones);

        List<Vector2Int> normalZones = GetValidNormalZones(generatedZones);

        ShuffleZones(normalZones);
        ShuffleZones(generatedZones);

        List<Vector2Int> positions = new();
        List<ItemType> items = new();
        List<int> amounts = new();

        bool insideSuccess = AddPurificationFragmentsToChest(
            generatedZones, inside, positions, items, amounts);

        bool outsideSuccess = AddPurificationFragmentsToChest(
            normalZones, outside, positions, items, amounts);

        if (!insideSuccess || !outsideSuccess)
            return false;

        SyncPurificationFragments(positions, items, amounts);

        return true;
    }

    private void ShuffleZones(List<Vector2Int> zones)
    {
        for (int i = zones.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);

            (zones[i], zones[j]) = (zones[j], zones[i]);
        }
    }

    private (int inside, int outside) GetFragmentsDistribution(
        List<Vector2Int> generatedZones)
    {
        int playersInside = Players.Count(player =>
            generatedZones.Contains(player.NetworkMapPos.Value));

        int totalPlayers = Players.Count;

        int totalFragments =
            CraftingSystem.purificationFragmentsForPurificationAmulet;

        int inside = playersInside switch
        {
            0 => 0,
            var count when count == totalPlayers => totalFragments,
            _ => Random.Range(1, totalFragments)
        };

        return (inside, totalFragments - inside);
    }

    private List<Vector2Int> GetValidNormalZones(
        List<Vector2Int> generatedZones)
    {

        bool builderIsInside = Players.Any(player =>
            player.Role.Value == PlayerRole.Builder &&
            generatedZones.Contains(player.NetworkMapPos.Value));

        bool needsMomPartRestriction =
            builderIsInside &&
            !map.Cast<ZoneData>().Any(zone => zone.riverBridged);

        List<Vector2Int> normalZones = new();

        List<Vector2Int> momPart = needsMomPartRestriction
            ? GetTilesInMomPart(MapManager.Instance.startPos)
            : null;

        foreach (ZoneData zone in map)
        {
            Vector2Int pos = zone.position;

            if (generatedZones.Contains(pos))
                continue;

            if (needsMomPartRestriction && !momPart.Contains(pos))
                continue;

            normalZones.Add(pos);
        }

        return normalZones;
    }

    private void SyncPurificationFragments(
        List<Vector2Int> positions,
        List<ItemType> items,
        List<int> amounts)
    {
        PlayerManager.Instance.GetPlayerById(NetworkManager.ServerClientId).SyncChestItemsRpc(
            positions.ToArray(),
            items.ToArray(),
            amounts.ToArray()
        );
    }

    private List<Vector2Int> GetTilesInMomPart(Vector2Int position)
    {
        List<Vector2Int> tilesInZone = new();
        bool[,] visited = new bool[mapHeight, mapWidth];
        Queue<Vector2Int> queue = new();

        queue.Enqueue(position);
        visited[position.y, position.x] = true;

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

            tilesInZone.Add(current);

            foreach (Vector2Int direction in directions)
            {
                Vector2Int next = current + direction;

                if (next.x < 0 || next.x >= mapWidth ||
                    next.y < 0 || next.y >= mapHeight)
                    continue;

                if (visited[next.y, next.x])
                    continue;

                ZoneData nextZone = map[next.y, next.x];

                if (nextZone == null)
                    continue;

                visited[next.y, next.x] = true;

                bool isRiver = ZoneVault.GetZoneType(nextZone) == ZoneType.VerticalRiver ||
                               ZoneVault.GetZoneType(nextZone) == ZoneType.HorizontalRiver;

                if (isRiver)
                {
                    tilesInZone.Add(next);
                    continue;
                }

                queue.Enqueue(next);
            }
        }

        return tilesInZone;
    }

    private bool AddPurificationFragmentsToChest(List<Vector2Int> zones, int totalFragments, 
        List<Vector2Int> positions, List<ItemType> items, List<int> amounts)
    {
        int actualFragments = 0;
        int attemps = 0;
        const int maxAttemps = 100;

        while (attemps < maxAttemps && 
            actualFragments < totalFragments)
        {
            foreach (Vector2Int pos in zones)
            {
                if (actualFragments >= totalFragments)
                    break;

                ZoneData zone = map[pos.y, pos.x];

                if (ZoneVault.GetZoneType(zone) is ZoneType.Swamp
                    or ZoneType.Ruins
                    or ZoneType.WolfDen)
                    continue;

                if (!zone.chestInventory.HasSpaceFor(ItemType.PurificationFragment))
                    continue;

                int remaining = totalFragments - actualFragments;

                int amount = Random.Range(Mathf.Min(2, remaining), Mathf.Min(remaining, 2) + 1);

                if (!zone.chestInventory.Add(ItemType.PurificationFragment, amount))
                    continue;

                positions.Add(pos);
                items.Add(ItemType.PurificationFragment);
                amounts.Add(amount);

                actualFragments += amount;
            }

            attemps++;
        }

        return actualFragments == totalFragments;
    }

    private List<Vector2Int> GenerateCurseShape(Vector2Int start)
    {
        List<Vector2Int> zones = new() { start };

        Vector2Int[] directions =
        {
            Vector2Int.up,
            Vector2Int.down,
            Vector2Int.left,
            Vector2Int.right
        };

        while (zones.Count < zonesPerCurse)
        {
            List<Vector2Int> candidates = new();

            foreach (Vector2Int zone in zones)
            {
                foreach (Vector2Int dir in directions)
                {
                    Vector2Int next = zone + dir;

                    if (BoundsUtils.IsOutOfBounds(next, mapWidth, mapHeight) ||
                        zones.Contains(next) ||
                        candidates.Contains(next))
                        continue;

                    if (ZoneVault.GetZoneType(map[next.y, next.x]) is ZoneType.Camp)
                        continue;

                    candidates.Add(next);
                }
            }

            if (candidates.Count == 0)
                break;

            zones.Add(candidates[Random.Range(0, candidates.Count)]);
        }

        return zones;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void CraftPurificationAmuletRpc(RpcParams rpcParams = default)
    {
        if (!isCurseActive)
            return;

        ulong senderId = rpcParams.Receive.SenderClientId;

        Player senderPlayer = Players.FirstOrDefault(player =>
            player.OwnerClientId == senderId);

        if (senderPlayer == null ||
            senderPlayer.Role.Value != PlayerRole.Builder)
            return;

        int totalFragments = Players.Sum(player =>
            player.inventory.GetAmount(ItemType.PurificationFragment));

        if (totalFragments <
            CraftingSystem.purificationFragmentsForPurificationAmulet)
            return;

        PurifyCurse();
    }

    private void PurifyCurse(bool isTalisman = false)
    {
        if (!IsServer || !isCurseActive)
            return;

        cursedZonesCount.Value = 0;
        isCurseActive = false;
        State.Value = OwlState.Resting;
        ResetCurseTimer();

        ClearCursedZonesRpc(isTalisman);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    private void ClearCursedZonesRpc(bool isTalisman = false)
    {
        owlUI.PlayCurseEndAnimation(isTalisman);

        cursedZones.Clear();

        foreach (var zone in map)
            zone.blockedDirections.Clear();

        UpdatePlayerCurrentZone();
        RemoveFragments();

        OnCurseStateChanged?.Invoke();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    public void BreakCursedRocksRpc(Direction direction, RpcParams rpcParams = default)
    {
        ulong senderId = rpcParams.Receive.SenderClientId;

        Player player = MapManager.Instance.GetPlayerById(senderId);

        if (player == null || player.State.Value != PlayerState.Normal)
            return;

        if (direction == Direction.None)
            return;

        Vector2Int pos = player.NetworkMapPos.Value;

        if (BoundsUtils.IsOutOfBounds(pos, mapWidth, mapHeight))
            return;

        Vector2Int nextPos = pos + DirectionUtils.GetDirectionOffset(direction);

        if (BoundsUtils.IsOutOfBounds(nextPos, mapWidth, mapHeight))
            return;

        if (cursedZones.Contains(pos) == cursedZones.Contains(nextPos))
            return;

        if (!map[pos.y, pos.x].blockedDirections.Contains(direction))
            return;

        if (!player.inventory.Has(ItemType.RunicKey))
            return;

        if (!player.inventory.Remove(ItemType.RunicKey, 1))
        {
            Debug.LogError("Cannot remove runic key");
            return;
        }

        BreakCursedRocksClientRpc(pos, nextPos, direction);

        player.SetInventory();
    }

    [Rpc(SendTo.Everyone)]
    private void BreakCursedRocksClientRpc(
        Vector2Int pos, Vector2Int nextPos, Direction direction)
    {
        ZoneData zone = map[pos.y, pos.x];
        ZoneData nextZone = map[nextPos.y, nextPos.x];

        zone.blockedDirections.Remove(direction);
        nextZone.blockedDirections.Remove(DirectionUtils.GetOppositeDirection(direction));

        UpdatePlayerCurrentZone();

        Player localPlayer = MapManager.Instance.GetLocalPlayer();

        if (localPlayer == null)
            return;

        Vector2Int playerPos = localPlayer.NetworkMapPos.Value;

        if (playerPos == pos || playerPos == nextPos)
        {
            AudioManager.Instance.PlaySFXSound(
                GameSounds.GetSFXSound(SFXType.BreakingCursedRocks)
            );
        }
    }

    private void UpdatePlayerCurrentZone()
    {
        Player player = MapManager.Instance.GetLocalPlayer();

        if (player == null || player.currentZone == null)
            return;

        if (player.currentZone.TryGetComponent(out Zone zone))
            zone.Setup(player.NetworkMapPos.Value, map);
    }
}

public enum OwlState
{
    Resting,
    WaitingForPurification,
    Cursing
}
