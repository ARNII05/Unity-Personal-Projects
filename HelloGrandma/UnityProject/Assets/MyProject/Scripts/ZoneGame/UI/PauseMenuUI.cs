using Unity.Netcode;
using UnityEngine;

public class PauseMenuUI : MonoBehaviour
{
    private GameObject pausePanel;
    private OptionsUI optionsUI;

    private Player player;
    private PlayerState previousPlayerState;

    private void Awake()
    {
        pausePanel = transform.GetChild(0).gameObject;
        optionsUI = FindFirstObjectByType<OptionsUI>();

        pausePanel.SetActive(false);
    }

    public void InitPlayer(Player player)
    {
        this.player = player;
    }

    public void ShowPauseMenu()
    {
        if (EndgameUI.Instance != null && EndgameUI.Instance.IsOpen)
            return;

        if (player.LocalState is
            PlayerState.CaughtByWolf or PlayerState.Transitioning
            or PlayerState.Endgame)
            return;

        previousPlayerState = player.LocalState;
        player.SetState(PlayerState.PauseMenu);
        pausePanel.SetActive(true);
    }

    public void OpenOptions()
    {
        if (optionsUI != null)
        {
            optionsUI.OpenOptions();
        }
    }

    public void ResumeGame()
    {
        if (optionsUI != null && optionsUI.IsOpen)
        {
            optionsUI.CloseOptions();
            return;
        }

        player.SetState(previousPlayerState);
        pausePanel.SetActive(false);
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
