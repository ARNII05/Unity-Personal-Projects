using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Unity.Netcode;
using UnityEngine;

public class SwampZone : MonoBehaviour
{
    private const int maxCountToSteal = 3;

    private const int maxItemsToSteal = 1;

    private const int probToRecoverItem = 50;

    private ZoneData[,] map;

    bool hasEnteredOnSwamp = false;

    public void Init(Vector2Int position, Player player)
    {
        map = MapManager.Instance.map;

        if (!CanStealItems(player))
            return;

        ChooseItemToSteal(player, position);
    }

    private bool CanStealItems(Player player)
    {
        if (!player.IsServer || hasEnteredOnSwamp)
            return false;

        hasEnteredOnSwamp = true;

        int protection = ItemVault.GetBuffValue(
            player.inventory.TryToGet(ItemType.AncestralNecklace, ItemVault.IsBuff(ItemType.AncestralNecklace)),
            BuffApplierType.Swamp
        );

        if (Random.Range(0, 100) < protection)
        {
            StartCoroutine(SwampNetwork.Instance.ShowNecklaceProtection(player));

            return false;
        }

        return true;
    }

    private void ChooseItemToSteal(Player player, Vector2Int swampPos)
    {
        ItemsStolenResult itemsStolen = StealingItems(maxItemsToSteal, swampPos, player);

        if (itemsStolen.items.Count == 0)
            return;

        player.SetInventory();

        StartCoroutine(SwampNetwork.Instance.ShowUIToUserCoroutine(itemsStolen.items.ToArray(), 
            itemsStolen.amount.ToArray(), player));

        SwampNetwork.Instance.TryToGetStolenItems(probToRecoverItem, swampPos, player.OwnerClientId);
    }

    private ItemsStolenResult StealingItems(
        int itemsToSteal,
        Vector2Int swampPos,
        Player player)
    {
        List<ItemType> stolenItems = new();
        List<int> amount = new();
        HashSet<ItemType> stolenItemTypes = new();
        Swamp swamp = (Swamp)map[swampPos.y, swampPos.x];

        for (int i = 0; i < itemsToSteal; i++)
        {
            ItemType[] validItems = player.inventory.items
                .Where(item => ItemVault.IsStealable(item.Item) && !stolenItemTypes.Contains(item.Item))
                .Select(item => item.Item)
                .ToArray();

            if (validItems.Length == 0)
                break;

            ItemType item = ItemVault.GetRandomWeightedItem(validItems);

            if (item == ItemType.None)
                continue;

            int availableAmount = player.inventory.GetAmount(item);

            int amountToSteal = Random.Range(
                1,
                Mathf.Min(ItemVault.MaxAmountOf(item, maxCountToSteal), availableAmount) + 1
            );

            if (!player.inventory.Remove(item, amountToSteal))
                continue;

            player.Stats.SaveStats(StatsType.LostObjectsCount, amountToSteal);
            swamp.internalInventory[item] = swamp.internalInventory.GetValueOrDefault(item) + amountToSteal;
            stolenItemTypes.Add(item);
            stolenItems.Add(item);
            amount.Add(amountToSteal);
        }

        return new ItemsStolenResult(stolenItems, amount);
    }

    private struct ItemsStolenResult
    {
        public List<ItemType> items;
        public List<int> amount;

        public ItemsStolenResult(List<ItemType> items, List<int> amount)
        {
            this.items = items;
            this.amount = amount;
        }
    }
}