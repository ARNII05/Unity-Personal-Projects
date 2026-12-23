using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;
using Random = UnityEngine.Random;

[RequireComponent(typeof(WolfUI))]
public class Wolf : NetworkBehaviour
{
    private const int moveInterval = 12;
    private const int distanceToChasePlayer = 2;
    private const int maxCountToSteal = 4;
    private const int maxItemsToSteal = 2;

    private int mapWidth;
    private int mapHeight;

    private float time = moveInterval;

    private Player player1, player2;

    private ZoneData[,] map;

    private WolfUI wolfUI;

    private readonly HashSet<ulong> pendingSteals = new();

    public NetworkVariable<Vector2Int> NetworkPosition = new(
        Vector2Int.zero,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    public NetworkVariable<WolfState> wolfState = new(
        WolfState.MovingRandom,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Server
    );

    private bool readyToMove = false;

    public void Init()
    {
        wolfUI = GetComponent<WolfUI>();
        map = MapManager.Instance.map;
        mapHeight = MapManager.mapHeight;
        mapWidth = MapManager.mapWidth;

        if (IsServer)
        {
            UnsubscribeFromPlayers();

            player1 = MapManager.Instance.Player1;
            player2 = MapManager.Instance.Player2;

            player1.NetworkMapPos.OnValueChanged += UpdateWolfState;
            player2.NetworkMapPos.OnValueChanged += UpdateWolfState;

            NetworkPosition.Value = MapManager.Instance.wolfDenPos;
            readyToMove = true;
        }
    }

    public override void OnNetworkDespawn()
    {
        UnsubscribeFromPlayers();
        base.OnNetworkDespawn();
    }

    private void UnsubscribeFromPlayers()
    {
        if (player1 != null)
            player1.NetworkMapPos.OnValueChanged -= UpdateWolfState;

        if (player2 != null)
            player2.NetworkMapPos.OnValueChanged -= UpdateWolfState;
    }

    public void UpdateWolfState(Vector2Int oldPos, Vector2Int newPos)
    {
        if (wolfState.Value == WolfState.MovingToDen)
            return;

        Player target = CanMoveToPlayer();

        wolfState.Value = target == null 
            ? WolfState.MovingRandom
            : WolfState.MovingToPlayer;
    }

    private void Update()
    {
        if (!IsServer || !readyToMove)
            return;

        time -= Time.deltaTime;

        if (time <= 0)
        {
            MoveWolf();
            time += moveInterval;
        }
    }

    public void SetReadyToMove(bool status)
    {
        readyToMove = status;
    }

    private void MoveWolf()
    {
        if (wolfState.Value == WolfState.MovingToDen)
        {
            MoveToDen();
            return;
        }

        Player playerToChase = CanMoveToPlayer();

        int option = (playerToChase != null) switch
        {
            (true) => 1,
            _ => 2
        };

        switch (option)
        {
            case 1:
                MoveToPlayer(playerToChase);
                break;
            default:
                NetworkPosition.Value = MoveRandomly();
                break;
        }

        Player[] playersCaught = CheckPlayerCollision();

        if (playersCaught.Length == 0)
            return;

        foreach (var player in playersCaught)
        {
            StealFromPlayer(player);
        }

        wolfState.Value = WolfState.MovingToDen;
    }

    private void StealFromPlayer(Player player)
    {
        if (player.State.Value == PlayerState.Endgame)
            return;

        ulong clientId = player.OwnerClientId;

        if (!pendingSteals.Add(clientId))
            return;

        StartCoroutine(StealFromPlayerCoroutine(player, clientId));
    }

    private IEnumerator StealFromPlayerCoroutine(Player player, ulong clientId)
    {
        yield return new WaitUntil(() =>
           player.State.Value != PlayerState.Transitioning
        );

        if (!IsServer ||
            player.State.Value == PlayerState.Endgame)
        {
            pendingSteals.Remove(clientId);
            yield break;
        }

        ItemsStolenResult itemsStolen = StealingItems(
            Random.Range(1, maxItemsToSteal + 1),
            player
        );

        player.SetInventory();

        StealFromPlayerRpc(
            itemsStolen.items.ToArray(),
            itemsStolen.amount.ToArray(),
            itemsStolen.stealResult,
            RpcTarget.Single(player.OwnerClientId, RpcTargetUse.Temp)
        );

        pendingSteals.Remove(clientId);
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void StealFromPlayerRpc(
        ItemType[] items,
        int[] amounts,
        StealResult stealResult,
        RpcParams rpcParams = default)
    {
        Player localPlayer = MapManager.Instance.GetLocalPlayer();

        if (localPlayer == null)
            return;

        AudioManager.Instance.PlaySFXSound(GameSounds.GetSFXSound(SFXType.WolfSteal), volume: 0.4f);

        wolfUI.ShowItemsStolen(items, amounts, localPlayer, stealResult);
    }

    private ItemsStolenResult StealingItems(
        int itemsToSteal,
        Player player)
    {
        List<ItemType> stolenItems = new();
        List<int> amount = new();
        HashSet<ItemType> stolenItemTypes = new();
        StealResult stealResult = StealResult.Success;

        if (player.inventory.Has(ItemType.Meat))
        {
            player.inventory.Remove(ItemType.Meat, 1);

            return new ItemsStolenResult(
                new List<ItemType> { ItemType.Meat },
                new List<int> { 1 },
                StealResult.Success
            );
        }

        for (int i = 0; i < itemsToSteal; i++)
        {
            ItemType[] validItems = player.inventory.Items
                .Where(item => ItemVault.IsStealable(item.Item) && !stolenItemTypes.Contains(item.Item))
                .Select(item => item.Item)
                .ToArray();

            if (validItems.Length == 0)
            {
                stealResult = StealResult.NoItemsToSteal;
                break;
            }

            ItemType[] validItemsInWolfDen = validItems
                .Where(item => SpaceInWolfDenChest(item))
                .ToArray();

            if (validItemsInWolfDen.Length == 0)
            {
                stealResult = StealResult.ChestFull;
                break;
            }

            ItemType item = ItemVault.GetRandomWeightedItem(validItemsInWolfDen);

            if (item == ItemType.None)
                continue;

            int availableAmount = player.inventory.GetAmount(item);

            int amountToSteal = Random.Range(
                1,
                ItemVault.MaxStealableAmount(item, maxCountToSteal, availableAmount) + 1
            );

            if (!player.inventory.Remove(item, amountToSteal))
                continue;

            if (!AddItemsToWolfDenChest(item, amountToSteal, player))
                continue;

            player.Stats.SaveStats(StatsType.LostObjectsCount, amountToSteal);
            stolenItemTypes.Add(item);
            stolenItems.Add(item);
            amount.Add(amountToSteal);
        }

        return new ItemsStolenResult(stolenItems, amount, stealResult);
    }

    private bool SpaceInWolfDenChest(ItemType item)
    {
        Vector2Int pos = MapManager.Instance.wolfDenPos;
        ZoneData wolfDen = map[pos.y, pos.x];

        return wolfDen.chestInventory.HasSpaceFor(item);
    }

    private bool AddItemsToWolfDenChest(ItemType item, int amount, Player player)
    {
        Vector2Int pos = MapManager.Instance.wolfDenPos;
        ZoneData wolfDen = map[pos.y, pos.x];

        if (!wolfDen.chestInventory.Add(item, amount))
        {
            player.inventory.Add(item, amount);
            return false;
        }

        player.SyncChestItemsRpc(
           new[] { pos },
           new[] { item },
           new[] { amount }
        );

        return true;
    }

    private void MoveToDen()
    {
        Vector2Int wolfDenPos = MapManager.Instance.wolfDenPos;
       
        Direction direction = MoveTowards(wolfDenPos);

        NetworkPosition.Value = MoveWolfTo(direction, wolfDenPos);

        if (NetworkPosition.Value == wolfDenPos)
            wolfState.Value = WolfState.MovingRandom;
    }

    private void MoveToPlayer(Player player)
    {
        wolfState.Value = WolfState.MovingToPlayer;

        Direction direction = MoveTowards(player.NetworkMapPos.Value);

        NetworkPosition.Value = MoveWolfTo(direction, player.NetworkMapPos.Value);
    }

    private Vector2Int MoveRandomly()
    {
        wolfState.Value = WolfState.MovingRandom;

        Direction[] directions = DirectionUtils.CardinalDirections.ToArray();

        for (int i = directions.Length - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (directions[i], directions[j]) = (directions[j], directions[i]);
        }

        foreach (Direction direction in directions)
        {
            Vector2Int? newPos = CanSwapZone(NetworkPosition.Value, direction);

            if (newPos == null)
                continue;

            return newPos.Value;
        }

        Debug.LogError("Wolf has no valid movements");

        return NetworkPosition.Value;
    }
    
    private Vector2Int MoveWolfTo(Direction direction, Vector2Int targetPos)
    {
        return direction switch
        {
            Direction.North => NetworkPosition.Value + Vector2Int.up,
            Direction.South => NetworkPosition.Value + Vector2Int.down,
            Direction.East => NetworkPosition.Value + Vector2Int.right,
            Direction.West => NetworkPosition.Value + Vector2Int.left,
            _ => NetworkPosition.Value == targetPos ? NetworkPosition.Value : MoveRandomly()
        };
    }

    private Direction MoveTowards(Vector2Int targetPos)
    {
        Vector2Int startPos = NetworkPosition.Value;

        if (startPos == targetPos)
            return Direction.None;

        Queue<(Vector2Int position, Direction firstDirection)> positionsToVisit = new();

        HashSet<Vector2Int> visitedPositions = new();

        positionsToVisit.Enqueue((startPos, Direction.None));

        visitedPositions.Add(startPos);

        while (positionsToVisit.Count > 0)
        {
            var (position, firstDirection) = positionsToVisit.Dequeue();

            foreach (Direction direction in DirectionUtils.CardinalDirections)
            {
                Vector2Int? nextPos = CanSwapZone(position, direction);

                if (nextPos == null)
                    continue;

                Vector2Int nextValidPos = nextPos.Value;

                if (!visitedPositions.Add(nextValidPos))
                    continue;

                if (nextPos == targetPos)
                    return position == startPos
                    ? direction
                    : firstDirection;

                positionsToVisit.Enqueue((nextValidPos, firstDirection));
            }
        }

        Debug.LogError($"Wolf cannot find a valid path to {targetPos}.");

        return Direction.None;
    }

    private Vector2Int? CanSwapZone(
        Vector2Int position,
        Direction direction)
    {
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

        bool canMove = newPos.x >= 0 &&
            newPos.x < mapWidth &&
            newPos.y >= 0 &&
            newPos.y < mapHeight &&
            ZoneVault.GetZoneType(map[newPos.y, newPos.x]) != ZoneType.Camp;

        return canMove ? newPos : null;
    }
   
    private Player CanMoveToPlayer()
    {
        Vector2Int player1Pos = player1.NetworkMapPos.Value;
        Vector2Int player2Pos = player2.NetworkMapPos.Value;

        bool player1Safe =
            ZoneVault.GetZoneType(map[player1Pos.y, player1Pos.x]) == ZoneType.Camp;

        bool player2Safe =
            ZoneVault.GetZoneType(map[player2Pos.y, player2Pos.x]) == ZoneType.Camp;

        int distanceToPlayer1 = GridUtils.ManhattanDistance(
            player1Pos,
            NetworkPosition.Value
        );

        int distanceToPlayer2 = GridUtils.ManhattanDistance(
            player2Pos,
            NetworkPosition.Value
        );

        bool player1InRange =
            !player1Safe && distanceToPlayer1 <= distanceToChasePlayer;

        bool player2InRange =
            !player2Safe && distanceToPlayer2 <= distanceToChasePlayer;

        return (player1InRange, player2InRange, distanceToPlayer1 == distanceToPlayer2) switch
        {
            (false, false, _) => null,
            (false, _, _) => player2,
            (_, false, _) => player1,
            (_, _, true) => Random.Range(0, 2) == 0 ? player1 : player2,
            _ => distanceToPlayer1 < distanceToPlayer2 ? player1 : player2
        };
    }

    private Player[] CheckPlayerCollision()
    {
        bool player1CanBeCaught =
            player1.NetworkMapPos.Value == NetworkPosition.Value &&
            CanPlayerBeCaught(player1);

        bool player2CanBeCaught =
            player2.NetworkMapPos.Value == NetworkPosition.Value &&
            CanPlayerBeCaught(player2);

        if (player1CanBeCaught && player2CanBeCaught)
            return new[] { player1, player2 };

        if (player1CanBeCaught)
            return new[] { player1 };

        if (player2CanBeCaught)
            return new[] { player2 };

        return Array.Empty<Player>();
    }

    private bool CanPlayerBeCaught(Player player)
    {
        if (player.State.Value == PlayerState.Transitioning ||
            player.State.Value == PlayerState.Endgame)
            return false;

        int protection = ItemVault.GetBuffValue(
            player.inventory.TryToGet(ItemType.AncestralNecklace),
            BuffApplierType.Wolf
        );

        if (Random.Range(0, 100) < protection)
        {
            ShowNecklaceProtectionRpc(
                RpcTarget.Single(player.OwnerClientId, RpcTargetUse.Temp)
            );

            wolfState.Value = WolfState.MovingToDen;

            return false;
        }

        return true;
    }

    [Rpc(SendTo.SpecifiedInParams)]
    private void ShowNecklaceProtectionRpc(RpcParams rpcParams = default)
    {
        AncestralNecklaceUI.Instance.PlayAnimation(true);
    }

    private struct ItemsStolenResult
    {
        public List<ItemType> items;
        public List<int> amount;

        public StealResult stealResult;

        public ItemsStolenResult(List<ItemType> items, List<int> amount, StealResult stealResult = StealResult.Success)
        {
            this.items = items;
            this.amount = amount;
            this.stealResult = stealResult;
        }
    }
}

public enum WolfState
{
    MovingRandom,
    MovingToPlayer,
    MovingToDen
}

public enum StealResult
{
    Success,
    NoItemsToSteal,
    ChestFull,
}
