using UnityEngine;
using TMPro;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class MissingLogsUI : MonoBehaviour
{
    public static MissingLogsUI Instance { get; private set; }

    private GameObject missingLogsUI, bridged, notBridged;

    private Player player;

    private int currentMissingLogs, currentPlayerLogs;
    private InteractResult currentInteractResult;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        missingLogsUI = transform.Find("MissingLogsUI").gameObject;
        bridged = missingLogsUI.transform.Find("Bridged").gameObject;
        notBridged = missingLogsUI.transform.Find("NotBridged").gameObject;
        
        missingLogsUI.SetActive(false);
        bridged.SetActive(false);
        notBridged.SetActive(false);
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    public void Init(Player player)
    {
        this.player = player;
    }

    public void ShowMissingLogs(int missingLogs, int playerLogs, InteractResult interactResult)
    {
        player.SetState(PlayerState.MissingLogsUI);

        currentMissingLogs = missingLogs;
        currentPlayerLogs = playerLogs;
        currentInteractResult = interactResult;

        missingLogsUI.SetActive(true);
        notBridged.SetActive(false);
        bridged.SetActive(false);

        if (interactResult == InteractResult.IsBridged)
        {
            bridged.SetActive(true);
            return;
        }

        notBridged.SetActive(true);
        RefreshMissingLogsText();
    }

    private void RefreshMissingLogsText()
    {
        int necessaryLogs = CraftingSystem.logsForBridge;

        TMP_Text mainText = notBridged.transform.Find("MainText").GetComponent<TMP_Text>();
        GameObject itemBox = notBridged.transform.Find("ItemBox").gameObject;
        TMP_Text itemCount = itemBox.transform.Find("ItemCount").GetComponent<TMP_Text>();

        itemCount.SetText("{0} / {1}", currentPlayerLogs, necessaryLogs);

        string requirementKey = currentMissingLogs == 1
            ? LocalizationKeys.Inventory.MissingLogsOne
            : LocalizationKeys.Inventory.MissingLogsMany;
        mainText.text = GameLocalization.Get(
            LocalizationKeys.InventoryTable, requirementKey, currentMissingLogs);
    }

    private void OnLocaleChanged(Locale locale)
    {
        if (missingLogsUI.activeSelf && notBridged.activeSelf)
            RefreshMissingLogsText();
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

        if (Instance == this)
            Instance = null;
    }

    public void Close()
    {
        player.SetState(PlayerState.Normal);
        missingLogsUI.SetActive(false);
    }
}
