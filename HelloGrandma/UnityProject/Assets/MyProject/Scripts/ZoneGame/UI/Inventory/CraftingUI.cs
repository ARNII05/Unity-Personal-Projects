using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static Owl;

public class CraftingUI : MonoBehaviour
{
    private GameObject craftingUI;

    private Image childItemImg, coreItemImg;
    private TextMeshProUGUI itemTextCount;
    private GameObject boxBtn, childrenObj, purificationButton;
    private Button boxItemBtn;
    
    private Player player, otherPlayer;
    private Coroutine waitForStartingGameCoroutine;

    private const string itemsBasePath = "Prefabs/ItemsImg/";

    void Start()
    {
        craftingUI = transform.GetChild(0).gameObject;
        craftingUI.SetActive(false);
        
        boxBtn = craftingUI.transform.Find("CoreItemBtn").gameObject;
        boxItemBtn = boxBtn.GetComponent<Button>();
        childrenObj = craftingUI.transform.Find("ChildItem").gameObject;
        purificationButton = craftingUI.transform.Find("PurificationButton").gameObject;
        itemTextCount = childrenObj.transform.GetComponentInChildren<TextMeshProUGUI>();
        childItemImg = childrenObj.transform.Find("ItemImg").GetComponent<Image>();
        coreItemImg = craftingUI.transform.Find("CoreItem").Find("ItemIcon").GetComponent<Image>();

        purificationButton.SetActive(false);
    }

    public void SetPlayer(Player player)
    {
        UnsubscribeFromCraftingButtons();
        UnsubscribeFromInventories();
        this.player = player;
        player.inventory.OnInventoryChanged += UpdateUI;

        if (!player.IsServer)
            return;

        waitForStartingGameCoroutine = StartCoroutine(WaitForStartingGame());
    }

    private IEnumerator WaitForStartingGame()
    {
        yield return new WaitUntil(() => GameManager.Instance.IsGameStarted 
            && PlayerManager.Instance.GetOtherPlayer(player) != null);

        if (MapManager.Instance.enemyType != EnemyType.Owl)
            yield break;

        otherPlayer = PlayerManager.Instance.GetOtherPlayer(player);

        player.inventory.OnInventoryChanged -= UpdateOwlIcon;
        player.inventory.OnInventoryChanged += UpdateOwlIcon;
        otherPlayer.inventory.OnInventoryChanged -= UpdateOwlIcon;
        otherPlayer.inventory.OnInventoryChanged += UpdateOwlIcon;

        UpdateOwlIcon();
    }

    public void Init()
    {
        boxItemBtn.onClick.RemoveListener(player.craftingSystem.CraftBouquet);
        boxItemBtn.onClick.RemoveListener(player.craftingSystem.CraftLog);
        if (player.Role.Value == PlayerRole.Gardener)
        {
            boxItemBtn.onClick.AddListener(player.craftingSystem.CraftBouquet);
        }
        else
        {
            boxItemBtn.onClick.AddListener(player.craftingSystem.CraftLog);
        }
        SetUI();
        UpdateCanvasGroup(player.Role.Value == PlayerRole.Gardener
            ? player.craftingSystem.CanCraftBouquet()
            : player.craftingSystem.CanCraftLog());
    }

    private void UpdateUI()
    {
        UpdateItemTextCount(player.Role.Value);

        bool canBuildItem = player.Role.Value == PlayerRole.Gardener 
            ? player.craftingSystem.CanCraftBouquet() 
            : player.craftingSystem.CanCraftLog();

        UpdateCanvasGroup(canBuildItem);
    }

    private void UpdateCanvasGroup(bool haveNecessaryItems = false)
    {
        CanvasGroup canvasGroup = boxBtn.transform.GetComponent<CanvasGroup>();

        canvasGroup.alpha = haveNecessaryItems ? 1 : 0.4f;
        canvasGroup.interactable = haveNecessaryItems;
        canvasGroup.blocksRaycasts = haveNecessaryItems;
    }

    private void SetUI()
    {
        PlayerRole playerRole = player.Role.Value;

        UpdateItemTextCount(playerRole);

        childItemImg.sprite = (playerRole) switch
        {
            (PlayerRole.Gardener) => Resources.Load<Sprite>(itemsBasePath + "Flower"),
            _ => Resources.Load<Sprite>(itemsBasePath + "Branch"),
        };

        coreItemImg.sprite = (playerRole) switch
        {
            (PlayerRole.Gardener) => Resources.Load<Sprite>(itemsBasePath + "Bouquet"),
            _ => Resources.Load<Sprite>(itemsBasePath + "Log"),
        };
    }

    private void UpdateItemTextCount(PlayerRole playerRole)
    {
        ItemType itemType = playerRole == PlayerRole.Gardener ? ItemType.Flower : ItemType.Branch;

        int maxItemAmount = playerRole == PlayerRole.Gardener
            ? CraftingSystem.flowersForBouquet
            : CraftingSystem.branchesForLog;

        int itemAmount = player.inventory.GetAmount(itemType);


        itemTextCount.SetText("{0}/{1}", itemAmount, maxItemAmount);
    }

    private void UpdateOwlIcon()
    {
        player.GetPurificationsFragmentsRpc();
    }

    public void UpdatePurificationButton(int totalFragments)
    {
        bool show = false;

        if (MapManager.Instance.enemyType == EnemyType.Owl)
        {
            Owl owl = EnemyManager.Instance.Owl;

            bool isBuilder = player.Role.Value == PlayerRole.Builder;

            bool curseActive =
                owl.State.Value == OwlState.WaitingForPurification;

            show = isBuilder &&
                   curseActive &&
                   totalFragments >= CraftingSystem.purificationFragmentsForPurificationAmulet;
        }

        purificationButton.SetActive(show);
    }

    public void OnPurificationButtonClicked()
    {
        EnemyManager.Instance.Owl.CraftPurificationAmuletRpc();
    }

    public void OpenCraftingUI()
    {
        craftingUI.SetActive(true);
    }

    public void CloseCraftingUI()
    {
        craftingUI.SetActive(false);
    }

    private void UnsubscribeFromInventories()
    {
        if (waitForStartingGameCoroutine != null)
        {
            StopCoroutine(waitForStartingGameCoroutine);
            waitForStartingGameCoroutine = null;
        }

        if (player != null && player.inventory != null)
        {
            player.inventory.OnInventoryChanged -= UpdateUI;
            player.inventory.OnInventoryChanged -= UpdateOwlIcon;
        }

        if (otherPlayer != null && otherPlayer.inventory != null)
            otherPlayer.inventory.OnInventoryChanged -= UpdateOwlIcon;

        otherPlayer = null;
    }

    private void OnDestroy()
    {
        UnsubscribeFromInventories();
        UnsubscribeFromCraftingButtons();
    }

    private void UnsubscribeFromCraftingButtons()
    {
        if (boxItemBtn != null && player != null && player.craftingSystem != null)
        {
            boxItemBtn.onClick.RemoveListener(player.craftingSystem.CraftBouquet);
            boxItemBtn.onClick.RemoveListener(player.craftingSystem.CraftLog);
        }
    }
}
