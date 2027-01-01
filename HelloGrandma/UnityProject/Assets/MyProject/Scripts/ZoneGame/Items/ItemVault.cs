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
        return itemType switch
        {
            ItemType.Flower => "Se utiliza para fabricar Ramos de Flores.",
            ItemType.Branch => "Se utiliza para fabricar Troncos.",
            ItemType.Coin => "Se utiliza para comprar objetos.",
            ItemType.Meat => "Sirve para distraer al lobo y evitar que te robe otros objetos",
            ItemType.Bouquet => "Un ramo de flores para entregárselo a la abuela.",
            ItemType.PurificationFragment => "Un fragmento extraño para poder fabricar el Amuleto de Purificación",
            ItemType.RunicKey => "Una antigua llave mágica capaz de romper una barrera de rocas malditas.",
            ItemType.AncestralTalisman => $"{GetBuffValue(itemType, BuffApplierType.Owl)}% de probabilidad de purificar la maldición del búho automáticamente.",
            ItemType.Log => "Permite cruzar los ríos.",
            ItemType.Bestiary => "Un libro mágico que muestra información sobre el estado y la actividad de los enemigos.",
            ItemType.Map => "Muestra las zonas adyacentes a tu posición.",
            ItemType.AncientRelic => "Una reliquia necesaria para abrir el cofre ancestral.",
            ItemType.AncestralNecklace => $"Protege contra el lobo y el pantano: " +
                $"{GetBuffValue(itemType, BuffApplierType.Wolf)} y {GetBuffValue(itemType, BuffApplierType.Swamp)}%, respectivamente.",
            ItemType.AgilityPotion => $"Aumenta tu velocidad de movimiento un {GetBuffValue(itemType, BuffApplierType.Movement)}%.",
            ItemType.LuckPotion => $"Otorga un {GetBuffValue(itemType, BuffApplierType.Items)}% de probabilidad de duplicar cada flor, rama o moneda que todavía no haya sido recogida.",
            _ => ""
        };
    }

    public static string GetItemType(ItemType itemType)
    {
        return itemType switch
        {
            ItemType.Flower => "Recurso de fabricación",
            ItemType.Branch => "Recurso de fabricación",
            ItemType.Coin => "Objeto para venta",
            ItemType.Meat => "Consumible",
            ItemType.Bouquet => "Objeto de misión",
            ItemType.Log => "Recurso de fabricación",
            ItemType.PurificationFragment => "Recurso de fabricación",
            ItemType.RunicKey => "Objeto de purificación",
            ItemType.Bestiary => "Objeto de ayuda",
            ItemType.Map => "Objeto de ayuda",
            ItemType.AncientRelic => "Objeto de misión",
            ItemType.AncestralNecklace => "Objeto de protección",
            ItemType.AncestralTalisman => "Objeto de protección",
            ItemType.AgilityPotion => "Mejora permanente",
            ItemType.LuckPotion => "Mejora permanente",
            _ => ""
        };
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
