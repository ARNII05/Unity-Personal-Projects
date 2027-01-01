using System.Collections.Generic;
using UnityEngine;

public static class ItemVault
{
    private const string baseSpritePath = "Prefabs/ItemsImg/";

    private static readonly Dictionary<ItemType, Sprite> sprites = new();

    public static Sprite GetItemSprite(ItemType itemType)
    {
        if (sprites.TryGetValue(itemType, out Sprite sprite))
            return sprite;

        sprite = Resources.Load<Sprite>($"{baseSpritePath}{itemType}");

        if (sprite == null)
        {
            Debug.LogWarning($"No se ha encontrado el sprite: {itemType}");
            return null;
        }

        sprites.Add(itemType, sprite);

        return sprite;
    }

    public static string GetItemName(ItemType itemType)
    {
        string key = itemType switch
        {
            ItemType.Flower => LocalizationKeys.Items.Flower,
            ItemType.Branch => LocalizationKeys.Items.Branch,
            ItemType.Coin => LocalizationKeys.Items.Coin,
            ItemType.Meat => LocalizationKeys.Items.Meat,
            ItemType.Bouquet => LocalizationKeys.Items.Bouquet,
            ItemType.Log => LocalizationKeys.Items.Log,
            ItemType.PurificationFragment => LocalizationKeys.Items.PurificationFragment,
            ItemType.RunicKey => LocalizationKeys.Items.RunicKey,
            ItemType.AncestralTalisman => LocalizationKeys.Items.AncestralTalisman,
            ItemType.Bestiary => LocalizationKeys.Items.Bestiary,
            ItemType.Map => LocalizationKeys.Items.Map,
            ItemType.AncientRelic => LocalizationKeys.Items.AncientRelic,
            ItemType.AncestralNecklace => LocalizationKeys.Items.AncestralNecklace,
            ItemType.AgilityPotion => LocalizationKeys.Items.AgilityPotion,
            ItemType.LuckPotion => LocalizationKeys.Items.LuckPotion,
            _ => null
        };

        return key == null ? string.Empty : GameLocalization.Get(LocalizationKeys.ItemsTable, key);
    }

    public static string GetItemDescription(ItemType itemType)
    {
        string key = itemType switch
        {
            ItemType.Flower => LocalizationKeys.Items.Descriptions.Flower,
            ItemType.Branch => LocalizationKeys.Items.Descriptions.Branch,
            ItemType.Coin => LocalizationKeys.Items.Descriptions.Coin,
            ItemType.Meat => LocalizationKeys.Items.Descriptions.Meat,
            ItemType.Bouquet => LocalizationKeys.Items.Descriptions.Bouquet,
            ItemType.Log => LocalizationKeys.Items.Descriptions.Log,
            ItemType.PurificationFragment => LocalizationKeys.Items.Descriptions.PurificationFragment,
            ItemType.RunicKey => LocalizationKeys.Items.Descriptions.RunicKey,
            ItemType.AncestralTalisman => LocalizationKeys.Items.Descriptions.AncestralTalisman,
            ItemType.Bestiary => LocalizationKeys.Items.Descriptions.Bestiary,
            ItemType.Map => LocalizationKeys.Items.Descriptions.Map,
            ItemType.AncientRelic => LocalizationKeys.Items.Descriptions.AncientRelic,
            ItemType.AncestralNecklace => LocalizationKeys.Items.Descriptions.AncestralNecklace,
            ItemType.AgilityPotion => LocalizationKeys.Items.Descriptions.AgilityPotion,
            ItemType.LuckPotion => LocalizationKeys.Items.Descriptions.LuckPotion,
            _ => null
        };

        if (key == null)
            return string.Empty;

        return itemType switch
        {
            ItemType.AncestralTalisman => GameLocalization.Get(
                LocalizationKeys.ItemsTable, key, GetBuffValue(itemType, BuffApplierType.Owl)),
            ItemType.AncestralNecklace => GameLocalization.Get(
                LocalizationKeys.ItemsTable, key,
                GetBuffValue(itemType, BuffApplierType.Wolf),
                GetBuffValue(itemType, BuffApplierType.Swamp)),
            ItemType.AgilityPotion => GameLocalization.Get(
                LocalizationKeys.ItemsTable, key, GetBuffValue(itemType, BuffApplierType.Movement)),
            ItemType.LuckPotion => GameLocalization.Get(
                LocalizationKeys.ItemsTable, key, GetBuffValue(itemType, BuffApplierType.Items)),
            _ => GameLocalization.Get(LocalizationKeys.ItemsTable, key)
        };
    }

