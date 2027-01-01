using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class SwampDialogue : MonoBehaviour
{
    [SerializeField] private GameObject swampDialogue;

    private GameObject stolenItemBox, recoverItemBox, itemRecovered, stolenItems;

    private TextMeshProUGUI recoverSwampMsg, countStolenText;

    private Image stolenItemBoxItemImg, recoverItemBoxItemImg;

    private RecoveryState currentRecoveryState;

    private void Awake()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;

        swampDialogue.SetActive(false);

        stolenItemBox = swampDialogue.transform.Find("StolenItemBox").gameObject;
        stolenItems = stolenItemBox.transform.Find("StolenItems").gameObject;
        stolenItemBoxItemImg = stolenItems.transform.Find("ItemImage").GetComponent<Image>();
        countStolenText = stolenItemBoxItemImg.transform.GetComponentInChildren<TextMeshProUGUI>();

        recoverItemBox = swampDialogue.transform.Find("RecoverItemBox").gameObject;
        itemRecovered = recoverItemBox.transform.Find("ItemRecovered").gameObject;
        recoverSwampMsg = recoverItemBox.transform.Find("SwampMsg").GetComponent<TextMeshProUGUI>();
        recoverItemBoxItemImg = itemRecovered.transform.Find("ItemImage").GetComponent<Image>();
    }

    public void ShowStolenItems(ItemType[] items, int[] amount)
    {
        swampDialogue.SetActive(true);
        stolenItems.SetActive(items.Length > 0);

        for (int i = 0; i < items.Length; i++)
        { 
            stolenItemBoxItemImg.sprite = ItemVault.GetItemSprite(items[i]);
            countStolenText.SetText("x{0}", amount[i]);
        }
    }

    public void ShowRecoveredItem(ItemType item, int amount, RecoveryState recoveryState)
    {
        currentRecoveryState = recoveryState;
        itemRecovered.SetActive(recoveryState == RecoveryState.ItemRecovered);
        recoverSwampMsg.gameObject.SetActive(recoveryState != RecoveryState.ItemRecovered);

        if (recoveryState != RecoveryState.ItemRecovered)
        {
            recoverSwampMsg.text = GetRecoveredItemMsg(recoveryState);
            return;
        }

        TextMeshProUGUI amountText = recoverItemBoxItemImg.transform.GetComponentInChildren<TextMeshProUGUI>();

        recoverItemBoxItemImg.sprite = ItemVault.GetItemSprite(item);
        amountText.SetText("x{0}", amount);
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    public void Close()
    {
        swampDialogue.SetActive(false);
    }

    private void OnLocaleChanged(Locale locale)
    {
        if (recoverItemBox.activeInHierarchy &&
            recoverSwampMsg.gameObject.activeSelf &&
            currentRecoveryState != RecoveryState.ItemRecovered)
        {
            recoverSwampMsg.text = GetRecoveredItemMsg(currentRecoveryState);
        }
    }

    private string GetRecoveredItemMsg(RecoveryState recoveryState)
    {
        return recoveryState switch
        {
            RecoveryState.NoItemsToRecover => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Swamp.NoItemsToRecover),
            RecoveryState.ProbToRecoverFailed => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Swamp.RecoveryFailed),
            RecoveryState.NoSpaceInInventory => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Swamp.InventoryFull),
            RecoveryState.NoItemsStolen => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Swamp.NothingStolen),
            _ => ""
        };
    }
}
