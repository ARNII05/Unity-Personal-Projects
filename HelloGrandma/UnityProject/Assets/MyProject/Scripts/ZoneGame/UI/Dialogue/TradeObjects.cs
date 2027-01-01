using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class TradeObjects : MonoBehaviour
{
    private static readonly WaitForSeconds _waitForSeconds3 = new(3f);
    private GameObject tradeUI;
    
    private int actualAmount = 1;
    private Coroutine adviceCoroutine;

    private ItemType[] comercialItems;

    private ItemType selectedItem = ItemType.None;

    private GameObject comercialBox,
        comercialBoxItemsGrid, buyBox, gridUI, buyBoxItemsGrid;
    private TextMeshProUGUI playerCoinsText, adviceText, shopText, exitHintText;

    private Button tradeButton;

    private Player player;

    private TradeMode tradeMode;

    private PurchaseResult lastAdviceResult;
    private bool lastAdviceWasRpc;

    private Vector2Int villagePos;

    private void Awake()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

        tradeUI = transform.Find("TradeUI").gameObject;

        shopText = tradeUI.transform.Find("TextPanel").GetComponentInChildren<TextMeshProUGUI>();
        exitHintText = tradeUI.transform.Find("Text (TMP)").GetComponent<TextMeshProUGUI>();
        playerCoinsText = tradeUI.transform.Find("PlayerCoins").GetComponentInChildren<TextMeshProUGUI>();
        comercialBox = tradeUI.transform.Find("ComercialBox").gameObject;
        comercialBoxItemsGrid = comercialBox.transform.Find("ItemsGrid").gameObject;
        buyBox = tradeUI.transform.Find("BuyBox").gameObject;
        tradeButton = buyBox.transform.Find("ButtonUI").Find("CanvasGroup").Find("BuyButton").GetComponent<Button>();
        gridUI = buyBox.transform.Find("GridUI").gameObject;
        buyBoxItemsGrid = gridUI.transform.Find("ItemsGrid").gameObject;
        adviceText = buyBox.transform.Find("AdviceText").GetComponent<TextMeshProUGUI>();

        tradeUI.SetActive(false);

        adviceText.text = "";

        StartCoroutine(SetStarterItem());
    }

    private IEnumerator SetStarterItem()
    {
        yield return new WaitUntil(() => MapManager.Instance != null 
            && MapManager.Instance.enemyType != EnemyType.None);

        ItemType starterItem = MapManager.Instance.enemyType switch
        {
            EnemyType.Wolf => ItemType.Meat,
            EnemyType.Owl => ItemType.RunicKey,
            _ => ItemType.None
        };

        if (starterItem == ItemType.None)
        {
            Debug.LogError("Starter item is None. Check the enemy type.");
            yield break;
        }

        GameObject starterItemObj = comercialBoxItemsGrid.transform.Find("InitalItem").gameObject;

        starterItemObj.name = starterItem.ToString();

        Image starterItemImage = starterItemObj.transform.Find("Item").GetComponent<Image>();

        starterItemImage.sprite = ItemVault.GetItemSprite(starterItem);

        comercialItems = new ItemType[] { ItemType.Flower, ItemType.Branch, starterItem, ItemType.None };
    }

    public void Init(Player player)
    {
        this.player = player;

        tradeUI.SetActive(false);
    }

    public void OpenTrade(TradeMode tradeMode, Vector2Int villagePos)
    {
        tradeUI.SetActive(true);
        this.tradeMode = tradeMode;
        this.villagePos = villagePos;

        RefreshTradeLabels();

        UpdateUI();
    }
    
    private void RefreshTradeLabels()
    {
        shopText.text = GameLocalization.Get(
            LocalizationKeys.ShopsTable,
            tradeMode == TradeMode.Buy
                ? LocalizationKeys.Shops.BuyTitle
                : LocalizationKeys.Shops.SellTitle);

        tradeButton.transform.GetComponentInChildren<TextMeshProUGUI>().text =
            GameLocalization.Get(
                LocalizationKeys.ShopsTable,
                tradeMode == TradeMode.Buy
                    ? LocalizationKeys.Shops.BuyButton
                    : LocalizationKeys.Shops.SellButton);

        exitHintText.text = GameLocalization.Get(
            LocalizationKeys.UITable,
            LocalizationKeys.Dialogue.ExitHint);
    }

    private void OnLocaleChanged(Locale locale)
    {
        if (!tradeUI.activeSelf)
            return;

        RefreshTradeLabels();

        if (adviceText.gameObject.activeSelf)
            WriteOnAdviceText(lastAdviceResult, lastAdviceWasRpc);
    }

    public void ClosePanel()
    {
        selectedItem = ItemType.None;
        
        tradeUI.SetActive(false);
    }

    public void SelectItem(int index)
    {
        actualAmount = 1;
        
        UpdateComercialBoxItemGrid(index);
        UpdateBuyBox();
    }

    public void DeselectItem()
    {
        actualAmount = 1;
        selectedItem = ItemType.None;
        gridUI.SetActive(false);
    }

    public void UpdateUI(bool callingInRpc = false)
    {
        if (!tradeUI.activeSelf)
            return;
        
        playerCoinsText.SetText("x{0}", player.inventory.GetAmount(ItemType.Coin));
        UpdateComercialBox(callingInRpc);
        UpdateBuyBox();
    }

    private void UpdateComercialBoxItemGrid(int index)
    {
        foreach (Transform child in comercialBoxItemsGrid.transform)
        {
            GameObject background = child.Find("Background").gameObject;

            if (background == null)
                continue;

            background.SetActive(false);
        }

        ItemType newSelection = comercialItems[index];

        bool wasSameItem = selectedItem == newSelection;

        selectedItem = wasSameItem ? ItemType.None : newSelection;

        if (newSelection == ItemType.None)
            return;

        GameObject actualChild = comercialBoxItemsGrid.transform.GetChild(index).gameObject;
        GameObject actualBackground = actualChild.transform.Find("Background").gameObject;

        actualBackground.SetActive(!wasSameItem);
    }

    private void UpdateComercialBox(bool callingInRpc = false)
    {
        foreach (Transform child in comercialBoxItemsGrid.transform)
        {
            ItemType itemType = (ItemType)Enum.Parse(typeof(ItemType), child.name);
            TextMeshProUGUI maxItemAmount = child.Find("MaxAmount").GetComponent<TextMeshProUGUI>();
            TextMeshProUGUI itemCost = child.Find("Coin").GetComponentInChildren<TextMeshProUGUI>();
            GameObject background = child.Find("Background").gameObject;

            if (background != null && !callingInRpc)
                background.SetActive(false);

            maxItemAmount.SetText("x{0}", PurchaseSystem.Instance.GetAmountLeft(villagePos, itemType, tradeMode));
            itemCost.SetText("x{0}", PurchaseSystem.Instance.GetItemPrice(itemType));
        }
    }

    private void UpdateBuyBox()
    {
        if (selectedItem == ItemType.None)
        {
            adviceText.gameObject.SetActive(false);
            gridUI.SetActive(false);
            return;
        }

        gridUI.SetActive(true);

        GameObject zell = buyBoxItemsGrid.transform.Find("Zell").gameObject;
        GameObject item = zell.transform.Find("Item").gameObject;
        GameObject coin = zell.transform.Find("Coin").gameObject;

        item.GetComponent<Image>().sprite = ItemVault.GetItemSprite(selectedItem);
        item.GetComponentInChildren<TextMeshProUGUI>().SetText("x{0}", actualAmount);
        coin.GetComponentInChildren<TextMeshProUGUI>().SetText("x{0}", actualAmount * PurchaseSystem.Instance.GetItemPrice(selectedItem));

        UpdateBuyButton();
    }

    private void UpdateBuyButton()
    {
        CanvasGroup canvasGroup = buyBox.transform.Find("ButtonUI").GetComponentInChildren<CanvasGroup>();
        Button buyButton = canvasGroup.transform.Find("BuyButton").GetComponent<Button>();
        GameObject lockObj = buyBox.transform.Find("ButtonUI").Find("Lock").gameObject;

        PurchaseResult purchaseResult = GetPurchaseResult();

        bool canBuyObject = purchaseResult == PurchaseResult.Success;

        lockObj.SetActive(!canBuyObject);

        canvasGroup.alpha = canBuyObject ? 1f : 0.4f;
        buyButton.interactable = canBuyObject;

        WriteOnAdviceText(purchaseResult);
    }

    public void WriteOnAdviceText(
        PurchaseResult purchaseResult,
        bool callingInRpc = false)
    {
        lastAdviceResult = purchaseResult;
        lastAdviceWasRpc = callingInRpc;

        string newMessage = purchaseResult switch
        {
            PurchaseResult.InventoryFull => GameLocalization.Get(
                LocalizationKeys.ShopsTable, LocalizationKeys.Shops.InventoryFull),
            PurchaseResult.OutOfStock => GameLocalization.Get(
                LocalizationKeys.ShopsTable, LocalizationKeys.Shops.OutOfStock),
            PurchaseResult.InvalidAmount => GameLocalization.Get(
                LocalizationKeys.ShopsTable, LocalizationKeys.Shops.InvalidAmount),
            PurchaseResult.Success => callingInRpc
                ? GameLocalization.Get(
                    LocalizationKeys.ShopsTable,
                    tradeMode == TradeMode.Buy
                        ? LocalizationKeys.Shops.BuySuccess
                        : LocalizationKeys.Shops.SellSuccess)
                : "",
            PurchaseResult.NotEnoughItems => GameLocalization.Get(
                LocalizationKeys.ShopsTable,
                tradeMode == TradeMode.Buy
                    ? LocalizationKeys.Shops.InsufficientCoins
                    : LocalizationKeys.Shops.InsufficientItems),
            _ => GameLocalization.Get(
                LocalizationKeys.ShopsTable, LocalizationKeys.Shops.Error)
        };

        if (adviceCoroutine != null)
        {
            StopCoroutine(adviceCoroutine);
            adviceCoroutine = null;
        }

        if (string.IsNullOrEmpty(newMessage))
        {
            adviceText.gameObject.SetActive(false);
            return;
        }

        adviceText.color = purchaseResult == PurchaseResult.Success
            ? new Color32(117, 185, 138, 255)
            : new Color32(212, 119, 119, 255);
        adviceText.text = newMessage;
        adviceText.gameObject.SetActive(true);

        adviceCoroutine = StartCoroutine(HideAdviceText());
    }

    private IEnumerator HideAdviceText()
    {
        yield return _waitForSeconds3;
        
        adviceText.gameObject.SetActive(false);
        adviceCoroutine = null;
    }

    public void TradeItem()
    {
        PurchaseResult purchaseResult = GetPurchaseResult();

        if (purchaseResult != PurchaseResult.Success)
            return;

        ItemType itemToRemove = tradeMode == TradeMode.Buy ? ItemType.Coin : selectedItem;
        ItemType itemToAdd = tradeMode == TradeMode.Buy ? selectedItem : ItemType.Coin;

        player.TradeItemRpc(selectedItem, itemToAdd, itemToRemove, actualAmount, tradeMode);
    }

    public void SumAmount()
    {
        if (selectedItem == ItemType.None)
            return;

        actualAmount++;

        PurchaseResult purchaseResult = GetPurchaseResult();

        if (purchaseResult != PurchaseResult.Success)
        {
            actualAmount--;
            WriteOnAdviceText(purchaseResult);
            return;
        }
            
        UpdateBuyBox();
    }

    public void ReduceAmount()
    {
        if (selectedItem == ItemType.None)
            return;

        if (actualAmount <= 1)
            return;

        actualAmount--;

        UpdateBuyBox();
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private PurchaseResult GetPurchaseResult()
    {
        ItemType itemToRemove = tradeMode == TradeMode.Buy ? ItemType.Coin : selectedItem;
        ItemType itemToAdd = tradeMode == TradeMode.Buy ? selectedItem : ItemType.Coin;

        return PurchaseSystem.Instance.CanTradeItem(selectedItem, itemToAdd, itemToRemove, 
            actualAmount, tradeMode, player, villagePos);
    }
}