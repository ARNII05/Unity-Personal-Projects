using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerPositionUI : MonoBehaviour
{
    Player player;

    [SerializeField]
    private TMP_Text playerCoordinates;

    [SerializeField]
    private Image zoneIcon;

    private ZoneData[,] map;

    private void Awake()
    {
        StartCoroutine(Initialize());
    }

    private IEnumerator Initialize()
    {
        yield return new WaitUntil(() =>
            MapManager.Instance != null &&
            MapManager.Instance.GetLocalPlayer() != null &&
            MapManager.Instance.HasCompleteMap(MapManager.Instance.map)
        );

        player = MapManager.Instance.GetLocalPlayer();
        map = MapManager.Instance.map;

        UnsubscribeEvents();

        player.NetworkMapPos.OnValueChanged += UpdatePanel;

        UpdatePanel(
            player.NetworkMapPos.Value,
            player.NetworkMapPos.Value
        );
    }

    private void UpdatePanel(Vector2Int previous, Vector2Int current)
    {
        playerCoordinates.SetText("{0}, {1}", current.x + 1, current.y + 1);

        zoneIcon.sprite = ZoneVault.GetZoneIcon(map[current.y, current.x]);

        Debug.Log($"Position panel sprite -> {zoneIcon.sprite.name}");
    }

    private void OnDestroy()
    {
        UnsubscribeEvents();
    }

    private void UnsubscribeEvents()
    {
        player.NetworkMapPos.OnValueChanged -= UpdatePanel;
    }
}
