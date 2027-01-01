using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class MapUI : MonoBehaviour
{
    public static MapUI Instance { get; private set; }

    private GameObject mapUI;
    
    private GameObject mapZones, grid, chestObj;
    private TextMeshProUGUI p1Coordinates, p2Coordinates, p1Name, p2Name,
        grandmaHouseCoordinates, enemyCoordinates, enemyName, momHouseCoordinates;

    private Image enemyImg;

    private Player mapPlayer;
    private Player otherPlayer;
    private Owl subscribedOwl;

    private ZoneData[,] map;

    private ZoneTooltipUI zoneTooltipUI;

    private const string gardenerRolColor = "#356344";
    private const string builderRolColor = "#754327";

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        zoneTooltipUI = GameObject.Find("ZoneTooltipPanel").GetComponent<ZoneTooltipUI>();
    }

    private void Start()
    {
        mapUI = transform.Find("MapUI").gameObject;
        mapZones = mapUI.transform.Find("MapZones").gameObject;
        grid = mapUI.transform.Find("CoordinatesGrid").gameObject;
        
        p1Coordinates = mapUI.transform.Find("P1Info").Find("Coordinates").GetComponent<TextMeshProUGUI>();
        p2Coordinates = mapUI.transform.Find("P2Info").Find("Coordinates").GetComponent<TextMeshProUGUI>();

        p1Name = mapUI.transform.Find("P1Info").Find("PlayerName").GetComponent<TextMeshProUGUI>();
        p2Name = mapUI.transform.Find("P2Info").Find("PlayerName").GetComponent<TextMeshProUGUI>();

        grandmaHouseCoordinates = grid.transform.Find("GrandmaZell").Find("Coordinates").GetComponent<TextMeshProUGUI>();
        enemyCoordinates = grid.transform.Find("EnemyZell").Find("Coordinates").GetComponent<TextMeshProUGUI>();
        momHouseCoordinates = grid.transform.Find("MomZell").Find("Coordinates").GetComponent<TextMeshProUGUI>();
        enemyName = grid.transform.Find("EnemyZell").Find("Name").GetComponent<TextMeshProUGUI>();

        enemyImg = grid.transform.Find("EnemyZell").Find("Icon").GetComponent<Image>();
        chestObj = mapUI.transform.Find("ChestImg").gameObject;

        mapUI.SetActive(false);
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
    }

    public void Init(Player player)
    {
        UnsubscribeEvents();
        mapPlayer = player;
        otherPlayer = PlayerManager.Instance.GetOtherPlayer(player);
        zoneTooltipUI.Init(mapPlayer);

        mapPlayer.NetworkMapPos.OnValueChanged += OnPlayerPositionChanged;
        otherPlayer.NetworkMapPos.OnValueChanged += OnPlayerPositionChanged;

        mapPlayer.OnChestInventoryChanged += SetZoneChestIcon;
        otherPlayer.OnChestInventoryChanged += SetZoneChestIcon;

        StartCoroutine(WaitForMapReady());
        StartCoroutine(WaitForPlayerRols());
        StartCoroutine(WaitForEnemyType());
    }

    private IEnumerator WaitForEnemyType()
    {
        yield return new WaitUntil(() => MapManager.Instance.enemyType != EnemyType.None);

        EnemyType enemyType = MapManager.Instance.enemyType;

        RefreshEnemyName();
        enemyImg.sprite = enemyType == EnemyType.Wolf
            ? Resources.Load<Sprite>("Prefabs/ZoneIcons/WolfDen")
            : Resources.Load<Sprite>("Prefabs/ItemsImg/PurificationFragment");
    }

    private void RefreshEnemyName()
    {
        if (enemyName == null || MapManager.Instance == null ||
            MapManager.Instance.enemyType == EnemyType.None)
            return;

        enemyName.text = GameLocalization.Get(
            LocalizationKeys.UITable,
            MapManager.Instance.enemyType == EnemyType.Wolf
                ? LocalizationKeys.Map.EnemyWolf
                : LocalizationKeys.Map.EnemyFragment);
    }

    private void OnLocaleChanged(Locale locale)
    {
        RefreshEnemyName();
        RefreshPlayerNames();

        if (mapUI != null && mapUI.activeSelf)
            UpdateMap();
    }

    private void RefreshPlayerNames()
    {
        if (p1Name == null || p2Name == null ||
            mapPlayer == null || otherPlayer == null)
            return;

        p1Name.text = RoleSelectorUI.GetPlayerDisplayName(mapPlayer);
        p2Name.text = RoleSelectorUI.GetPlayerDisplayName(otherPlayer);
    }

    private IEnumerator WaitForMapReady()
    {
        yield return new WaitUntil(() =>
            MapManager.Instance != null &&
            MapManager.Instance.IsMapReady);

        if (subscribedOwl != EnemyManager.Instance.Owl)
        {
            if (subscribedOwl != null)
                subscribedOwl.OnCurseStateChanged -= UpdateMap;

            subscribedOwl = EnemyManager.Instance.Owl;
        }

        subscribedOwl.OnCurseStateChanged -= UpdateMap;
        subscribedOwl.OnCurseStateChanged += UpdateMap;

        map = MapManager.Instance.map;

        UpdateMap();
    }

    private IEnumerator WaitForPlayerRols()
    {
        yield return new WaitUntil(() =>
            mapPlayer != null &&
            otherPlayer != null &&
            mapPlayer.Role.Value != PlayerRole.None &&
            otherPlayer.Role.Value != PlayerRole.None
        );

        Color p1Color = mapPlayer.Role.Value == PlayerRole.Gardener
            ? HexToColor(gardenerRolColor)
            : HexToColor(builderRolColor);

        Color p2Color = otherPlayer.Role.Value == PlayerRole.Gardener
            ? HexToColor(gardenerRolColor)
            : HexToColor(builderRolColor);

        RefreshPlayerNames();

        p1Name.color = p1Color;
        p2Name.color = p2Color;

        p1Coordinates.color = p1Color;
        p2Coordinates.color = p2Color;
    }

    private Color HexToColor(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color color);
        return color;
    }

    public void ToggleMap()
    {
        if (mapUI.activeSelf)
            OnClose();
        else
            OnOpen();
    }

    private void OnOpen()
    {
        AudioManager.Instance.PlaySFXSound(GameSounds.GetSFXSound(SFXType.MapOpen), 0.25f);

        mapPlayer.SetState(PlayerState.UsingMap);

        mapUI.SetActive(true);

        // Refresh dynamic map labels when opening so they use the current locale.
        UpdateMap();

        StartCoroutine(HideTooltipNextFrame());
    }

    private IEnumerator HideTooltipNextFrame()
    {
        yield return null;

        HideZoneTooltip();
    }

    private void OnPlayerPositionChanged(
        Vector2Int oldPos,
        Vector2Int newPos)
    {
        UpdateMap();
    }

    private void OnClose()
    {
		mapPlayer.SetState(PlayerState.Normal);

        HideZoneTooltip();

        mapUI.SetActive(false);
    }

    public void UpdateMap()
    {
        if (mapPlayer == null ||
            MapManager.Instance == null ||
            !MapManager.Instance.IsMapReady ||
            MapManager.Instance.enemyType == EnemyType.None)
            return;

        SetZoneChestIcon();

        UpdateCoordinates();

        UpdateZoneIcons();
    }

    private void SetZoneChestIcon()
    {
        Vector2Int playerPos = mapPlayer.NetworkMapPos.Value;
        
        if (IsOutOfBounds(playerPos))
        {
            chestObj.SetActive(false);
            return;
        }

        ZoneData zone = map[playerPos.y, playerPos.x];

        chestObj.SetActive(!zone.chestInventory.Empty());
    }

    private void UpdateCoordinates()
    {
        Vector2Int playerPos = mapPlayer.NetworkMapPos.Value;
        Vector2Int otherPlayerPos = otherPlayer.NetworkMapPos.Value;
        Vector2Int grandmaHousePos = MapManager.Instance.grandmaPos;
        Vector2Int wolfDenPos = MapManager.Instance.wolfDenPos;

        Vector2Int startPos = MapManager.Instance.startPos;
        EnemyType enemyType = MapManager.Instance.enemyType;

        p1Coordinates.SetText("{0}, {1}", playerPos.x + 1, playerPos.y + 1);
        p2Coordinates.SetText("{0}, {1}", otherPlayerPos.x + 1, otherPlayerPos.y + 1);

        grandmaHouseCoordinates.SetText("{0}, {1}", grandmaHousePos.x + 1, grandmaHousePos.y + 1);
        enemyCoordinates.text = enemyType == EnemyType.Wolf
            ? $"{wolfDenPos.x + 1}, {wolfDenPos.y + 1}"
            : GetNearestFragment();

        momHouseCoordinates.SetText("{0}, {1}", startPos.x + 1, startPos.y + 1);
    }

    private string GetNearestFragment()
    {
        Vector2Int pos = mapPlayer.NetworkMapPos.Value;
        Vector2Int nearestDistance = new(-1, -1);
        
        int minDistance = int.MaxValue;

        foreach (ZoneData zone in map)
        {
            if (!zone.chestInventory.Has(ItemType.PurificationFragment))
                continue;

            int distance = GridUtils.ManhattanDistance(pos, zone.position);

            if (distance < minDistance)
            {
                minDistance = distance;
                nearestDistance = zone.position;
            }
        }

        return nearestDistance == new Vector2Int(-1, -1)
            ? GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Map.NoFragments)
            : $"{nearestDistance.x + 1}, {nearestDistance.y + 1}";
    }

    private void UpdateZoneIcons()
    {
        GameObject actualZone = mapZones.transform.Find("ActualZone").gameObject;
        GameObject northZone = mapZones.transform.Find("NorthZone").gameObject;
        GameObject southZone = mapZones.transform.Find("SouthZone").gameObject;
        GameObject eastZone = mapZones.transform.Find("EastZone").gameObject;
        GameObject westZone = mapZones.transform.Find("WestZone").gameObject;

        Vector2Int playerPos = mapPlayer.NetworkMapPos.Value;

        actualZone.GetComponent<Image>().sprite = ZoneVault.GetZoneIcon(map[playerPos.y, playerPos.x]);
        GetZoneIcon(new GameObject[] { northZone, southZone, eastZone, westZone });
        
        SetUnknownOverlayOnZone(new GameObject[] { northZone, southZone, eastZone, westZone });
    }

    private void SetUnknownOverlayOnZone(GameObject[] zones)
    {
        Vector2Int playerPos = mapPlayer.NetworkMapPos.Value;

        for (int i = 0; i < zones.Length; i++)
        {
            Vector2Int targetPos = GetTargetPos(DirectionUtils.CardinalDirections[i], playerPos);

            bool isUnknown = !IsOutOfBounds(targetPos) && !mapPlayer.discoveredZones.Contains(targetPos);

            zones[i].transform.Find("UnknownOverlay").gameObject.SetActive(isUnknown);
        }
    }

    private void GetZoneIcon(GameObject[] zones)
    {
        Vector2Int playerPos = mapPlayer.NetworkMapPos.Value;

        for (int i = 0; i < zones.Length; i++)
        {
            Vector2Int targetPos = GetTargetPos(DirectionUtils.CardinalDirections[i], playerPos);

            bool isValidZone = !IsOutOfBounds(targetPos);

            zones[i].GetComponent<Image>().sprite = isValidZone
                ? ZoneVault.GetZoneIcon(map[targetPos.y, targetPos.x])
                : Resources.Load<Sprite>("Prefabs/ZoneIcons/Cross");
        }
    }

    public void ShowZoneTooltip(Direction direction, RectTransform rectTransform)
    {
        Vector2Int playerPos = mapPlayer.NetworkMapPos.Value;

        Vector2Int targetPos = GetTargetPos(direction, playerPos);

        bool isOutOfBounds = IsOutOfBounds(targetPos);

        ZoneData zone = isOutOfBounds ? null : map[targetPos.y, targetPos.x];

        zoneTooltipUI.ShowZoneTooltip(zone, rectTransform);
    }

    private Vector2Int GetTargetPos(Direction direction, Vector2Int playerPos)
    {
        return playerPos + DirectionUtils.GetDirectionOffset(direction);
    }

    private bool IsOutOfBounds(Vector2Int pos)
    {
        return BoundsUtils.IsOutOfBounds(pos, map.GetLength(1), map.GetLength(0));
    }

    public void HideZoneTooltip()
    {
        zoneTooltipUI.HideTooltip();
    }

    private void UnsubscribeEvents()
    {
        if (mapPlayer != null)
        {
            mapPlayer.NetworkMapPos.OnValueChanged -= OnPlayerPositionChanged;
            mapPlayer.OnChestInventoryChanged -= SetZoneChestIcon;
        }

        if (otherPlayer != null)
        {
            otherPlayer.NetworkMapPos.OnValueChanged -= OnPlayerPositionChanged;
            otherPlayer.OnChestInventoryChanged -= SetZoneChestIcon;
        }

        if (subscribedOwl != null)
        {
            subscribedOwl.OnCurseStateChanged -= UpdateMap;
            subscribedOwl = null;
        }
    }

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
        UnsubscribeEvents();
        if (Instance == this)
            Instance = null;
    }
}
