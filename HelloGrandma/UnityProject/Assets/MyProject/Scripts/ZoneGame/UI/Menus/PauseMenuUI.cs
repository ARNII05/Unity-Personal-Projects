using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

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
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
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

        RefreshConfirmationText();

        confirmationPanel.SetActive(true);
    }
    
    private void OnLocaleChanged(Locale locale)
    {
        if (confirmationPanel.activeSelf)
            RefreshConfirmationText();
    }

    private void RefreshConfirmationText()
    {
        confirmationPanelText.text = currentAction switch
        {
            ConfirmationAction.ExitGame => GameLocalization.Get(
                LocalizationKeys.UITable, LocalizationKeys.Pause.ConfirmExit),
            _ => GameLocalization.Get(
                LocalizationKeys.UITable, LocalizationKeys.Pause.ConfirmMenu)
        };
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

    private void OnDestroy()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    public enum ConfirmationAction
    {
        ReturnToMenu,
        ExitGame
    }
}
