using TMPro;
using Unity.Netcode;
using UnityEngine;

public class EndgameUI : NetworkBehaviour
{
    public static EndgameUI Instance { get; private set; }

    private GameObject endgameUI, objectsPanel, statsGrid;

    private TMP_Text gardenerName, builderName, timeUsed;

    public bool IsOpen => endgameUI != null && endgameUI.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;

        endgameUI = transform.Find("EndgameUI").gameObject;
        objectsPanel = endgameUI.transform.Find("ObjectsPanel").gameObject;
        statsGrid = objectsPanel.transform.Find("StatsGrid").gameObject;

        gardenerName = objectsPanel.transform.Find("GardenerZell").Find("PlayerName").GetComponent<TMP_Text>();
        builderName = objectsPanel.transform.Find("BuilderZell").Find("PlayerName").GetComponent<TMP_Text>();
        timeUsed = objectsPanel.transform.Find("TimeUsed").GetComponent<TMP_Text>();

        endgameUI.SetActive(false);
    }

    public void ShowStats(int[] gardenerData, int[] builderData, float gameTime)
    {
        endgameUI.SetActive(true);

        Player player = PlayerManager.Instance.ServerPlayer;
        Player player2 = PlayerManager.Instance.ClientPlayer;

        Player gardenerPlayer = player.Role.Value == PlayerRole.Gardener
            ? player
            : player2;
        Player builderPlayer = player.Role.Value == PlayerRole.Builder
            ? player
            : player2;

        gardenerName.text = RoleSelectorUI.GetPlayerDisplayName(gardenerPlayer);
        builderName.text = RoleSelectorUI.GetPlayerDisplayName(builderPlayer);

        int minutes = Mathf.FloorToInt(gameTime / 60f);
        int seconds = Mathf.FloorToInt(gameTime % 60f);

        timeUsed.SetText("{0:00}:{1:00}", minutes, seconds);

        for (int i = 0; i < gardenerData.Length &&
                i < builderData.Length &&
                i < statsGrid.transform.childCount; i++)
        { 
            GameObject zell = statsGrid.transform.GetChild(i).gameObject;
            TMP_Text gardenerText = zell.transform.Find("GardenerText").GetComponent<TMP_Text>();
            TMP_Text builderText = zell.transform.Find("BuilderText").GetComponent<TMP_Text>();

            gardenerText.SetText("{0}", gardenerData[i]);
            builderText.SetText("{0}", builderData[i]);
        }
    }
    
    public void ApplicationQuit()
    {
        if (NetworkManager.Singleton != null &&
            NetworkManager.Singleton.IsListening)
        {
            NetworkManager.Singleton.Shutdown();
        }

        Application.Quit();
    }

    public void GoToMenu()
    {
        RequestReturnToMenuRpc();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    private void RequestReturnToMenuRpc()
    {
        ShowWinPanelInMenuClientRpc();
    }

    [Rpc(SendTo.Everyone)]
    private void ShowWinPanelInMenuClientRpc()
    {
        string winMessage =
            GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Endgame.Congratulations) +
            "\n\n" +
            GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Endgame.Completed) +
            "\n\n" +
            GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.Endgame.Thanks);

        PersistentNetworkManager.Instance.ReturnToMainMenu(winMessage, isErrorMsg: false);
    }
}
