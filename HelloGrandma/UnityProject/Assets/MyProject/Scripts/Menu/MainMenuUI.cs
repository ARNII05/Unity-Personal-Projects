using TMPro;
using Unity.Netcode;
using UnityEngine;

[RequireComponent(typeof(UserName))]
public class MainMenuUI : MonoBehaviour
{
    [SerializeField] private GameObject infoPanel, joinGamePanel;

    private ZoneGameControls controls;

    private ControlsUI controlsUI;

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

        controlsUI = GameObject.Find("ControlsPanel").GetComponent<ControlsUI>();

        customGame = GameObject.Find("CustomGamePanel").GetComponent<CustomGame>();

        controls = new ZoneGameControls();

        controls.Gameplay.Enable();

        userNameUI = GetComponent<UserName>();
    }

    private void Update()
    {
        if (controlsUI.PanelIsActive && controls.Gameplay.Esc.WasPressedThisFrame())
            controlsUI.ClosePanel();

        else if (userNameUI.IsPanelActive && controls.Gameplay.Esc.WasPressedThisFrame())
            userNameUI.HidePanel();

        else if (joinGamePanel.activeSelf && controls.Gameplay.Esc.WasPressedThisFrame())
            CloseJoinGamePanel();

        else if (infoPanel.activeSelf && controls.Gameplay.Esc.WasPressedThisFrame())
            CloseInfoPanel();

        else if (customGame.PanelIsActive && controls.Gameplay.Esc.WasPressedThisFrame())
            customGame.GoBack();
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