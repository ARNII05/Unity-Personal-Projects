
using UnityEngine;

[RequireComponent(typeof(Player))]
public class PlayerNearbyObjects : MonoBehaviour
{
    public BorderZone CurrentBorderZone { get; private set; }
    public Chest NearbyChest { get; private set; }

    public GameObject ForgottenCrossroads { get; private set; }
    public GameObject NearbyGrandma { get; private set; }
    public GameObject CurrentRiverInteraction { get; private set; }

    public GameObject tradeCollider { get; private set; }

    public GameObject cursedArea { get; private set; }

    private Player player;

    private void Awake()
    {
        player = GetComponent<Player>();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        switch (other.tag)
        {
            case "Border":
                if (!player.IsOwner)
                    break;

                CurrentBorderZone = other.GetComponent<BorderZone>();

                if (player.LocalState == PlayerState.Normal)
                    player.ChangeZone();

                break;

            case "Chest":
                NearbyChest = other.GetComponentInParent<Chest>();
                break;

            case "RiverInteractor":
                CurrentRiverInteraction = other.gameObject;
                break;

            case "Grandma":
                NearbyGrandma = other.gameObject;
                break;

            case "ForgottenCrossroads":
                ForgottenCrossroads = other.gameObject;
                break;

            case "Trade":
                tradeCollider = other.gameObject;
                break;

            case "CursedArea":
                cursedArea = other.gameObject;
                break;
        }

        UpdateInteractionTooltip();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        switch (other.tag)
        {
            case "Border":
                if (CurrentBorderZone == other.GetComponent<BorderZone>())
                    CurrentBorderZone = null;
                break;

            case "Chest":
            {
                Chest exitingChest = other.GetComponentInParent<Chest>();

                if (NearbyChest == exitingChest)
                    NearbyChest = null;

                break;
            }

            case "RiverInteractor":
                CurrentRiverInteraction = null;
                break;

            case "Grandma":
                NearbyGrandma = null;
                break;

            case "ForgottenCrossroads":
                ForgottenCrossroads = null;
                break;

            case "Trade":
                tradeCollider = null;
                break;

            case "CursedArea":
                cursedArea = null;
                break;
        }

        UpdateInteractionTooltip();
    }

    public void UpdateInteractionTooltip()
    {
        if (player == null || !player.IsOwner ||
            InteractionTooltipUI.Instance == null)
            return;

        string message = GetInteractionMessage();
        if (string.IsNullOrEmpty(message))
            InteractionTooltipUI.Instance.Clear();
        else
            InteractionTooltipUI.Instance.Show(message);
    }

    private string GetInteractionMessage()
    {
        if (CurrentRiverInteraction != null)
            return GameLocalization.Get(LocalizationKeys.InventoryTable, LocalizationKeys.Inventory.BuildBridge);

        if (NearbyChest != null)
            return GameLocalization.Get(LocalizationKeys.InventoryTable, LocalizationKeys.Inventory.OpenChest);

        if (NearbyGrandma != null)
            return GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Interaction.TalkToGrandma);

        if (ForgottenCrossroads != null)
            return GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Interaction.OpenMap);

        if (tradeCollider != null)
            return GameLocalization.Get(LocalizationKeys.ShopsTable, LocalizationKeys.Shops.TradePrompt);

        if (cursedArea != null && player.inventory.Has(ItemType.RunicKey))
            return GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Interaction.UnlockPath);

        return null;
    }

    public void ClearNearbyObjects()
    {
        CurrentBorderZone = null;
        NearbyChest = null;
        ForgottenCrossroads = null;
        NearbyGrandma = null;
        CurrentRiverInteraction = null;
        tradeCollider = null;
        cursedArea = null;

        UpdateInteractionTooltip();
    }
}
