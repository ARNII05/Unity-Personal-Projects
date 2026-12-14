using Unity.Netcode;
using UnityEngine;

public class PauseMenuUI : MonoBehaviour
{
    private GameObject pauseUI;

    private Player player;

    private PlayerState previousPlayerState;

    private OptionsUI optionsUI;

    private void Awake()
    {
        pauseUI = transform.GetChild(0).gameObject;
        pauseUI.SetActive(false);

        optionsUI = GameObject.Find("OptionsPanel").GetComponent<OptionsUI>();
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
        pauseUI.SetActive(true);
    }

    public void ResumeGame()
    {
        if (optionsUI.PanelIsActive)
        {
            optionsUI.Close();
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
