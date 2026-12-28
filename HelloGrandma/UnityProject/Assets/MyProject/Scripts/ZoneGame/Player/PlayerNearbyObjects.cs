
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
    private Player1Controller traceController;

    private void Awake()
    {
        player = GetComponent<Player>();
        traceController = GetComponent<Player1Controller>();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (traceController != null)
            traceController.TraceRecord("trigger.enter.before", other: other);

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

        if (traceController != null)
            traceController.TraceRecord("trigger.enter.after", other: other);

        UpdateInteractionTooltip();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (traceController != null)
            traceController.TraceRecord("trigger.exit.before", other: other);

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

        if (traceController != null)
            traceController.TraceRecord("trigger.exit.after", other: other);

        UpdateInteractionTooltip();
    }

    public void UpdateInteractionTooltip()
    {
        if (player == null || !player.IsOwner ||
            InteractionTooltipUI.Instance == null)
            return;

        string message = GetInteractionMessage();
        if (traceController != null)
            traceController.TraceRecord("tooltip.select", message ?? "(none)");

        if (string.IsNullOrEmpty(message))
            InteractionTooltipUI.Instance.Clear();
        else
            InteractionTooltipUI.Instance.Show(message);
    }

    private string GetInteractionMessage()
    {
        if (CurrentRiverInteraction != null)
            return "E - Construir puente";

        if (NearbyChest != null)
            return "E - Abrir cofre";

        if (NearbyGrandma != null)
            return "E - Hablar con la abuela";

        if (ForgottenCrossroads != null)
            return "E - Abrir el mapa";

        if (tradeCollider != null)
            return "E - Comerciar";

        if (cursedArea != null && player.inventory.Has(ItemType.RunicKey))
            return "E - Desbloquear camino";

        return null;
    }

    public void ClearNearbyObjects()
    {
        if (traceController != null)
            traceController.TraceRecord("nearby.clear.before");

        CurrentBorderZone = null;
        NearbyChest = null;
        ForgottenCrossroads = null;
        NearbyGrandma = null;
        CurrentRiverInteraction = null;
        tradeCollider = null;
        cursedArea = null;

        if (traceController != null)
            traceController.TraceRecord("nearby.clear.after");

        UpdateInteractionTooltip();
    }
}
