using System;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

public class Inventory
{
    private readonly List<InventorySlot> items = new();

    public IReadOnlyList<InventorySlot> Items => items;
    
    private readonly HashSet<ItemType> activeBuffs = new();

    public IReadOnlyCollection<ItemType> ActiveBuffs => activeBuffs;

    public event Action OnInventoryChanged;
    
    public const int maxCapacity = 6;

    public const int maxBuffs = 6;


    public void SetContents(ItemType[] itemTypes, int[] amounts)
    {
        if (itemTypes == null || amounts == null ||
            itemTypes.Length != amounts.Length)
        {
            Debug.LogError("Wrong inventory data in Inventory.SetContents");
            return;
        }

        items.Clear();

        for (int i = 0; i < itemTypes.Length; i++)
            items.Add(new InventorySlot(itemTypes[i], amounts[i]));

        OnInventoryChanged?.Invoke();
    }

    public bool Add(ItemType itemType, int amount, bool canBeLucky = false)
    {
        if (amount <= 0 || itemType == ItemType.None)
            return false;

        InventorySlot slot = items.Find(x => x.Item == itemType);

        if (slot != null)
        {
            slot.Amount += amount;

            if (canBeLucky)
                slot.LuckyAmount += amount;
        }
        else
        {
            if (items.Count >= maxCapacity)
                return false;

            items.Add(new InventorySlot(
                itemType,
                amount,
                canBeLucky ? amount : 0
            ));
        }

        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool Add(ItemType buffType)
    {
        if (buffType == ItemType.None || !ItemVault.IsBuff(buffType))
            return false;

        if (activeBuffs.Count >= maxBuffs)
            return false;

        if (!activeBuffs.Add(buffType))
            return false;

        OnInventoryChanged?.Invoke();

        return true;
    }

    public bool HasSpaceFor(ItemType itemType)
    {
        return items.Exists(x => x.Item == itemType) || items.Count < maxCapacity || ItemVault.IsBuff(itemType);
    }

    public ItemType TryToGet(ItemType itemType)
    {
        bool exists = ItemVault.IsBuff(itemType)
            ? activeBuffs.Contains(itemType)
            : items.Exists(x => x.Item == itemType);

        return exists ? itemType : ItemType.None;
    }

    public bool HasSpaceAfterRemoving(
        ItemType itemToRemove,
        int amountToRemove,
        ItemType itemToAdd)
    {
        bool alreadyHasItem = items.Exists(x => x.Item == itemToAdd);

        if (alreadyHasItem)
            return true;

        int remainingAmount = GetAmount(itemToRemove) - amountToRemove;

        bool freesSlot = remainingAmount <= 0;

        return items.Count - (freesSlot ? 1 : 0) < maxCapacity;
    }

    public int GetAmount(ItemType itemType)
    {
        InventorySlot slot = items.Find(x => x.Item == itemType);

        return slot != null ? slot.Amount : 0;
    }

    public int GetCombinedAmount(Inventory otherInventory, ItemType itemType)
    {
        return GetAmount(itemType) + otherInventory.GetAmount(itemType);
    }

    public ItemType GetItemAt(int index)
    {
        if (index < 0 || index >= items.Count)
            return ItemType.None;

        return items[index].Item;
    }

    public ItemType GetBuffAt(int index)
    {
        if (index < 0 || index >= activeBuffs.Count)
            return ItemType.None;

        int i = 0;

        foreach (var item in activeBuffs)
        {
            if (i == index)
                return item;
            i++;
        }

        return ItemType.None;
    }

    public bool Empty()
    {
        return items.Count == 0;
    }

    public bool Has(ItemType itemType)
    {
        return ItemVault.IsBuff(itemType)
            ? activeBuffs.Contains(itemType)
            : items.Exists(x => x.Item == itemType);
    }

    public int GetLuckyAmount(ItemType itemType, int amount)
    {
        InventorySlot slot = items.Find(x => x.Item == itemType);

        if (slot == null || amount <= 0 || amount > slot.Amount)
            return 0;

        return Mathf.Min(slot.LuckyAmount, amount);
    }

    public void ClearItems()
    {
        items.Clear();
        OnInventoryChanged?.Invoke();
    }

    public bool Remove(ItemType itemType, int amount)
    {
        if (amount <= 0)
            return false;

        InventorySlot slot = items.Find(x => x.Item == itemType);

        if (slot == null || slot.Amount < amount)
            return false;

        int luckyToRemove = Mathf.Min(slot.LuckyAmount, amount);

        slot.LuckyAmount -= luckyToRemove;
        slot.Amount -= amount;

        if (slot.Amount == 0)
            items.Remove(slot);

        OnInventoryChanged?.Invoke();
        return true;
    }
}

public class InventorySlot
{
    public ItemType Item { get; }
    public int Amount { get; set; }
    public int LuckyAmount { get; set; }

    public InventorySlot(ItemType item, int amount, int luckyAmount = 0)
    {
        Item = item;
        Amount = amount;
        LuckyAmount = luckyAmount;
    }
}
