using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class ForgottenCrossroadsMapUI : MonoBehaviour
{
    public static ForgottenCrossroadsMapUI Instance { get; private set; }

    private GameObject crossroadsMap;
    [SerializeField] private Sprite questionSprite, userSprite;
    
    private GameObject grid, zoneInfo, zoneZellPrefab, lockObj;

    private Image zoneImage;

    private Button tpButton;

    private TextMeshProUGUI zoneName, zoneDesc, chestState, tpCd, teleportButtonText;

    private ZoneData[,] map;

    private Player player;
    private MapManager subscribedMapManager;
    private Owl subscribedOwl;

    private Vector2Int zoneToTp;

    private GameObject selectedZone = null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        crossroadsMap = transform.Find("ForgottenCrossroadsUI").gameObject;

        grid = crossroadsMap.transform.Find("Grid").gameObject;
        
        zoneInfo = crossroadsMap.transform.Find("ZoneInfo").gameObject;
        zoneImage = zoneInfo.transform.Find("ZoneImage").GetComponent<Image>();
        zoneName = zoneInfo.transform.Find("ZoneName").GetComponent<TextMeshProUGUI>();
        zoneDesc = zoneInfo.transform.Find("ZoneDesc").GetComponent<TextMeshProUGUI>();
        chestState = zoneInfo.transform.Find("ChestState").GetComponent<TextMeshProUGUI>();
        tpCd = zoneInfo.transform.Find("ForgottenCrossroadsCd").GetComponent<TextMeshProUGUI>();
        tpButton = zoneInfo.transform.Find("TpButton").GetComponent<Button>();
        teleportButtonText = tpButton.transform.Find("CanvasGroup/Text").GetComponent<TextMeshProUGUI>();
        lockObj = tpButton.transform.Find("Lock").gameObject;
        RefreshTeleportButtonLabel();

        zoneZellPrefab = Resources.Load<GameObject>("Prefabs/Objects/ZoneZell");

        crossroadsMap.SetActive(false);
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    private void Update()
    {
        if (!crossroadsMap.activeSelf || !selectedZone)
            return;

        float remaining = player.GetForgottenCrossroadsTeleportRemainingTime();

        bool IsInSameZone = player.NetworkMapPos.Value == GetZonePosition(selectedZone.name);

        tpCd.text = (IsInSameZone, remaining > 0) switch
        {
            (true, _) => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Map.TeleportUnavailable),
            (false, true) => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Map.TeleportCooldown, Mathf.CeilToInt(remaining)),
            _ => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Map.TeleportAvailable)
        };

        tpCd.color = (IsInSameZone, remaining > 0) switch
        {
            (true, _) => new Color32(255, 0, 0, 255),
            (false, true) => new Color32(255, 0, 0, 255),
            _ => Color.green
        };

        if (remaining <= 0)
            UpdateTpButton();
    }

    private void UpdateTpButton()
    {
        Vector2Int zonePos = GetZonePosition(selectedZone.name);

        Vector2Int playerPos = player.NetworkMapPos.Value;

        InitTpButton(zonePos == playerPos,
            player.CanForgottenCrossroadsTeleport(),
            zonePos);
    }

    public void Init(Player player)
    {
        if (subscribedMapManager != null)
            subscribedMapManager.OnChestOpened -= UpdateZoneInfo;

        if (subscribedOwl != null)
            subscribedOwl.OnCurseStateChanged -= UpdateMap;

        map = MapManager.Instance.map;
        this.player = player;

        subscribedMapManager = MapManager.Instance;
        subscribedMapManager.OnChestOpened += UpdateZoneInfo;
        subscribedOwl = EnemyManager.Instance.Owl;
        subscribedOwl.OnCurseStateChanged += UpdateMap;

        InitMap();
    }

    public void OpenMap()
    {
        if (player == null || crossroadsMap.activeSelf)
            return;

        player.SetState(PlayerState.ForgottenCrossroadsMapUI);

        UpdateMap();
        SetZoneInfo(false);
        SetZoneIcons();

        crossroadsMap.SetActive(true);
    }

    public void CloseMap()
    {
        if (player == null || !crossroadsMap.activeSelf)
            return;

        player.SetState(PlayerState.Normal);

        crossroadsMap.SetActive(false);
    }

    public void UpdateZoneInfo(Vector2Int position)
    {
        if (!crossroadsMap.activeSelf || !selectedZone)
            return;

        Vector2Int zonePos = GetZonePosition(selectedZone.name);

        if (zonePos != position)
            return;

        chestState.text = GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Map.ChestOpen);
    }

    public void TpToZone()
    {
        if (!player.CanForgottenCrossroadsTeleport())
            return;

        CloseMap();
        player.StartForgottenCrossroadsTeleportCooldown();
        player.BeginForgottenCrossroadsTeleportServerRpc(zoneToTp);

        player.ReproduceSFXSoundClientRpc(SFXType.Teleport);

        UIManager.Instance.PlayZoneTransition(
            () =>
            {
                player.CompleteForgottenCrossroadsTeleportServerRpc();
            },
            player
        );
    }

    private void SetZoneInfo(bool parseName = true, string name = "")
    {
        Vector2Int zonePos = parseName ? GetZonePosition(name) : player.NetworkMapPos.Value;

        ZoneData zone = map[zonePos.y, zonePos.x];

        SwapBackGroundColor(zonePos);
        
        InitTpButton(zonePos == player.NetworkMapPos.Value,
            player.CanForgottenCrossroadsTeleport(),
            zonePos);

        zoneImage.sprite = ZoneVault.GetZoneIcon(map[zonePos.y, zonePos.x]);

        zoneName.text = $"{ZoneVault.GetZoneName(zone)} ({zonePos.x + 1}, {zonePos.y + 1})";

        zoneDesc.text = ZoneVault.GetZoneDescription(ZoneVault.GetZoneType(zone));
        chestState.text = zone.chestExists switch
        {
            false => GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Map.NoChest),
            _ => GameLocalization.Get(LocalizationKeys.UITable, zone.chestOpened
                ? LocalizationKeys.Map.ChestOpen
                : LocalizationKeys.Map.ChestUnopened)
        };
    }

    private void SwapBackGroundColor(Vector2Int zonePos)
    {
        GameObject zone = grid.transform.Find($"Zone_{zonePos.y}_{zonePos.x}").gameObject;

        if (selectedZone != null)
        {
            Image selectedZoneBackground = selectedZone.transform.Find("Background").GetComponent<Image>();
            
            Color color = selectedZoneBackground.color;
            color.a = 0f;
            selectedZoneBackground.color = color;
            selectedZone.transform.localScale = Vector3.one;
        }

        Image actualZoneImg = zone.transform.Find("Background").GetComponent<Image>();
        
        Color actualColor = actualZoneImg.color;
        actualColor.a = 0.45f;
        actualZoneImg.color = actualColor;
        
        zone.transform.localScale = Vector3.one * 1.3f;

        selectedZone = zone;
    }

    private void InitTpButton(bool isSameZoneAsPlayer, bool teleportAllowed, Vector2Int zonePos)
    {
        bool canInteract = teleportAllowed && !isSameZoneAsPlayer;

        lockObj.SetActive(!canInteract);
        tpButton.interactable = canInteract;

        CanvasGroup canvasGroup = tpButton.transform.Find("CanvasGroup").GetComponent<CanvasGroup>();

        canvasGroup.alpha = canInteract ? 1 : 0.4f;

        zoneToTp = canInteract ? zonePos : zoneToTp;
    }

    private void SetZoneIcons()
    {
        foreach (Transform child in grid.transform)
        {
            Vector2Int zonePos = GetZonePosition(child.name);
            child.Find("ZoneIcon").GetComponent<Image>().sprite = GetZoneIcon(zonePos);
        }
    }

    private Vector2Int GetZonePosition(string zoneName)
    {
        string[] parts = zoneName.Split("_");

        int y = int.Parse(parts[1]);
        int x = int.Parse(parts[2]);

        return new Vector2Int(x, y);
    }

    private Sprite GetZoneIcon(Vector2Int zonePos)
    {
        return player.NetworkMapPos.Value == zonePos ? userSprite : ZoneVault.GetZoneIcon(map[zonePos.y, zonePos.x]);
    }

    private void InitMap()
    {
        selectedZone = null;

        foreach (Transform child in grid.transform)
        {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        for (int y = map.GetLength(0) - 1; y >= 0; y--)
        {
            for (int x = 0; x < map.GetLength(1); x++)
            {
                GameObject actualZone =
                    Instantiate(zoneZellPrefab, grid.transform);

                Image zoneImg = actualZone.transform.Find("Background").GetComponent<Image>();

                Color color = zoneImg.color;
                color.a = 0f;

                zoneImg.color = color;

                Button actualZoneBtn = actualZone.GetComponent<Button>();

                actualZone.name = $"Zone_{y}_{x}";

                actualZoneBtn.onClick.AddListener(
                    () => SetZoneInfo(true, actualZone.name)
                );

                bool isRiver = ZoneVault.GetZoneType(map[y, x]) == ZoneType.HorizontalRiver ||
                    ZoneVault.GetZoneType(map[y, x]) == ZoneType.VerticalRiver;

                actualZone.SetActive(
                    player.discoveredZones.Contains(new Vector2Int(x, y)) &&
                    !isRiver);
            }
        }
    }

    private void UpdateMap()
    {
        bool playerIsCursed = EnemyManager.Instance.Owl
            .IsZoneCursed(player.NetworkMapPos.Value);

        Transform[] orderedTransforms = grid.transform
            .Cast<Transform>()
            .OrderByDescending(child => GetZonePosition(child.name).x)
            .ThenByDescending(child => GetZonePosition(child.name).y)
            .ToArray();

        for (int i = 0; i < orderedTransforms.Length; i++)
            orderedTransforms[i].SetSiblingIndex(i);

        foreach (Transform child in orderedTransforms)
        {
            Vector2Int zonePos = GetZonePosition(child.name);

            bool isRiver = ZoneVault.GetZoneType(map[zonePos.y, zonePos.x]) is
                ZoneType.HorizontalRiver or ZoneType.VerticalRiver;

            bool sameCurseSide = playerIsCursed ==
                EnemyManager.Instance.Owl.IsZoneCursed(zonePos);

            child.gameObject.SetActive(
                player.discoveredZones.Contains(zonePos) &&
                !isRiver &&
                sameCurseSide
            );
        }
    }

    private void RefreshTeleportButtonLabel()
    {
        if (teleportButtonText == null)
            return;

        teleportButtonText.text = GameLocalization.Get(
            LocalizationKeys.UITable,
            LocalizationKeys.Map.TeleportButton);
    }

    private void OnLocaleChanged(Locale locale)
    {
        RefreshTeleportButtonLabel();

        if (crossroadsMap != null && crossroadsMap.activeSelf && selectedZone != null)
            SetZoneInfo(true, selectedZone.name);
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;

        if (subscribedMapManager != null)
            subscribedMapManager.OnChestOpened -= UpdateZoneInfo;

        if (subscribedOwl != null)
            subscribedOwl.OnCurseStateChanged -= UpdateMap;
    }
}
