using TMPro;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(UserName))]
public class MainMenuUI : MonoBehaviour
{
    [SerializeField] private GameObject infoPanel, joinGamePanel;
    [SerializeField] private OptionsUI optionsUI;

    [SerializeField] private AudioClip menuMusic;
    [SerializeField] private AudioClip menuAmbience;

    private ZoneGameControls controls;
    private UserName userNameUI;
    private CustomGame customGame;
    private TMP_Text infoText;
    
    public static string PendingMessage { get; set; }
    public static bool IsErrorMsg { get; set; }

    private const string errorColor = "#F31818";
    private const string infoColor = "#000000";

    private void Awake()
    {
        infoPanel.SetActive(false);
        joinGamePanel.SetActive(false);

        infoText = infoPanel.GetComponentInChildren<TMP_Text>();

        customGame = GameObject.Find("CustomGamePanel").GetComponent<CustomGame>();

        controls = new ZoneGameControls();
        controls.Gameplay.Enable();

        userNameUI = GetComponent<UserName>();
    }

    private void Start()
    {
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        if (!string.IsNullOrEmpty(PendingMessage))
        {
            infoPanel.SetActive(true);
            infoText.text = PendingMessage;
            infoText.color = IsErrorMsg ? HexToColor(errorColor) : HexToColor(infoColor);
            PendingMessage = string.Empty;

            OpenInfoPanel();
        }

        AudioManager.Instance.PlayMusic(menuMusic);
        AudioManager.Instance.PlaySFXSound(menuAmbience);
    }

    private void Update()
    {
        if (userNameUI.IsPanelActive && controls.Gameplay.Esc.WasPressedThisFrame())
        {
            userNameUI.HidePanel();
        }
        else if (joinGamePanel.activeSelf && controls.Gameplay.Esc.WasPressedThisFrame())
        {
            CloseJoinGamePanel();
        }
        else if (infoPanel.activeSelf && controls.Gameplay.Esc.WasPressedThisFrame())
        {
            CloseInfoPanel();
        }
        else if (customGame.PanelIsActive && controls.Gameplay.Esc.WasPressedThisFrame())
        {
            customGame.GoBack();
        }
        else if (optionsUI != null && optionsUI.IsOpen && controls.Gameplay.Esc.WasPressedThisFrame())
        {
            optionsUI.CloseOptions();
        }
    }

    public void OpenOptions()
    {
        if (optionsUI != null)
        {
            optionsUI.OpenOptions();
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

    public void OpenInfoPanel()
    {
        infoPanel.SetActive(true);
    }

    public void CloseInfoPanel()
    {
        infoPanel.SetActive(false);
    }

    public void OpenJoinGamePanel()
    {
        joinGamePanel.SetActive(true);
    }

    public void CloseJoinGamePanel()
    {
        joinGamePanel.SetActive(false);
    }

    private Color HexToColor(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color color);
        return color;
    }

    private void OnEnable()
    {
        controls?.Gameplay.Enable();
    }

    private void OnDisable()
    {
        controls?.Gameplay.Disable();
    }

    private void OnDestroy()
    {
        controls?.Dispose();
    }
}