    public static string GetItemType(ItemType itemType)
    {
        string key = itemType switch
        {
            ItemType.Flower or ItemType.Branch or ItemType.Log or ItemType.PurificationFragment => LocalizationKeys.Items.Categories.CraftingResource,
            ItemType.Coin => LocalizationKeys.Items.Categories.SaleItem,
            ItemType.Meat => LocalizationKeys.Items.Categories.Consumable,
            ItemType.Bouquet or ItemType.AncientRelic => LocalizationKeys.Items.Categories.QuestItem,
            ItemType.RunicKey => LocalizationKeys.Items.Categories.PurificationItem,
            ItemType.Bestiary or ItemType.Map => LocalizationKeys.Items.Categories.HelpItem,
            ItemType.AncestralNecklace or ItemType.AncestralTalisman => LocalizationKeys.Items.Categories.ProtectionItem,
            ItemType.AgilityPotion or ItemType.LuckPotion => LocalizationKeys.Items.Categories.PermanentUpgrade,
            _ => null
        };

        return key == null ? string.Empty : GameLocalization.Get(LocalizationKeys.ItemsTable, key);
    }

    public static int MaxAmountOf(ItemType itemType, int maxCountToSteal)
    {
        return itemType switch
        {
            ItemType.Bouquet or ItemType.Log => 1,
            _ => maxCountToSteal
        };
    }

    public static int MaxStealableAmount(
        ItemType itemType,
        int maxCountToSteal,
        int availableAmount)
    {
        return Mathf.Min(MaxAmountOf(itemType, maxCountToSteal), availableAmount);
    }

    public static ItemType GetRandomWeightedItem(ItemType[] validItems)
    {
        int totalWeight = 0;

        foreach (ItemType item in validItems)
            totalWeight += GetStealWeight(item);

        if (totalWeight <= 0)
            return ItemType.None;

        int randomValue = Random.Range(0, totalWeight);

        foreach (ItemType item in validItems)
        {
            randomValue -= GetStealWeight(item);

            if (randomValue < 0)
                return item;
        }

        return ItemType.None;
    }

    private static int GetStealWeight(ItemType item)
    {
        return item switch
        {
            ItemType.Coin => 30,
            ItemType.Flower => 25,
            ItemType.Branch => 25,
            ItemType.Log => 12,
            ItemType.Bouquet => 8,
            ItemType.Meat => 30,
            ItemType.RunicKey => 30,
            _ => 0
        };
    }


    public static bool IsTransferable(ItemType itemType)
    {
        return itemType != ItemType.Map && itemType != ItemType.Bestiary
            && itemType != ItemType.None;
    }

    public static bool IsStealable(ItemType itemType)
    {
        return itemType != ItemType.Map && itemType != ItemType.Bestiary
            && itemType != ItemType.None && itemType != ItemType.AncientRelic 
            && itemType != ItemType.PurificationFragment;
    }

    public static bool IsBuff(ItemType itemType)
    {
        return itemType switch
        {
            ItemType.AgilityPotion => true,
            ItemType.LuckPotion => true,
            ItemType.AncestralNecklace => true,
            ItemType.AncestralTalisman => true,
            _ => false
        };
    }

    public static int GetBuffValue(ItemType itemType, BuffApplierType applierType)
    {
        return (itemType, applierType) switch
        {
            (ItemType.AncestralNecklace, BuffApplierType.Wolf) => 15,
            (ItemType.AncestralNecklace, BuffApplierType.Swamp) => 25,
            (ItemType.AgilityPotion, BuffApplierType.Movement) => 10,
            (ItemType.LuckPotion, BuffApplierType.Items) => 35,
            (ItemType.AncestralTalisman, BuffApplierType.Owl) => 30,
            _ => 0
        };
    }
}

public enum ItemType
{
    None,
    Flower,
    Branch,
    Coin,
    Meat,
    Bouquet,
    Log,
    Bestiary,
    Map,
    AncientRelic,
    AncestralNecklace,
    AgilityPotion,
    LuckPotion,
    PurificationFragment,
    RunicKey,
    AncestralTalisman
}

public enum BuffApplierType
{
    None,
    Wolf,
    Swamp,
    Movement,
    Owl,
    Items
}
