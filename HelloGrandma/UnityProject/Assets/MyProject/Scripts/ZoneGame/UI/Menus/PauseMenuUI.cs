using TMPro;
using Unity.Netcode;
using UnityEngine;

public class PauseMenuUI : MonoBehaviour
{
    [SerializeField]
    private GameObject confirmationPanel;

    [SerializeField]
    private TMP_Text confirmationPanelText;

    private GameObject pausePanel;
    private OptionsUI optionsUI;

    private Player player;
    private PlayerState previousPlayerState;

    private ConfirmationAction currentAction;

    private void Awake()
    {
        pausePanel = transform.GetChild(0).gameObject;
        optionsUI = FindFirstObjectByType<OptionsUI>();

        pausePanel.SetActive(false);
        confirmationPanel.SetActive(false);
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
            optionsUI.OpenOptions();

        pausePanel.SetActive(false);
    }

    public void ResumeGame()
    {
        if (optionsUI != null && optionsUI.IsOpen)
            optionsUI.CloseOptions();

        player.SetState(previousPlayerState);
        pausePanel.SetActive(false);
        confirmationPanel.SetActive(false);
    }

    public void ShowReturnToMenuConfirmation()
    {
        ShowConfirmation(ConfirmationAction.ReturnToMenu);
    }

    public void ShowExitGameConfirmation()
    {
        ShowConfirmation(ConfirmationAction.ExitGame);
    }

    private void ShowConfirmation(ConfirmationAction action)
    {
        currentAction = action;

        confirmationPanelText.text = action switch
        {
            ConfirmationAction.ExitGame => "¿Estás seguro de que quieres salir del juego?",
            _ => "¿Estás seguro de que quieres volver al menú principal?"
        };

        confirmationPanel.SetActive(true);
    }
    
    public void ConfirmAction()
    {
        switch (currentAction)
        {
            case ConfirmationAction.ReturnToMenu:
                ReturnToMainMenu();
                break;

            case ConfirmationAction.ExitGame:
                ApplicationQuit();
                break;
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

    public void ReturnToMainMenu()
    {
        PersistentNetworkManager.Instance.ReturnToMainMenu("", false);
    }

    public enum ConfirmationAction
    {
        ReturnToMenu,
        ExitGame
    }
}
