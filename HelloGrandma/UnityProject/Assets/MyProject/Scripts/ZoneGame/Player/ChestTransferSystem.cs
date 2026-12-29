
using UnityEngine;

[RequireComponent(typeof(Player))]
public class ChestTransferSystem : MonoBehaviour
{
    private Player player;

    private void Awake()
    {
        player = GetComponent<Player>();
    }

    public bool TrySendItemsToChest(
        ItemType item,
        int amount,
        out Vector2Int position)
    {
        position = player.NetworkMapPos.Value;

        if (MapManager.Instance == null ||
            BoundsUtils.IsOutOfBounds(position, MapManager.mapWidth, MapManager.mapHeight))
            return false;

        ZoneData zone = MapManager.Instance.map[position.y, position.x];

        if (zone == null || player.State.Value != PlayerState.ChestInventory)
            return false;

        if (!ItemVault.IsTransferable(item))
            return false;

        if (amount <= 0 ||
            player.inventory.GetAmount(item) < amount)
            return false;

        if (!zone.chestInventory.HasSpaceFor(item))
            return false;

        if (!zone.chestInventory.Add(item, amount))
            return false;

        if (!player.inventory.Remove(item, amount))
        {
            zone.chestInventory.Remove(item, amount);
            return false;
        }

        return true;
    }

    public bool TrySendItemsToPlayer(
        ItemType item,
        int amount,
        out Vector2Int position,
        out int finalAmount)
    {
        finalAmount = 0;

        position = player.NetworkMapPos.Value;

        if (MapManager.Instance == null ||
            BoundsUtils.IsOutOfBounds(position, MapManager.mapWidth, MapManager.mapHeight))
            return false;

        ZoneData zone = MapManager.Instance.map[position.y, position.x];

        if (zone == null || player.State.Value != PlayerState.ChestInventory)
            return false;

        if (!ItemVault.IsTransferable(item) || amount <= 0)
            return false;

        bool isBuff = ItemVault.IsBuff(item);

        if (isBuff)
        {
            amount = 1;

            if (player.inventory.TryToGet(item) != ItemType.None ||
                player.inventory.ActiveBuffs.Count >= Inventory.maxBuffs)
                return false;
        }
        else if (!player.inventory.HasSpaceFor(item))
        {
            return false;
        }

        if (ZoneChestAmount(position, item) < amount)
            return false;

        bool hasLuckPotion = player.inventory.TryToGet(
            ItemType.LuckPotion
        ) != ItemType.None;

        int originalLuckyAmount = zone.chestInventory.GetLuckyAmount(item, amount);

        int luckyAmount = hasLuckPotion ? originalLuckyAmount : 0;

        if (!zone.chestInventory.Remove(item, amount))
            return false;

        finalAmount = isBuff
            ? amount
            : ApplyLuckBonus(item, amount, luckyAmount);

        if (isBuff)
        {
            if (!player.AddBuff(item))
            {
                RestoreChestItems(zone, item, amount, originalLuckyAmount);
                return false;
            }
        }
        else if (!player.inventory.Add(item, finalAmount))
        {
            RestoreChestItems(zone, item, amount, originalLuckyAmount);
            return false;
        }

        return true;
    }

    private void RestoreChestItems(
        ZoneData zone,
        ItemType item,
        int amount,
        int originalLuckyAmount)
    {
        zone.chestInventory.Add(item, amount - originalLuckyAmount);

        if (originalLuckyAmount > 0)
            zone.chestInventory.Add(item, originalLuckyAmount, true);
    }

    private int ApplyLuckBonus(ItemType item, int amount, int luckyAmount)
    {
        if (item != ItemType.Flower &&
            item != ItemType.Branch &&
            item != ItemType.Coin)
            return amount;

        int probToExtraItem = ItemVault.GetBuffValue(
            ItemType.LuckPotion,
            BuffApplierType.Items
        );

        for (int i = 0; i < luckyAmount; i++)
        {
            if (Random.Range(0, 100) < probToExtraItem)
                amount++;
        }

        return amount;
    }


    public AncientRelicsResult TryToRemoveAncientRelics(
        ChestType chestType,
        Vector2Int position,
        out int amountOfAncientRelics)
    {
        amountOfAncientRelics = 0;

        if (position != player.NetworkMapPos.Value ||
            MapManager.Instance == null ||
            BoundsUtils.IsOutOfBounds(position, MapManager.mapWidth, MapManager.mapHeight))
            return AncientRelicsResult.InvalidInteraction;

        ZoneData zone = MapManager.Instance.map[position.y, position.x];

        if (zone == null || ZoneVault.GetZoneType(zone) != ZoneType.Ruins)
            return AncientRelicsResult.InvalidInteraction;

        if (chestType != ChestType.Ancient)
            return AncientRelicsResult.InvalidInteraction;

        Ruins ruinsZone = (Ruins)zone;

        if (ruinsZone.ancientRelicsRemoved)
            return AncientRelicsResult.Success;

        Player otherPlayer = PlayerManager.Instance.GetOtherPlayer(player);

        if (otherPlayer == null)
            return AncientRelicsResult.InvalidInteraction;

        amountOfAncientRelics = player.inventory.GetCombinedAmount(
            otherPlayer.inventory,
            ItemType.AncientRelic
        );

        if (amountOfAncientRelics < CraftingSystem.ancientRelicsToOpenAncientChest)
            return AncientRelicsResult.NotEnoughRelics;

        RemoveAncientRelicsFromPlayers(otherPlayer);
        ruinsZone.ancientRelicsRemoved = true;

        return AncientRelicsResult.Success;
    }

    private void RemoveAncientRelicsFromPlayers(Player otherPlayer)
    {
        int amountToRemove = CraftingSystem.ancientRelicsToOpenAncientChest;
        
        int player1Relics = player.inventory.GetAmount(ItemType.AncientRelic);

        int relicsToRemoveFromPlayer1 = Mathf.Min(player1Relics, amountToRemove);
        int relicsToRemoveFromPlayer2 = amountToRemove - relicsToRemoveFromPlayer1;

        if (relicsToRemoveFromPlayer1 > 0)
            player.inventory.Remove(ItemType.AncientRelic, relicsToRemoveFromPlayer1);

        if (relicsToRemoveFromPlayer2 > 0)
            otherPlayer.inventory.Remove(ItemType.AncientRelic, relicsToRemoveFromPlayer2);
    }

    private int ZoneChestAmount(Vector2Int position, ItemType item)
    {
        ZoneData zone = MapManager.Instance.map[
            position.y,
            position.x
        ];

        return zone.chestInventory.GetAmount(item);
    }
}

public enum AncientRelicsResult
{
    Success,
    NotEnoughRelics,
    InvalidInteraction
}
