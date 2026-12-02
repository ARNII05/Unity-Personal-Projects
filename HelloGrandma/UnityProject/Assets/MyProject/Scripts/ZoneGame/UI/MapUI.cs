using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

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
    }

    public void Init(Player player)
    {
        mapPlayer = player;
        otherPlayer = MapManager.Instance.GetOtherPlayer(player);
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

        EnemyType enemyType = MapManager.instance.enemyType;

        enemyName.text = enemyType == EnemyType.Wolf ? "Lobo" : "Fragmento cercano";
        enemyImg.sprite = enemyType == EnemyType.Wolf
            ? Resources.Load<Sprite>("Prefabs/ZoneIcons/WolfDen")
            : Resources.Load<Sprite>("Prefabs/ItemsImg/PurificationFragment");
    }

    private IEnumerator WaitForMapReady()
    {
        yield return new WaitUntil(() =>
            MapManager.instance != null &&
            MapManager.Instance.IsMapReady);

        MapManager.instance.owl.OnCurseStateChanged += UpdateMap;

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

        p1Name.text = mapPlayer.name;
        p2Name.text = otherPlayer.name;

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
        AudioManager.Instance.PlaySFXSound(GameSounds.GetSFXSound(SFXType.MapOpen));

        mapPlayer.SetState(PlayerState.UsingMap);

        mapUI.SetActive(true);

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
            MapManager.instance.enemyType == EnemyType.None)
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
        EnemyType enemyType = MapManager.instance.enemyType;

        p1Coordinates.text = $"Y: {playerPos.y + 1} X: {playerPos.x + 1}";
        p2Coordinates.text = $"Y: {otherPlayerPos.y + 1} X: {otherPlayerPos.x + 1}";

        grandmaHouseCoordinates.text = $"Y: {grandmaHousePos.y + 1} X: {grandmaHousePos.x + 1}";
        enemyCoordinates.text = enemyType == EnemyType.Wolf
            ? $"Y: {wolfDenPos.y + 1} X: {wolfDenPos.x + 1}"
            : GetNearestFragment();
        momHouseCoordinates.text = $"Y: {startPos.y + 1} X: {startPos.x + 1}";
    }

    private string GetNearestFragment()
    {
        Vector2Int pos = mapPlayer.NetworkMapPos.Value;
        Vector2Int nearestDistance = new(-1, -1);
        
        int minDistance = int.MaxValue;

        for (int y = 0; y < map.GetLength(0); y++)
        {
            for (int x = 0; x < map.GetLength(1); x++)
            {
                ZoneData zone = map[y, x];

                if (zone.chestInventory.GetAmount(ItemType.PurificationFragment) <= 0)
                    continue;

                int distance = Mathf.Abs(pos.y - y) + Mathf.Abs(pos.x - x);

                if (distance < minDistance)
                {
                    minDistance = distance;
                    nearestDistance = new(x, y);
                }
            }
        }

        return nearestDistance == new Vector2Int(-1, -1)
            ? "Sin fragmentos"
            : $"Y: {nearestDistance.y + 1} X: {nearestDistance.x + 1}";
    }

    private void UpdateZoneIcons()
    {
        GameObject actualZone = mapZones.transform.Find("ActualZone").gameObject;
        GameObject northZone = mapZones.transform.Find("NorthZone").gameObject;
        GameObject southZone = mapZones.transform.Find("SouthZone").gameObject;
        GameObject eastZone = mapZones.transform.Find("EastZone").gameObject;
        GameObject westZone = mapZones.transform.Find("WestZone").gameObject;

        Vector2Int playerPos = mapPlayer.NetworkMapPos.Value;

        actualZone.GetComponent<Image>().sprite = map[playerPos.y, playerPos.x].icon;
        GetZoneIcon(new GameObject[] { northZone, southZone, eastZone, westZone });
        
        SetUnknownOverlayOnZone(new GameObject[] { northZone, southZone, eastZone, westZone });
    }

    private void SetUnknownOverlayOnZone(GameObject[] zones)
    {
        Direction[] directions = { Direction.North, Direction.South, Direction.East, Direction.West };

        Vector2Int playerPos = mapPlayer.NetworkMapPos.Value;

        for (int i = 0; i < zones.Length; i++)
        {
            Vector2Int targetPos = GetTargetPos(directions[i], playerPos);

            bool isUnknown = !IsOutOfBounds(targetPos) && !mapPlayer.discoveredZones.Contains(targetPos);

            zones[i].transform.Find("UnknownOverlay").gameObject.SetActive(isUnknown);
        }
    }

    private void GetZoneIcon(GameObject[] zones)
    {
        Direction[] directions = { Direction.North, Direction.South, Direction.East, Direction.West };

        Vector2Int playerPos = mapPlayer.NetworkMapPos.Value;

        for (int i = 0; i < zones.Length; i++)
        {
            Vector2Int targetPos = GetTargetPos(directions[i], playerPos);

            bool isValidZone = !IsOutOfBounds(targetPos);

            zones[i].GetComponent<Image>().sprite = isValidZone
                ? map[targetPos.y, targetPos.x].icon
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
        return direction switch
        {
            Direction.North => playerPos + Vector2Int.up,
            Direction.South => playerPos + Vector2Int.down,
            Direction.East => playerPos + Vector2Int.right,
            Direction.West => playerPos + Vector2Int.left,
            _ => playerPos
        };
    }

    private bool IsOutOfBounds(Vector2Int pos)
    {
        return pos.x < 0 || pos.x >= map.GetLength(1) ||
            pos.y < 0 || pos.y >= map.GetLength(0);
    }

    public void HideZoneTooltip()
    {
        zoneTooltipUI.HideTooltip();
    }
}