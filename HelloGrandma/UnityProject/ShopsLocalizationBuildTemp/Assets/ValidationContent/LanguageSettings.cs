using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

public static class LanguageSettings
{
    private const string PreferenceKey = "GameLanguage";
    private const string DefaultLanguage = "en";
    private static bool initialized;
    private static bool initializing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetState()
    {
        initialized = false;
        initializing = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void InitializeOnStartup() => EnsureInitialized();

    public static bool EnsureInitialized()
    {
        if (initialized)
            return true;
        if (initializing)
            return false;

        initializing = true;
        var operation = LocalizationSettings.InitializationOperation;
#if UNITY_WEBGL && !UNITY_EDITOR
        if (!operation.IsDone)
        {
            operation.Completed += _ => FinishInitialization();
            return false;
        }
#else
        operation.WaitForCompletion();
#endif
        return FinishInitialization();
    }

    private static bool FinishInitialization()
    {
        var locales = LocalizationSettings.AvailableLocales;
        var locale = locales.GetLocale(PlayerPrefs.GetString(PreferenceKey, DefaultLanguage))
            ?? locales.GetLocale(DefaultLanguage);
        if (locale == null)
        {
            initializing = false;
            Debug.LogError("Default localization locale 'en' is missing.");
            return false;
        }

        LocalizationSettings.SelectedLocale = locale;
        initialized = true;
        initializing = false;
        GameLocalization.Preload(locale);
        return true;
    }

    public static bool SetLanguage(string localeCode)
    {
        if (!EnsureInitialized() || string.IsNullOrEmpty(localeCode))
            return false;

        Locale locale = LocalizationSettings.AvailableLocales.GetLocale(localeCode);
        if (locale == null)
            return false;

        GameLocalization.Preload(locale);
        LocalizationSettings.SelectedLocale = locale;
        PlayerPrefs.SetString(PreferenceKey, locale.Identifier.Code);
        PlayerPrefs.Save();
        return true;
    }
}

