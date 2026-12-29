
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

public class GrandmaUI : NetworkBehaviour
{
    public static GrandmaUI Instance { get; private set; }

    [SerializeField] private GameObject grandmaPanel;

    private TextMeshProUGUI requirement1;
    private TextMeshProUGUI requirement2;

    private Button acceptBtn;
    private GameObject denyTextObj;

    private Player player;
    private Player otherPlayer;

    private int bouquetCount = 0, playersAtGrandma;

    private bool initialized, uiReady;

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
        grandmaPanel.SetActive(false);

        acceptBtn = grandmaPanel.transform.Find("Note")
            .Find("AcceptBtn").GetComponent<Button>();

        denyTextObj = acceptBtn.transform.GetChild(0).gameObject;
        denyTextObj.SetActive(false);

        requirement1 = grandmaPanel.transform.Find("Note")
            .Find("Requirement1").GetComponentInChildren<TextMeshProUGUI>();

        requirement2 = grandmaPanel.transform.Find("Note")
            .Find("Requirement2").GetComponentInChildren<TextMeshProUGUI>();

        uiReady = true;

        UpdateGrandmaPanel();
    }

    public void Init(Player player)
    {
        if (initialized)
            return;

        this.player = player;
        otherPlayer = PlayerManager.Instance.GetOtherPlayer(player);

        initialized = true;

        if (IsServer)
        {
            player.inventory.OnInventoryChanged += UpdateBouquetCount;
            otherPlayer.inventory.OnInventoryChanged += UpdateBouquetCount;

            player.NetworkMapPos.OnValueChanged += OnPlayerPositionChanged;
            otherPlayer.NetworkMapPos.OnValueChanged += OnPlayerPositionChanged;

            UpdateBouquetCount();
        }
    }

    private void OnPlayerPositionChanged(Vector2Int oldPos, Vector2Int newPos)
    {
        if (!IsServer)
            return;

        UpdateBouquetCount();
    }

    private void UpdateBouquetCount()
    {
        if (!IsServer || !initialized)
            return;

        bouquetCount = player.inventory.GetCombinedAmount(
            otherPlayer.inventory,
            ItemType.Bouquet
        );

        ZoneData[,] map = MapManager.Instance.map;

        Vector2Int playerPos = player.NetworkMapPos.Value;
        Vector2Int otherPlayerPos = otherPlayer.NetworkMapPos.Value;

        playersAtGrandma = 0;

        if (ZoneVault.GetZoneType(map[playerPos.y, playerPos.x]) == ZoneType.GrandmaHouse)
            playersAtGrandma++;

        if (ZoneVault.GetZoneType(map[otherPlayerPos.y, otherPlayerPos.x]) == ZoneType.GrandmaHouse)
            playersAtGrandma++;

        UpdateBouquetCountClientRpc(bouquetCount, playersAtGrandma);
    }

    [Rpc(SendTo.Everyone)]
    private void UpdateBouquetCountClientRpc(
        int newBouquetCount,
        int newPlayersAtGrandma)
    {
        bouquetCount = newBouquetCount;
        playersAtGrandma = newPlayersAtGrandma;

        UpdateGrandmaPanel();
    }

    private void UpdateGrandmaPanel()
    {
        if (!uiReady || !initialized)
            return;

        int bouquetsToWin = CraftingSystem.BouquetsToWin;

        bool canWin =
            bouquetCount >= bouquetsToWin &&
            playersAtGrandma == 2;

        requirement1.SetText(" -> {0} / {1}", bouquetCount, bouquetsToWin);
        requirement2.SetText(" -> {0} / {1}", playersAtGrandma, bouquetsToWin);

        denyTextObj.SetActive(!canWin);
        acceptBtn.interactable = canWin;
    }

    public void OpenPanel()
    {
        player.SetState(PlayerState.GrandmaDialogueInteraction);

        grandmaPanel.SetActive(true);

        UpdateGrandmaPanel();
    }

    public void EndGame()
    {
        ShowEndGamePanelServerRpc();
    }

    public void CloseUI()
    {
        player.SetState(PlayerState.Normal);

        grandmaPanel.SetActive(false);
    }

    private bool CanWin(int totalBouquets, int bouquetsToWin)
    {
        return totalBouquets >= bouquetsToWin
            && player.NetworkMapPos.Value == otherPlayer.NetworkMapPos.Value;
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void ShowEndGamePanelServerRpc(RpcParams rpcParams = default)
    {
        if (GameManager.Instance.gameEnded)
            return;

        ulong senderId = rpcParams.Receive.SenderClientId;

        if (senderId != player.OwnerClientId &&
            senderId != otherPlayer.OwnerClientId)
            return;

        int totalBouquets = player.inventory.GetCombinedAmount(
            otherPlayer.inventory,
            ItemType.Bouquet
        );

        ZoneData[,] map = MapManager.Instance.map;
        Vector2Int playerPos = player.NetworkMapPos.Value;
        Vector2Int otherPlayerPos = otherPlayer.NetworkMapPos.Value;

        if (ZoneVault.GetZoneType(map[playerPos.y, playerPos.x]) != ZoneType.GrandmaHouse
            || ZoneVault.GetZoneType(map[otherPlayerPos.y, otherPlayerPos.x]) != ZoneType.GrandmaHouse)
            return;

        if (!CanWin(totalBouquets, CraftingSystem.BouquetsToWin))
            return;

        player.State.Value = PlayerState.Endgame;
        otherPlayer.State.Value = PlayerState.Endgame;

        GameManager.Instance.gameEnded = true;

        EnemyManager.Instance.Wolf.SetReadyToMove(false);

        PlayerStatsData gardenerData = player.Role.Value == PlayerRole.Gardener
            ? player.Stats.GetStatsData()
            : otherPlayer.Stats.GetStatsData();
        
        PlayerStatsData builderData = player.Role.Value == PlayerRole.Builder
            ? player.Stats.GetStatsData()
            : otherPlayer.Stats.GetStatsData();

        ShowEngamePanelRpc(gardenerData.GetStatValues(),
            builderData.GetStatValues(), GameManager.Instance.gameTime);
    }

    [Rpc(SendTo.Everyone)]
    private void ShowEngamePanelRpc(int[] gardenerData, int[] builderData, float gameTime)
    {
        Player localPlayer = PlayerManager.Instance.GetLocalPlayer();

        if (localPlayer != null)
            localPlayer.SetLocalState(PlayerState.Endgame);

        AudioManager.Instance.StopMusic();
        AudioManager.Instance.PlaySFXSound(GameSounds.GetSFXSound(SFXType.Victory));
        
        EndgameUI.Instance.ShowStats(gardenerData,
            builderData, gameTime);
    }

    public override void OnNetworkDespawn()
    {
        if (IsServer && initialized)
        {
            player.inventory.OnInventoryChanged -= UpdateBouquetCount;
            otherPlayer.inventory.OnInventoryChanged -= UpdateBouquetCount;

            player.NetworkMapPos.OnValueChanged -= OnPlayerPositionChanged;
            otherPlayer.NetworkMapPos.OnValueChanged -= OnPlayerPositionChanged;
        }

        if (Instance == this)
            Instance = null;

        base.OnNetworkDespawn();
    }
}
