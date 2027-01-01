using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class TooltipUI : MonoBehaviour
{
    private GameObject toolTipUI;

    private TextMeshProUGUI itemName, itemType, itemCount, itemDesc;

    private Image lockImg;

    private RectTransform tooltipRect;
    private RectTransform parentRect;
    private Canvas canvas;

    [SerializeField] private float mouseOffset = 15f;

    private ItemType currentItem = ItemType.None;
    private int currentAmount;

    private void Awake()
    {
        toolTipUI = transform.Find("TooltipUI").gameObject;
        tooltipRect = toolTipUI.GetComponent<RectTransform>();
        parentRect = tooltipRect.parent as RectTransform;
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        itemName = toolTipUI.transform.Find("ItemName").GetComponent<TextMeshProUGUI>();
        itemType = toolTipUI.transform.Find("ItemType").GetComponent<TextMeshProUGUI>();
        itemCount = toolTipUI.transform.Find("ItemCount").GetComponent<TextMeshProUGUI>();
        itemDesc = toolTipUI.transform.Find("ItemDesc").GetComponent<TextMeshProUGUI>();
        lockImg = toolTipUI.transform.Find("LockImg").GetComponent<Image>();

        toolTipUI.SetActive(false);
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }


    private void UpdateTooltipPosition(RectTransform slotRect)
    {
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera;

        // Obtener las esquinas del slot.
        Vector3[] slotCorners = new Vector3[4];
        slotRect.GetWorldCorners(slotCorners);

        Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(cam, slotCorners[0]);
        Vector2 topLeft = RectTransformUtility.WorldToScreenPoint(cam, slotCorners[1]);
        Vector2 topRight = RectTransformUtility.WorldToScreenPoint(cam, slotCorners[2]);
        Vector2 bottomRight = RectTransformUtility.WorldToScreenPoint(cam, slotCorners[3]);

        float centerX = (bottomLeft.x + bottomRight.x) / 2f;
        float centerY = (bottomLeft.y + topLeft.y + topRight.y + bottomRight.y) / 4f;

        // Obtener el tamaño real del tooltip.
        Vector3[] tooltipCorners = new Vector3[4];
        tooltipRect.GetWorldCorners(tooltipCorners);

        float tooltipWidth = Vector2.Distance(
            RectTransformUtility.WorldToScreenPoint(cam, tooltipCorners[0]),
            RectTransformUtility.WorldToScreenPoint(cam, tooltipCorners[3])
        );

        float tooltipHeight = Vector2.Distance(
            RectTransformUtility.WorldToScreenPoint(cam, tooltipCorners[0]),
            RectTransformUtility.WorldToScreenPoint(cam, tooltipCorners[1])
        );

        float offset = mouseOffset * canvas.scaleFactor;

        // Comprobar si cabe debajo del slot.
        bool showBelow = bottomLeft.y - tooltipHeight - offset >= 0;

        // Elegir posición vertical.
        float targetY = showBelow
            ? bottomLeft.y - tooltipHeight / 2f - offset
            : topLeft.y + tooltipHeight / 2f + offset;

        targetY += 30f;

        // Mantener el tooltip dentro de la pantalla.
        float halfWidth = tooltipWidth / 2f;
        float halfHeight = tooltipHeight / 2f;

        centerX = Mathf.Clamp(centerX, halfWidth, Screen.width - halfWidth);
        targetY = Mathf.Clamp(targetY, halfHeight, Screen.height - halfHeight);

        // Centrar el pivot.
        tooltipRect.pivot = new Vector2(0.5f, 0.5f);

        // Convertir coordenadas de pantalla a coordenadas locales.
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            new Vector2(centerX, targetY),
            cam,
            out Vector2 localPoint
        );

        tooltipRect.anchorMin = new Vector2(0.5f, 0.5f);
        tooltipRect.anchorMax = new Vector2(0.5f, 0.5f);
        tooltipRect.anchoredPosition = localPoint;
    }


    public void ShowTooltip(ItemType item, int amount, RectTransform slotRect)
    {
        currentItem = item;
        currentAmount = amount;
        toolTipUI.SetActive(true);
        UpdateTooltipPosition(slotRect);

        if (currentItem == ItemType.None)
        {
            HideTooltip();
            return;
        }

        RefreshTooltipText();
    }

    private void RefreshTooltipText()
    {
        if (currentItem == ItemType.None)
            return;

        itemName.text = ItemVault.GetItemName(currentItem);
        itemType.text = ItemVault.GetItemType(currentItem);
        itemCount.text = !ItemVault.IsBuff(currentItem) ? $"x{currentAmount}" : "x1";
        itemDesc.text = ItemVault.GetItemDescription(currentItem);
        lockImg.gameObject.SetActive(!ItemVault.IsTransferable(currentItem));
    }

    private void OnLocaleChanged(Locale locale)
    {
        if (toolTipUI != null && toolTipUI.activeSelf)
            RefreshTooltipText();
    }

    public void HideTooltip()
    {
        currentItem = ItemType.None;
        currentAmount = 0;
        toolTipUI.SetActive(false);
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }
}
