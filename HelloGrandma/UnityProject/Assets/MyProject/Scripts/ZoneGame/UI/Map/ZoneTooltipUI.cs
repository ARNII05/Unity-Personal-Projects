using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class ZoneTooltipUI : MonoBehaviour
{
    private GameObject toolTipUI;

    private TextMeshProUGUI zoneName, zoneType, zoneDesc;

    private Image chestImg;

    private RectTransform tooltipRect;
    private RectTransform parentRect;
    private Canvas canvas;

    private ZoneData currentZone;

    private Player player;

    [SerializeField] private float mouseOffset = 15f;

    private void Awake()
    {
        toolTipUI = transform.Find("TooltipUI").gameObject;
        tooltipRect = toolTipUI.GetComponent<RectTransform>();
        parentRect = tooltipRect.parent as RectTransform;
        canvas = GetComponentInParent<Canvas>().rootCanvas;
        zoneName = toolTipUI.transform.Find("ZoneName").GetComponent<TextMeshProUGUI>();
        zoneType = toolTipUI.transform.Find("ZoneType").GetComponent<TextMeshProUGUI>();
        zoneDesc = toolTipUI.transform.Find("ZoneDesc").GetComponent<TextMeshProUGUI>();
        chestImg = toolTipUI.transform.Find("ChestImg").GetComponent<Image>();

        toolTipUI.SetActive(false);
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    public void Init(Player player)
    {
        if (this.player != null)
            this.player.OnChestInventoryChanged -= UpdateChestIcon;

        this.player = player;

        this.player.OnChestInventoryChanged -= UpdateChestIcon;
        player.OnChestInventoryChanged += UpdateChestIcon;
    }

    private void UpdateTooltipPosition(RectTransform slotRect)
    {
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera;

        Vector3[] slotCorners = new Vector3[4];
        slotRect.GetWorldCorners(slotCorners);

        Vector2 bottomLeft = RectTransformUtility.WorldToScreenPoint(cam, slotCorners[0]);
        Vector2 topLeft = RectTransformUtility.WorldToScreenPoint(cam, slotCorners[1]);
        Vector2 bottomRight = RectTransformUtility.WorldToScreenPoint(cam, slotCorners[3]);

        float centerX = (bottomLeft.x + bottomRight.x) / 2f;
        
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

        bool showBelow = bottomLeft.y - tooltipHeight - offset >= 0;

        float targetY = showBelow
            ? bottomLeft.y - tooltipHeight / 2f - offset
            : topLeft.y + tooltipHeight / 2f + offset;

        targetY += 30f;
        
        float halfWidth = tooltipWidth / 2f;
        float halfHeight = tooltipHeight / 2f;

        centerX = Mathf.Clamp(centerX, halfWidth, Screen.width - halfWidth);
        targetY = Mathf.Clamp(targetY, halfHeight, Screen.height - halfHeight);

        tooltipRect.pivot = new Vector2(0.5f, 0.5f);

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


    public void ShowZoneTooltip(ZoneData zone, RectTransform slotRect)
    {
        if (zone == null)
        {
            HideTooltip();
            return;
        }

        currentZone = zone;

        toolTipUI.SetActive(true);

        UpdateTooltipPosition(slotRect);

        RefreshZoneText();
        UpdateChestIcon();
    }

    private void RefreshZoneText()
    {
        if (currentZone == null)
            return;

        ZoneType zoneTypeValue = ZoneVault.GetZoneType(currentZone);
        zoneName.text = ZoneVault.GetZoneName(currentZone);
        zoneType.text = ZoneVault.GetZoneType(zoneTypeValue);
        zoneDesc.text = ZoneVault.GetZoneDescription(zoneTypeValue);
    }

    private void OnLocaleChanged(Locale locale)
    {
        if (toolTipUI != null && toolTipUI.activeSelf && currentZone != null)
            RefreshZoneText();
    }

    private void UpdateChestIcon()
    {
        chestImg.gameObject.SetActive(
            currentZone != null && !currentZone.chestInventory.Empty()
        );
    }

    public void HideTooltip()
    {
        currentZone = null;
        toolTipUI.SetActive(false);
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

        if (player != null)
        {
            player.OnChestInventoryChanged -= UpdateChestIcon;
        }
    }
}
