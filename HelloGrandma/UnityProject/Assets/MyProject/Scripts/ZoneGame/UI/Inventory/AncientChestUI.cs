using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class AncientChestUI : MonoBehaviour
{
    public static AncientChestUI Instance { get; private set; }

    private GameObject ancientChestUI;

    private Player player;
    private int currentAmountOfAncientRelics;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        ancientChestUI = transform.GetChild(0).gameObject;
        ancientChestUI.SetActive(false);
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    public void InitPlayer(Player player)
    {
        this.player = player;
    }

    public void ShowPanel(int amountOfAncientRelics)
    {
        currentAmountOfAncientRelics = amountOfAncientRelics;
        player.SetState(PlayerState.AncientChestUI);

        ancientChestUI.SetActive(true);

        FillUI(amountOfAncientRelics);
    }

    private void FillUI(int amountOfAncientRelics)
    {
        int ancientRelicsPerChest = CraftingSystem.ancientRelicsToOpenAncientChest;

        TMP_Text mainText = ancientChestUI.transform.Find("MainText").GetComponent<TMP_Text>();
        TMP_Text itemAmountText = ancientChestUI.transform.Find("ItemBox").GetComponentInChildren<TMP_Text>();

        string requirementKey = ancientRelicsPerChest == 1
            ? LocalizationKeys.Inventory.AncientRelicOne
            : LocalizationKeys.Inventory.AncientRelicMany;
        mainText.text = GameLocalization.Get(
            LocalizationKeys.InventoryTable, requirementKey, ancientRelicsPerChest);
        itemAmountText.SetText("{0} / {1}", amountOfAncientRelics, ancientRelicsPerChest);
    }

    private void OnLocaleChanged(Locale locale)
    {
        if (ancientChestUI != null && ancientChestUI.activeSelf)
            FillUI(currentAmountOfAncientRelics);
    }

    public void HidePanel()
    {
        player.SetState(PlayerState.Normal);
        ancientChestUI.SetActive(false);
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        if (Instance == this)
            Instance = null;
    }
}
