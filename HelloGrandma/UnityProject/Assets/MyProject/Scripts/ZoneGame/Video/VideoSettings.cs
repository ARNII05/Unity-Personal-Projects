
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

public class VideoSettings : MonoBehaviour
{
    private static readonly WaitForSecondsRealtime _waitForSecondsRealtime = new(1f);
    
    [SerializeField]
    private TMP_Dropdown resolutionDropdown, modeDropdown;

    private Resolution[] availableResolutions;

    [SerializeField]
    private GameObject confirmVideoChangesUI;

    [SerializeField]
    private TMP_Text resolutionText, confirmPanelSecondsLeftText;

    private const string ResolutionWidthKey = "ResolutionWidth";
    private const string ResolutionHeightKey = "ResolutionHeight";
    private const string ScreenModeKey = "ScreenMode";

    private int actualResolutionIndex;
    private int actualScreenIndex;

    const int confirmPanelTime = 15;

    private Coroutine confirmSettingCoroutine;

    private void Awake()
    {
        confirmVideoChangesUI.SetActive(false);
    }

    private void Start()
    {
        InitResolutions();
        InitScreenTypes();

        LoadVideoSettings();

        LogCanvasScale();
    }

    private void InitResolutions()
    {
        availableResolutions = Screen.resolutions;

        resolutionDropdown.ClearOptions();

        List<string> options = new();

        foreach (Resolution resolution in availableResolutions)
        {
            string option = $"{resolution.width} x {resolution.height}";
            options.Add(option);
        }

        resolutionDropdown.AddOptions(options);
    }

    private void InitScreenTypes()
    {
        modeDropdown.ClearOptions();

        List<string> options = new()
        {
            "Pantalla completa",
            "Ventana sin bordes",
            "Ventana",
            "Pantalla completa exclusiva"
        };

        modeDropdown.AddOptions(options);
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

        int screenMode = PlayerPrefs.GetInt(ScreenModeKey, 1);

        FullScreenMode mode = GetScreenMode(screenMode);

        Screen.SetResolution(width, height, mode);

        SelectResolution(width, height);
        SelectScreenMode(screenMode);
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
        if (index < 0 || index > 3)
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
    }

    public void ChangeScreenMode(int index)
    {
        if (index < 0 || index > 3)
            return;

        actualScreenIndex = index;
    }

    private IEnumerator ConfirmNewResolutionCoroutine()
    {
        confirmVideoChangesUI.SetActive(true);

        int timeLeft = confirmPanelTime;

        while (timeLeft >= 0)
        {
            confirmPanelSecondsLeftText.text = $"La pantalla volverá a la configuración " +
                $"anterior en {timeLeft} segundos.";
            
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

        PlayerPrefs.Save();

        confirmVideoChangesUI.SetActive(false);
    }

    public void ApplyConfiguration()
    {
        if (confirmSettingCoroutine != null)
            return;

        Resolution resolution = availableResolutions[actualResolutionIndex];

        Debug.Log($"Selected resolution: {resolution.width}x{resolution.height}");

        Screen.SetResolution(
            resolution.width,
            resolution.height,
            GetScreenMode(actualScreenIndex)
        );

        Debug.Log($"Immediately after SetResolution: {Screen.width}x{Screen.height}");

        resolutionText.text = $"{resolution.width} x {resolution.height}";

        confirmSettingCoroutine ??= StartCoroutine(ConfirmNewResolutionCoroutine());
    }

    private FullScreenMode GetScreenMode(int index)
    {
        return index switch
        {
            0 => FullScreenMode.FullScreenWindow,
            1 => FullScreenMode.FullScreenWindow,
            2 => FullScreenMode.Windowed,
            3 => FullScreenMode.ExclusiveFullScreen,
            _ => FullScreenMode.FullScreenWindow
        };
    }
}
