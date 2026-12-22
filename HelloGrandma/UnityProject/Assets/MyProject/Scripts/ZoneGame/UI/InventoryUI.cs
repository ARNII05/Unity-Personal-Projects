using System;
using System.Collections;
using System.Linq;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class InventoryUI : MonoBehaviour
{
    private static readonly WaitForSeconds _waitForSeconds1_5 = new(1.5f);
    
    [SerializeField] private int toWho;

    [SerializeField]
    private GameObject inventoryFullImg;

    private GameObject inventoryUI, itemTransferControlsGrid, boxesGrid, luckyItems;

    public Inventory inventory;

    private Player player;

    private CraftingUI craftingUI;

    public CraftingUI GetCraftingUI() => craftingUI;

    private const string boxPrefabPath = "Prefabs/Objects/InventoryBox";

    private Coroutine luckBonusCoroutine, inventoryFullCoroutine;

    private TMP_Text luckyItemsText;

    private int accumulatedLuckyItems = 0;

    private void Awake()
    {
        inventoryUI = gameObject.transform.GetChild(0).gameObject;
        InitLuckyItems();
        craftingUI = FindFirstObjectByType<CraftingUI>();
        itemTransferControlsGrid = inventoryUI.transform.Find("ItemTransferControlsGrid").gameObject;
        boxesGrid = inventoryUI.transform.Find("BoxesGrid").gameObject;

        itemTransferControlsGrid.SetActive(false);

        InitBoxesGrid();

        ChangeItemBoxStatus(false);
        inventoryUI.SetActive(false);
        inventoryFullImg.SetActive(false);
    }

    private void InitLuckyItems()
    {
        Transform luckyItemsTrans = inventoryUI.transform.Find("LuckyItems");

        if (luckyItemsTrans == null)
            return;

        luckyItems = luckyItemsTrans.gameObject;

        luckyItemsText = luckyItems.GetComponentInChildren<TMP_Text>();

        luckyItems.SetActive(false);
    }

    private void InitBoxesGrid()
    {
        foreach (Transform child in boxesGrid.transform)
            Destroy(child.gameObject);

        GameObject boxPrefab = Resources.Load<GameObject>(boxPrefabPath);

        if (boxPrefab == null)
        {
            Debug.LogError($"Prefab not found in: {boxPrefabPath}");
            return;
        }

        for (int i = 0; i < Inventory.maxCapacity; i++)
        {
            GameObject box = Instantiate(boxPrefab, boxesGrid.transform);

            if (!box.TryGetComponent(out InventoryButton inventoryButton))
            {
                Debug.LogError($"InventoryButton not found in prefab: {boxPrefabPath}");
                Destroy(box);
                continue;
            }

            inventoryButton.index = i;
            inventoryButton.toWho = toWho;
            inventoryButton.isBuffUI = false;
            
            box.name = $"Box{i + 1}";
        }
    }

    public void SetPlayer(Player player)
    {
        this.player = player;
        SetInventory(player.inventory);
        craftingUI.SetPlayer(player);
    }

    public void InitCraftingUI()
    {
        craftingUI.Init();
    }

    public void SetInventory(Inventory newInventory)
    {
        if (inventory != null)
            inventory.OnInventoryChanged -= Refresh;

        inventory = newInventory;

        if (inventory != null)
            inventory.OnInventoryChanged += Refresh;

        Refresh();
    }

    private void OnDestroy()
    {
        if (inventory != null)
            inventory.OnInventoryChanged -= Refresh;
    }

    private void ChangeItemBoxStatus(bool status)
    {
        for (int i = 0; i < Inventory.maxCapacity && i < boxesGrid.transform.childCount; i++)
        {
            GameObject actualBox = boxesGrid.transform.GetChild(i).gameObject;
            actualBox.GetComponent<Button>().interactable = status;

            UpdateBoxLock(actualBox);

            GameObject itemBox = actualBox.transform.Find("IconBox").gameObject;
            itemBox.SetActive(status);
        }
    }

    public void ChangeButtonStatus(bool status)
    {
        for (int i = 0; i < Inventory.maxCapacity && i < boxesGrid.transform.childCount; i++)
        {
            GameObject actualBox = boxesGrid.transform.GetChild(i).gameObject;
            actualBox.GetComponent<Button>().interactable = false;
        }

        if (!status)
            return;

        for (int i = 0; i < inventory.Items.Count && i < boxesGrid.transform.childCount; i++)
        {
            GameObject actualBox = boxesGrid.transform.GetChild(i).gameObject;
            actualBox.GetComponent<Button>().interactable = status;
        }
    }

    private void Refresh()
    {
        for (int j = 0; j < Inventory.maxCapacity && j < boxesGrid.transform.childCount; j++)
        {
            GameObject box =
                boxesGrid.transform.GetChild(j).gameObject;

            GameObject iconBox =
                box.transform.Find("IconBox").gameObject;

            iconBox.SetActive(false);
        }

        for (int j = 0; j < Inventory.maxCapacity && j < boxesGrid.transform.childCount; j++)
        {
            GameObject box =
                boxesGrid.transform.GetChild(j).gameObject;

            UpdateBoxLock(box, false);
        }

        int i = 0;

        foreach (var item in inventory.Items)
        {
            if (i >= boxesGrid.transform.childCount)
                break;

            UpdateItemBox(i, item.Item, item.Amount);
            i++;
        }
    }

    private void UpdateItemBox(int i, ItemType itemType, int amount)
    {
        if (i >= boxesGrid.transform.childCount)
            return;

        GameObject actualBox =
            boxesGrid.transform.GetChild(i).gameObject;

        GameObject iconBox =
            actualBox.transform.Find("IconBox").gameObject;

        TextMeshProUGUI itemBoxText =
            iconBox.GetComponentInChildren<TextMeshProUGUI>();

        UpdateBoxLock(actualBox, !ItemVault.IsTransferable(itemType));

        Image itemImage =
            iconBox.transform.Find("ItemIcon").GetComponent<Image>();

        itemImage.sprite = ItemVault.GetItemSprite(itemType);
        itemBoxText.SetText("{0}", amount);

        iconBox.SetActive(true);
    }

    private void UpdateBoxLock(GameObject box, bool isTransferable = false)
    {
        Transform lockTrans = box.transform.Find("IconBox").Find("Lock");

        if (lockTrans == null)
            return;

        lockTrans.gameObject.SetActive(isTransferable);
    }
    
    public void UpdateLuckyItems(int extraAmount)
    {
        if (extraAmount <= 0 || luckyItems == null)
            return;

        accumulatedLuckyItems += extraAmount;

        if (luckBonusCoroutine != null)
            StopCoroutine(luckBonusCoroutine);

        luckBonusCoroutine = StartCoroutine(StartLuckyTimer());
    }

    private IEnumerator StartLuckyTimer()
    {
        luckyItems.SetActive(true);
        luckyItemsText.SetText("+{0}", accumulatedLuckyItems);

        yield return _waitForSeconds1_5;

        luckyItems.SetActive(false);
        accumulatedLuckyItems = 0;
        luckBonusCoroutine = null;
    }

    public void ShowInventoryFullIcon()
    {
        if (inventoryFullCoroutine != null)
            StopCoroutine(inventoryFullCoroutine);

        inventoryFullCoroutine = StartCoroutine(ShowInventoryFullIconCoroutine());
    }

    private IEnumerator ShowInventoryFullIconCoroutine()
    {
        inventoryFullImg.SetActive(true);

        yield return _waitForSeconds1_5;

        inventoryFullImg.SetActive(false);

        inventoryFullCoroutine = null;
    }

    public void ToggleInventory()
    {
        if (!inventoryUI.activeSelf) ShowInventoryAndCrafting();
        else HideInventoryAndCrafting();
    }

    private void ShowInventoryAndCrafting()
    {
        player.SetState(PlayerState.Inventory);
        ShowInventory();
        craftingUI.OpenCraftingUI();
    }

    private void HideInventoryAndCrafting()
    {
        player.SetState(PlayerState.Normal);
        HideInventory();
        craftingUI.CloseCraftingUI();
    }

    public void ShowInventory(bool showGrid = false)
    {
        itemTransferControlsGrid.SetActive(showGrid);
        inventoryUI.SetActive(true);
    }

    public void HideInventory()
    {
        itemTransferControlsGrid.SetActive(false);
        inventoryUI.SetActive(false);
    }
}
