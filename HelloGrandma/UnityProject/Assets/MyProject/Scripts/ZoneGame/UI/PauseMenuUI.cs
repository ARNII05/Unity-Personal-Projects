using Unity.Netcode;
using UnityEngine;

public class PauseMenuUI : MonoBehaviour
{
    private GameObject pauseUI;

    private Player player;

    private PlayerState previousPlayerState;

    private ControlsUI controlsUI;

    private void Awake()
    {
        pauseUI = transform.GetChild(0).gameObject;
        pauseUI.SetActive(false);

        controlsUI = GameObject.Find("ControlsPanel").GetComponent<ControlsUI>();
    }

    public void InitPlayer(Player player)
    {
        this.player = player;
    }

    public void ShowPauseMenu()
    {
        Debug.Log($"Pause requested with LocalState: {player.LocalState}");

        if (EndgameUI.Instance != null && EndgameUI.Instance.IsOpen)
            return;

        if (player.LocalState is
            PlayerState.CaughtByWolf or PlayerState.Transitioning
            or PlayerState.Endgame)
            return;

        previousPlayerState = player.LocalState;

        player.SetState(PlayerState.PauseMenu);
        pauseUI.SetActive(true);
    }

    public void ResumeGame()
    {
        if (controlsUI.PanelIsActive)
        {
            controlsUI.ClosePanel();
            return;
        }

        player.SetState(previousPlayerState);
        pauseUI.SetActive(false);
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

    public void ReturnToMainMenu()
    {
        PersistentNetworkManager.Instance.ReturnToMainMenu("", false);
    }
}
