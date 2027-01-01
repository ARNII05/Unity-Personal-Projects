using System.Collections;
using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;

public class ProgressNotificationUI : NetworkBehaviour
{
    public static ProgressNotificationUI Instance { get; private set; }

    private bool bouquetNotificationShown;
    private bool bridgeNotificationShown;

    private Player player, otherPlayer;

    private GameObject progressionNotificationUI;

    private TMP_Text notiText;

    private readonly Queue<(string msg, float time)> notificationQueue = new();
    private Coroutine notificationCoroutine;
    private Coroutine waitForOtherPlayerCoroutine;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        progressionNotificationUI = transform.Find("ProgressionNotificationUI").gameObject;

        notiText = progressionNotificationUI.transform.Find("NotiText").GetComponent<TMP_Text>();

        progressionNotificationUI.SetActive(false);
    }

    public void Init(Player player)
    {
        if (!IsServer)
            return;

        UnsubscribeFromInventories();
        this.player = player;

        player.inventory.OnInventoryChanged += CheckProgressNotifications;

        waitForOtherPlayerCoroutine = StartCoroutine(WaitForOtherPlayer());
    }

    private IEnumerator WaitForOtherPlayer()
    {
        yield return new WaitUntil(() =>
        {
            if (MapManager.Instance == null)
                return false;

            otherPlayer = PlayerManager.Instance.GetOtherPlayer(player);

            return otherPlayer != null;
        });

        otherPlayer.inventory.OnInventoryChanged += CheckProgressNotifications;
        waitForOtherPlayerCoroutine = null;
    }

    public override void OnNetworkDespawn()
    {
        UnsubscribeFromInventories();
        base.OnNetworkDespawn();
    }

    private void UnsubscribeFromInventories()
    {
        if (waitForOtherPlayerCoroutine != null)
        {
            StopCoroutine(waitForOtherPlayerCoroutine);
            waitForOtherPlayerCoroutine = null;
        }

        if (player != null && player.inventory != null)
            player.inventory.OnInventoryChanged -= CheckProgressNotifications;

        if (otherPlayer != null && otherPlayer.inventory != null)
            otherPlayer.inventory.OnInventoryChanged -= CheckProgressNotifications;

        otherPlayer = null;
    }

    private void CheckProgressNotifications()
    {
        if (!bouquetNotificationShown && HasEnoughBouquets())
        {
            bouquetNotificationShown = true;
            ShowProgressNotificationRpc(ProgressNotification.BouquetsReady);
        }

        if (!bridgeNotificationShown && HasEnoughLogsForBridge())
        {
            bridgeNotificationShown = true;
            ShowProgressNotificationRpc(ProgressNotification.BridgeReady);
        }
    }

    private bool HasEnoughBouquets()
    {
        int necessaryBouquets = CraftingSystem.BouquetsToWin;

        int bouquets = player.inventory.GetCombinedAmount(
            otherPlayer.inventory,
            ItemType.Bouquet
        );

        int flowers = player.inventory.GetCombinedAmount(
            otherPlayer.inventory,
            ItemType.Flower
        );

        int totalBouquets = bouquets + flowers / CraftingSystem.flowersForBouquet;

        return totalBouquets >= necessaryBouquets;
    }

    private bool HasEnoughLogsForBridge()
    {
        int necessaryLogs = CraftingSystem.logsForBridge;

        int logs = player.inventory.GetCombinedAmount(
            otherPlayer.inventory,
            ItemType.Log
        );

        int branches = player.inventory.GetCombinedAmount(
            otherPlayer.inventory,
            ItemType.Branch
        );

        int totalBouquets = logs + branches / CraftingSystem.branchesForLog;

        return totalBouquets >= necessaryLogs;
    }

    [Rpc(SendTo.Everyone)]
    private void ShowProgressNotificationRpc(ProgressNotification progressNotification)
    {
        ShowProgressNotification(progressNotification);
        AudioManager.Instance.PlaySFXSound(GameSounds.GetSFXSound(SFXType.Notification), volume: 0.4f);
    }

    private void ShowProgressNotification(ProgressNotification progressNotification)
    {
        string text = progressNotification switch
        {
            ProgressNotification.BouquetsReady => GameLocalization.Get(
                LocalizationKeys.InventoryTable, LocalizationKeys.Inventory.BouquetsReady),
            _ => GameLocalization.Get(
                LocalizationKeys.InventoryTable, LocalizationKeys.Inventory.BridgeReady)
        };

        ShowNotificationMsg(text);
    }

    private void ShowNotificationMsg(string msg, float time = 4f)
    {
        notificationQueue.Enqueue((msg, time));

        notificationCoroutine ??= StartCoroutine(ProcessNotificationQueue());
    }

    private IEnumerator ProcessNotificationQueue()
    {
        while (notificationQueue.Count > 0)
        {
            var (msg, time) = notificationQueue.Dequeue();

            progressionNotificationUI.SetActive(true);
            notiText.text = msg;

            yield return new WaitForSeconds(time);

            progressionNotificationUI.SetActive(false);
            notiText.text = string.Empty;
        }

        notificationCoroutine = null;
    }

    private enum ProgressNotification
    {
        BouquetsReady,
        BridgeReady
    }
}
