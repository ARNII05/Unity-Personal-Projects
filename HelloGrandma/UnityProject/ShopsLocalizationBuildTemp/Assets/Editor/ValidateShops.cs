using UnityEditor;
using UnityEditor.Localization;
using UnityEditor.SceneManagement;
using UnityEditor.AddressableAssets;
using UnityEngine;
using System;
public static class ValidateShops
{
    private static int Check(GameObject root)
    {
        int count = 0;
        var collection = LocalizationEditorSettings.GetStringTableCollection("Shops");
        var uiCollection = LocalizationEditorSettings.GetStringTableCollection("UI");
        var inventoryCollection = LocalizationEditorSettings.GetStringTableCollection("Inventory");
        foreach (var label in root.GetComponentsInChildren<LocalizedUILabel>(true))
        {
            string key = new SerializedObject(label).FindProperty("key").stringValue;
            if (string.IsNullOrEmpty(key)) throw new Exception("Empty localized label key");
            if (collection.SharedData.GetEntry(key) == null)
            {
                if (uiCollection.SharedData.GetEntry(key) == null && inventoryCollection.SharedData.GetEntry(key) == null) throw new Exception("Unknown label key " + key);
                continue;
            }
            count++;
        }
        return count;
    }
    public static void Run()
    {
        var c = LocalizationEditorSettings.GetStringTableCollection("Shops");
        if (c == null || c.SharedData.Entries.Count != 16 || c.StringTables.Count != 2)
            throw new Exception("Collection count mismatch");
        foreach (var t in c.StringTables)
        {
            if (t.LocaleIdentifier.Code != "en" && t.LocaleIdentifier.Code != "es")
                throw new Exception("Unexpected locale " + t.LocaleIdentifier.Code);
            foreach (var key in new[] { "interaction.trade", "dialogue.greeting", "dialogue.buy_items", "dialogue.sell_items", "trade.buy_title", "trade.sell_title", "trade.buy_button", "trade.sell_button", "trade.inventory_full", "trade.out_of_stock", "trade.invalid_amount", "trade.buy_success", "trade.sell_success", "trade.insufficient_coins", "trade.insufficient_items", "trade.error" })
                if (t.GetEntry(key) == null || string.IsNullOrWhiteSpace(t.GetEntry(key).LocalizedValue))
                    throw new Exception("Empty translation " + key + " " + t.LocaleIdentifier.Code);
        }
        var settings = AddressableAssetSettingsDefaultObject.Settings;
        foreach (var path in new[] {
            "Assets/Localization/Shops Shared Data.asset",
            "Assets/Localization/Shops_en.asset",
            "Assets/Localization/Shops_es.asset" })
            if (settings.FindAssetEntry(AssetDatabase.AssetPathToGUID(path)) == null)
                throw new Exception("Missing Addressables entry " + path);
        var scene = EditorSceneManager.OpenScene("Assets/ValidationContent/ZoneMap.unity");
        int count = 0;
        foreach (var root in scene.GetRootGameObjects()) count += Check(root);
        if (count != 3) throw new Exception("Trade dialogue bindings " + count);
        Debug.Log("SHOPS_VALIDATION_OK 16 keys 2 locales 3 dialogue labels Addressables");
    }
}