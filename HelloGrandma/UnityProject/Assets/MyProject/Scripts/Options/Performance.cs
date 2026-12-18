using System.Collections.Generic;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Performance : MonoBehaviour
{
    [SerializeField]
    private TMP_Dropdown fpsDropdown, pingDropdown;

    [SerializeField]
    private TMP_Text fpsText, pingText;

    [SerializeField]
    private Button applyBtn;

    private const string fpsKey = "FPS";
    private const string pingKey = "Ping";

    private int actualPingIndex, actualFpsIndex;

    private int savedPingIndex, savedFpsIndex;

    private float fpsTimer, pingTimer;

    private int frameCount;

    private const float FpsUpdateInterval = 0.5f;
    private const float PingUpdateInterval = 1f;

    private readonly HashSet<PerformanceSettings> changedSettings = new();

    private void Start()
    {
        InitFps();
        InitPing();
        UpdateSettings();
        ApplySettings();
    }

    private void Update()
    {
        if (actualFpsIndex == 0)
            UpdateFps();

        if (actualPingIndex == 0 && 
            pingText != null)
        {
            pingTimer += Time.unscaledDeltaTime;

            if (pingTimer >= PingUpdateInterval)
            {
                UpdatePing();
                pingTimer = 0f;
            }
        }
    }
    
    private void UpdateFps()
    {
        fpsTimer += Time.unscaledDeltaTime;
        frameCount++;

        if (fpsTimer >= FpsUpdateInterval)
        {
            float fps = frameCount / fpsTimer;

            fpsText.text = $"FPS: {Mathf.RoundToInt(fps)}";

            fpsTimer -= FpsUpdateInterval;
            frameCount = 0;
        }
    }

    private void UpdatePing()
    {
        if (pingText == null)
            return;

        NetworkManager networkManager = NetworkManager.Singleton;

        if (networkManager == null || !networkManager.IsListening)
        {
            pingText.text = "PING: —";
            return;
        }

        if (networkManager.IsHost)
        {
            pingText.text = "PING: HOST";
            return;
        }

        if (!networkManager.IsClient || !networkManager.IsConnectedClient)
        {
            pingText.text = "PING: —";
            return;
        }

        if (networkManager.NetworkConfig.NetworkTransport == null)
        {
            pingText.text = "PING: —";
            return;
        }

        ulong ping = networkManager.NetworkConfig.NetworkTransport
            .GetCurrentRtt(NetworkManager.ServerClientId);

        pingText.text = ping > 0
            ? $"PING: {ping} ms"
            : "PING: —";
    }

    private void InitFps()
    {
        fpsDropdown.ClearOptions();

        List<string> options = new()
        {
            "Activado",
            "Desactivado",
        };

        fpsDropdown.AddOptions(options);
    }

    private void InitPing()
    {
        pingDropdown.ClearOptions();

        List<string> options = new()
        {
            "Activado",
            "Desactivado",
        };

        pingDropdown.AddOptions(options);
    }

    private void UpdateSettings()
    {
        SelectFps(PlayerPrefs.GetInt(fpsKey, 1));
        SelectPing(PlayerPrefs.GetInt(pingKey, 0));

        savedFpsIndex = actualFpsIndex;
        savedPingIndex = actualPingIndex;

        UpdateChangedSettings();
        ApplyIndicators();
    }

    private void ApplyIndicators()
    {
        ApplySettings();

        if (actualPingIndex == 0 &&
            SceneManager.GetActiveScene().name != "MainMenu")
            UpdatePing();
    }

    private void UpdateChangedSettings()
    {
        changedSettings.Clear();

        if (actualFpsIndex != savedFpsIndex)
            changedSettings.Add(PerformanceSettings.Fps);

        if (savedPingIndex != actualPingIndex)
            changedSettings.Add(PerformanceSettings.Ping);

        applyBtn.interactable = changedSettings.Count > 0;
    }

    private void SelectFps(int index)
    {
        if (index < 0 || index >= fpsDropdown.options.Count)
            index = 1;

        fpsDropdown.SetValueWithoutNotify(index);
        fpsDropdown.RefreshShownValue();

        actualFpsIndex = index;
    }

    private void SelectPing(int index)
    {
        if (index < 0 || index >= pingDropdown.options.Count)
            index = 1;

        pingDropdown.SetValueWithoutNotify(index);
        pingDropdown.RefreshShownValue();

        actualPingIndex = index;
    }

    public void ChangePingStatus(int index)
    {
        if (index < 0 || index >= pingDropdown.options.Count)
            return;

        actualPingIndex = index;
        UpdateChangedSettings();
    }

    public void ChangeFpsStatus(int index)
    {
        if (index < 0 || index >= fpsDropdown.options.Count)
            return;

        actualFpsIndex = index;
        UpdateChangedSettings();
    }

    public void ApplyConfiguration()
    {
        if (changedSettings.Count == 0)
            return;

        PlayerPrefs.SetInt(fpsKey, actualFpsIndex);
        PlayerPrefs.SetInt(pingKey, actualPingIndex);
        PlayerPrefs.Save();

        savedFpsIndex = actualFpsIndex;
        savedPingIndex = actualPingIndex;

        UpdateChangedSettings();
        ApplySettings();
    }

    private void ApplySettings()
    {
        fpsText.gameObject.SetActive(actualFpsIndex == 0);

        if (pingText != null)
            pingText.gameObject.SetActive(actualPingIndex == 0);

        fpsTimer = 0f;
        pingTimer = 0f;
        frameCount = 0;
    }

    private enum PerformanceSettings
    {
        Fps,
        Ping
    }
}
