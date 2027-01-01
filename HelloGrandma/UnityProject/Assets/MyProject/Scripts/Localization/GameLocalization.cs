using System.Globalization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

public static class GameLocalization
{
    public static string Get(string tableName, string key, params object[] arguments)
    {
        return string.Format(CultureInfo.InvariantCulture, Get(tableName, key), arguments);
    }

    // Existing vault APIs return strings synchronously. Load on demand as a
    // safeguard even when a caller runs before the startup hook.
    public static string Get(string tableName, string key)
    {
        if (string.IsNullOrEmpty(key))
            return string.Empty;

        if (!LanguageSettings.EnsureInitialized())
            return Missing(key);

        var locale = LocalizationSettings.SelectedLocale;
        var table = LoadTable(tableName, locale);
        string value = table?.GetEntry(key)?.LocalizedValue;
        if (!string.IsNullOrEmpty(value))
            return value;

        var english = LocalizationSettings.AvailableLocales.GetLocale("en");
        if (english != null && locale != english)
            value = LoadTable(tableName, english)?.GetEntry(key)?.LocalizedValue;

        return !string.IsNullOrEmpty(value) ? value : Missing(tableName + "/" + key);
    }

    internal static void Preload(Locale locale)
    {
        if (locale == null)
            return;

        LoadTable(LocalizationKeys.ItemsTable, locale);
        LoadTable(LocalizationKeys.ZonesTable, locale);
        LoadTable(LocalizationKeys.UITable, locale);
        LoadTable(LocalizationKeys.InventoryTable, locale);
        LoadTable(LocalizationKeys.ShopsTable, locale);
    }

    private static StringTable LoadTable(string tableName, Locale locale)
    {
        if (locale == null)
            return null;

        var operation = LocalizationSettings.StringDatabase.GetTableAsync(tableName, locale);
#if UNITY_WEBGL && !UNITY_EDITOR
        // Addressables cannot block on WebGL. Preload requests continue asynchronously.
        return operation.IsDone ? operation.Result : null;
#else
        return operation.IsDone ? operation.Result : operation.WaitForCompletion();
#endif
    }

    private static string Missing(string key)
    {
        Debug.LogWarning("Localization unavailable: " + key);
        return "[" + key + "]";
    }
}

