
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public class VideoSettings : MonoBehaviour
{
    private static readonly WaitForSecondsRealtime _waitForSecondsRealtime = new(1f);

    [SerializeField]
    private TMP_Dropdown resolutionDropdown, modeDropdown, vSyncDropdown, fpsDropdown;

    [SerializeField]
    private GameObject confirmVideoChangesUI;

    [SerializeField]
    private TMP_Text confirmPanelSecondsLeftText, resolutionText;

    [SerializeField]
    private Button applyButton;

    private Resolution[] availableResolutions;

    private readonly int[] fpsOptions = { 30, 60, 90, 120, 144, -1 };

    private const string ResolutionWidthKey = "ResolutionWidth";
    private const string ResolutionHeightKey = "ResolutionHeight";
    private const string ScreenModeKey = "ScreenMode";
    private const string VsyncKey = "Vsync";
    private const string FpsKey = "TargetFPS";

    private int actualResolutionIndex, actualScreenIndex;
    private int actualVsyncIndex, actualFpsIndex;

    private int savedResolutionIndex, savedScreenIndex;
    private int savedVsyncIndex, savedFpsIndex;

    private const int confirmPanelTime = 15;

    private Coroutine confirmSettingCoroutine;
    private bool optionsInitialized;

    private readonly HashSet<VideoSetting> changedSettings = new();

    private void Awake()
    {
        confirmVideoChangesUI.SetActive(false);
        applyButton.interactable = false;
    }

    private void Start()
    {
        InitResolutions();
        InitScreenTypes();
        InitVsync();
        InitFPS();

        LoadVideoSettings();
        optionsInitialized = true;
    }

    private void OnEnable()
    {
        LocalizationSettings.SelectedLocaleChanged += OnLocaleChanged;
        if (optionsInitialized) RefreshOptionLabels();
    }

    private void OnDisable()
    {
        LocalizationSettings.SelectedLocaleChanged -= OnLocaleChanged;
    }

    private void OnLocaleChanged(Locale locale)
    {
        if (optionsInitialized) RefreshOptionLabels();
    }

    private void RefreshOptionLabels()
    {
        InitScreenTypes();
        InitVsync();
        InitFPS();
        modeDropdown.SetValueWithoutNotify(actualScreenIndex);
        vSyncDropdown.SetValueWithoutNotify(actualVsyncIndex);
        fpsDropdown.SetValueWithoutNotify(actualFpsIndex);
        modeDropdown.RefreshShownValue();
        vSyncDropdown.RefreshShownValue();
        fpsDropdown.RefreshShownValue();
    }

    private void InitResolutions()
    {
        availableResolutions = Screen.resolutions
            .Where(resolution => !(resolution.width == 1280 && resolution.height == 720))
            .GroupBy(resolution => new { resolution.width, resolution.height })
            .Select(group => group
                .OrderByDescending(resolution => resolution.refreshRateRatio.value)
                .First())
            .OrderByDescending(resolution => resolution.width)
            .ThenByDescending(resolution => resolution.height)
            .ToArray();

        resolutionDropdown.ClearOptions();

        List<string> options = new();

        foreach (Resolution resolution in availableResolutions)
        {
            string option = $"{resolution.width} x {resolution.height} " +
                $"({Mathf.RoundToInt((float)resolution.refreshRateRatio.value)} Hz)";

            options.Add(option);
        }

        resolutionDropdown.AddOptions(options);
    }

    private void InitScreenTypes()
    {
        modeDropdown.ClearOptions();

        List<string> options = new()
        {
            GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.UI.VideoFullscreen),
            GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.UI.VideoBorderless),
            GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.UI.VideoWindowed),
        };

        modeDropdown.AddOptions(options);
    }

    private void InitVsync()
    {
        vSyncDropdown.ClearOptions();

        List<string> options = new()
        {
            GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.UI.CommonDisabled),
            GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.UI.VideoVsyncEvery),
            GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.UI.VideoVsyncHalf),
        };

        vSyncDropdown.AddOptions(options);
    }

    private void InitFPS()
    {
        fpsDropdown.ClearOptions();

        List<string> options = new()
        {
            "30 FPS",
            "60 FPS",
            "90 FPS",
            "120 FPS",
            "144 FPS",
            GameLocalization.Get(LocalizationKeys.UITable, LocalizationKeys.UI.VideoUnlimited)
        };

        fpsDropdown.AddOptions(options);
    }

    private void LoadVideoSettings()
    {
        int width = PlayerPrefs.GetInt(
            ResolutionWidthKey,
            Screen.currentResolution.width
        );

        int height = PlayerPrefs.GetInt(
            ResolutionHeightKey,
            Screen.currentResolution.height
        );

        SelectResolution(width, height);
        SelectScreenMode(PlayerPrefs.GetInt(ScreenModeKey, 1));
        SelectVsync(PlayerPrefs.GetInt(VsyncKey, 1));
        SelectFPS(PlayerPrefs.GetInt(FpsKey, 1));

        Resolution resolution = availableResolutions[actualResolutionIndex];
        FullScreenMode screenMode = GetScreenMode(actualScreenIndex);

        if (Screen.width != resolution.width ||
            Screen.height != resolution.height ||
            Screen.fullScreenMode != screenMode)
        {
            Screen.SetResolution(
                resolution.width,
                resolution.height,
                screenMode,
                resolution.refreshRateRatio
            );
        }

        savedResolutionIndex = actualResolutionIndex;
        savedScreenIndex = actualScreenIndex;
        savedVsyncIndex = actualVsyncIndex;
        savedFpsIndex = actualFpsIndex;

        UpdateChangedSettings();
    }

    private void SelectVsync(int index)
    {
        if (index < 0 || index >= vSyncDropdown.options.Count)
            index = 1;

        vSyncDropdown.SetValueWithoutNotify(index);
        vSyncDropdown.RefreshShownValue();

        actualVsyncIndex = index;

        QualitySettings.vSyncCount = index;
    }

    private void SelectFPS(int index)
    {
        if (index < 0 || index >= fpsOptions.Length)
            index = 1;

        fpsDropdown.SetValueWithoutNotify(index);
        fpsDropdown.RefreshShownValue();

        actualFpsIndex = index;

        Application.targetFrameRate = fpsOptions[index];
    }

    private void SelectResolution(int width, int height)
    {
        int index = availableResolutions.ToList().FindIndex(
            resolution =>
                resolution.width == width &&
                resolution.height == height
        );

        if (index < 0)
        {
            index = availableResolutions.ToList().FindIndex(
                resolution =>
                    resolution.width == Screen.currentResolution.width &&
                    resolution.height == Screen.currentResolution.height
            );
        }

        if (index < 0)
            index = 0;

        resolutionDropdown.SetValueWithoutNotify(index);

        actualResolutionIndex = index;

        resolutionDropdown.RefreshShownValue();
    }

    private void SelectScreenMode(int index)
    {
        if (index < 0 || index >= modeDropdown.options.Count)
            index = 1;

        modeDropdown.SetValueWithoutNotify(index);
        modeDropdown.RefreshShownValue();

        actualScreenIndex = index;
    }

    public void ChangeResolution(int index)
    {
        if (index < 0 || index >= availableResolutions.Length)
            return;

        actualResolutionIndex = index;
        UpdateChangedSettings();
    }

    public void ChangeScreenMode(int index)
    {
        if (index < 0 || index >= modeDropdown.options.Count)
            return;

        actualScreenIndex = index;
        UpdateChangedSettings();
    }

    public void ChangeVSync(int value)
    {
        if (value < 0 || value >= vSyncDropdown.options.Count)
            return;

        actualVsyncIndex = value;
        UpdateChangedSettings();
    }

    public void ChangeFPS(int index)
    {
        if (index < 0 || index >= fpsOptions.Length)
            return;

        actualFpsIndex = index;
        UpdateChangedSettings();
    }

    private void UpdateChangedSettings()
    {
        changedSettings.Clear();

        if (actualResolutionIndex != savedResolutionIndex)
            changedSettings.Add(VideoSetting.Resolution);

        if (actualScreenIndex != savedScreenIndex)
            changedSettings.Add(VideoSetting.ScreenMode);

        if (actualVsyncIndex != savedVsyncIndex)
            changedSettings.Add(VideoSetting.VSync);

        if (actualFpsIndex != savedFpsIndex)
            changedSettings.Add(VideoSetting.FPS);

        applyButton.interactable = changedSettings.Count > 0;
    }

    private IEnumerator ConfirmNewResolutionCoroutine()
    {
        confirmVideoChangesUI.SetActive(true);

        int timeLeft = confirmPanelTime;

        while (timeLeft >= 0)
        {
            confirmPanelSecondsLeftText.text = GameLocalization.Get(
                LocalizationKeys.UITable,
                timeLeft == 1 ? LocalizationKeys.UI.VideoRevertOne : LocalizationKeys.UI.VideoRevert,
                timeLeft);

            yield return _waitForSecondsRealtime;

            timeLeft--;
        }

        LoadVideoSettings();

        confirmVideoChangesUI.SetActive(false);

        confirmSettingCoroutine = null;
    }

    public void RestorePreviousResolution()
    {
        if (confirmSettingCoroutine != null)
        {
            StopCoroutine(confirmSettingCoroutine);
            confirmSettingCoroutine = null;
        }

        confirmVideoChangesUI.SetActive(false);

        LoadVideoSettings();
    }

    public void ConfirmVideoSettings()
    {
        if (confirmSettingCoroutine != null)
        {
            StopCoroutine(confirmSettingCoroutine);
            confirmSettingCoroutine = null;
        }

        Resolution resolution = availableResolutions[actualResolutionIndex];

        PlayerPrefs.SetInt(ResolutionWidthKey, resolution.width);
        PlayerPrefs.SetInt(ResolutionHeightKey, resolution.height);
        PlayerPrefs.SetInt(ScreenModeKey, actualScreenIndex);
        PlayerPrefs.SetInt(VsyncKey, actualVsyncIndex);
        PlayerPrefs.SetInt(FpsKey, actualFpsIndex);

        PlayerPrefs.Save();

        savedResolutionIndex = actualResolutionIndex;
        savedScreenIndex = actualScreenIndex;
        savedVsyncIndex = actualVsyncIndex;
        savedFpsIndex = actualFpsIndex;

        UpdateChangedSettings();

        confirmVideoChangesUI.SetActive(false);
    }

    public void ApplyConfiguration()
    {
        if (confirmSettingCoroutine != null || changedSettings.Count == 0)
            return;

        bool displayChanged =
            changedSettings.Contains(VideoSetting.Resolution) ||
            changedSettings.Contains(VideoSetting.ScreenMode);

        if (displayChanged)
        {
            Resolution resolution = availableResolutions[actualResolutionIndex];

            Screen.SetResolution(
                resolution.width,
                resolution.height,
                GetScreenMode(actualScreenIndex),
                resolution.refreshRateRatio
            );

            resolutionText.SetText("{0} x {1}", resolution.width, resolution.height);

            ApplyPerformanceSettings();

            confirmSettingCoroutine = StartCoroutine(ConfirmNewResolutionCoroutine());
        }
        else
        {
            ApplyPerformanceSettings();
            ConfirmVideoSettings();
        }
    }

    private void ApplyPerformanceSettings()
    {
        if (changedSettings.Contains(VideoSetting.VSync))
            QualitySettings.vSyncCount = actualVsyncIndex;

        if (changedSettings.Contains(VideoSetting.FPS))
            Application.targetFrameRate = fpsOptions[actualFpsIndex];
    }

    private FullScreenMode GetScreenMode(int index)
    {
        return index switch
        {
            0 => FullScreenMode.ExclusiveFullScreen,
            1 => FullScreenMode.FullScreenWindow,
            2 => FullScreenMode.Windowed,
            _ => FullScreenMode.FullScreenWindow
        };
    }

    private enum VideoSetting
    {
        Resolution,
        ScreenMode,
        VSync,
        FPS
    }
}
