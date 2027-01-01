using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Settings;
using System;
[InitializeOnLoad]
public static class TestShopsRuntime
{
    static TestShopsRuntime() { EditorApplication.update += Tick; }
    public static void Start()
    {
        PlayerSettings.productName = "ShopsLocalizationValidation";
        PlayerPrefs.DeleteKey("GameLanguage");
        SessionState.SetBool("ShopsRuntimeTest", true);
        EditorApplication.isPlaying = true;
    }
    private static void Tick()
    {
        if (!SessionState.GetBool("ShopsRuntimeTest", false) || !EditorApplication.isPlaying) return;
        try
        {
            if (!LanguageSettings.EnsureInitialized()) throw new Exception("Localization initialization");
            if (LocalizationSettings.SelectedLocale.Identifier.Code != "en") throw new Exception("Default locale");
            Check("interaction.trade", "E - Trade");
            Check("dialogue.greeting", "Hello! Would you like to trade?");
            Check("trade.buy_title", "Buy Items");
            Check("trade.sell_title", "Sell Items");
            Check("trade.buy_success", "Purchase completed successfully");
            Check("trade.sell_success", "Sale completed successfully");
            Check("trade.insufficient_coins", "You don't have enough coins");
            Check("trade.out_of_stock", "Not enough stock available");
            if (!LanguageSettings.SetLanguage("es")) throw new Exception("Spanish selection");
            Check("interaction.trade", "E - Comerciar");
            Check("dialogue.greeting", "¡Hola! ¿Quieres comerciar?");
            Check("trade.buy_title", "Comprar objetos");
            Check("trade.sell_title", "Vender objetos");
            Check("trade.buy_success", "La compra se ha completado correctamente");
            Check("trade.sell_success", "La venta se ha completado correctamente");
            Check("trade.insufficient_coins", "No tienes monedas suficientes");
            Check("trade.out_of_stock", "No hay existencias suficientes");
            Debug.Log("SHOPS_PLAYMODE_OK en/es");
            SessionState.SetBool("ShopsRuntimeTest", false);
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("SHOPS_PLAYMODE_FAILED " + e);
            SessionState.SetBool("ShopsRuntimeTest", false);
            EditorApplication.Exit(1);
        }
    }
    private static void Check(string key, string expected)
    {
        string actual = GameLocalization.Get("Shops", key);
        if (actual != expected) throw new Exception(key + " expected [" + expected + "] got [" + actual + "]");
    }
}