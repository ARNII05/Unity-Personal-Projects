using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using System;
public static class CreateShopsTables
{
    public static void Run()
    {
        var collection = LocalizationEditorSettings.GetStringTableCollection("Shops");
        if (collection == null)
            collection = LocalizationEditorSettings.CreateStringTableCollection("Shops", "Assets/Localization");
        if (collection.StringTables.Count != 2)
            throw new Exception("Expected two locale tables, found " + collection.StringTables.Count);
        string[][] rows = {
            new[] { "interaction.trade", "E - Comerciar", "E - Trade" },
            new[] { "dialogue.greeting", "¡Hola! ¿Quieres comerciar?", "Hello! Would you like to trade?" },
            new[] { "dialogue.buy_items", "Comprar objetos", "Buy Items" },
            new[] { "dialogue.sell_items", "Vender objetos", "Sell Items" },
            new[] { "trade.buy_title", "Comprar objetos", "Buy Items" },
            new[] { "trade.sell_title", "Vender objetos", "Sell Items" },
            new[] { "trade.buy_button", "Comprar", "Buy" },
            new[] { "trade.sell_button", "Vender", "Sell" },
            new[] { "trade.inventory_full", "Sin espacio en el inventario", "Not enough inventory space" },
            new[] { "trade.out_of_stock", "No hay existencias suficientes", "Not enough stock available" },
            new[] { "trade.invalid_amount", "Cantidad inválida", "Invalid amount" },
            new[] { "trade.buy_success", "La compra se ha completado correctamente", "Purchase completed successfully" },
            new[] { "trade.sell_success", "La venta se ha completado correctamente", "Sale completed successfully" },
            new[] { "trade.insufficient_coins", "No tienes monedas suficientes", "You don't have enough coins" },
            new[] { "trade.insufficient_items", "No tienes objetos suficientes", "You don't have enough of that item" },
            new[] { "trade.error", "Se ha producido un error en la transacción", "The transaction could not be completed" }
        };
        foreach (var table in collection.StringTables)
        {
            string code = table.LocaleIdentifier.Code;
            if (code != "en" && code != "es") throw new Exception("Unexpected locale " + code);
            foreach (var row in rows)
            {
                if (table.GetEntry(row[0]) != null) throw new Exception("Duplicate key " + row[0]);
                table.AddEntry(row[0], code == "es" ? row[1] : row[2]);
            }
            EditorUtility.SetDirty(table);
        }
        EditorUtility.SetDirty(collection.SharedData);
        AssetDatabase.SaveAssets();
        Debug.Log("SHOPS_TABLES_CREATED " + rows.Length);
    }
}