using System.Collections.Generic;
using UnityEngine;

public static class ZoneVault
{
    private static readonly Dictionary<ZoneType, GameObject> zonePrefabs = new();
    
    private const string ZonePrefabPath = "Prefabs/Zones/";

    public static GameObject GetZonePrefab(ZoneType zoneType)
    {
        if (zonePrefabs.TryGetValue(zoneType, out GameObject prefab))
            return prefab;

        prefab = Resources.Load<GameObject>($"{ZonePrefabPath}{zoneType}");

        if (prefab == null)
        {
            Debug.LogError($"Prefab not found: {zoneType}. \nMomHouse prefab loaded as default.");
            prefab = Resources.Load<GameObject>(ZonePrefabPath + "MomHouse");
        }

        if (prefab == null)
        {
            Debug.LogError("MomHouse prefab not found. Please check the path and ensure the prefab exists.");
            return null;
        }

        zonePrefabs.Add(zoneType, prefab);

        return prefab;
    }

    public static ZoneData GenerateZone(ZoneType ZoneType)
    {
        return ZoneType switch
        {
            ZoneType.MomHouse => new MomHouse(),
            ZoneType.Forest => new Forest(),
            ZoneType.GrandmaHouse => new GrandmaHouse(),
            ZoneType.Swamp => new Swamp(),
            ZoneType.Village => new Village(),
            ZoneType.Camp => new Camp(),
            ZoneType.VerticalRiver => new VerticalRiver(),
            ZoneType.HorizontalRiver => new HorizontalRiver(),
            ZoneType.FlowerField => new FlowerField(),
            ZoneType.Ruins => new Ruins(),
            ZoneType.ForgottenCrossroads => new ForgottenCrossroads(),
            ZoneType.WolfDen => new WolfDen(),
            _ => null,
        };
    }

    public static string GetZoneType(ZoneType zoneType)
    {
        return zoneType switch
        {
            ZoneType.MomHouse => "Inicio",
            ZoneType.Forest => "Zona neutra",
            ZoneType.GrandmaHouse => "Objetivo",
            ZoneType.Swamp => "Zona peligrosa",
            ZoneType.Village => "Comercio",
            ZoneType.Camp => "Zona segura",
            ZoneType.VerticalRiver => "Obstáculo",
            ZoneType.HorizontalRiver => "Obstáculo",
            ZoneType.FlowerField => "Recursos",
            ZoneType.Ruins => "Exploración",
            ZoneType.ForgottenCrossroads => "Zona de ayuda",
            ZoneType.WolfDen => "Zona peligrosa",
            _ => "Desconocida"
        };
    }

    public static string GetZoneDescription(ZoneType zoneType)
    {
        return zoneType switch
        {
            ZoneType.MomHouse =>
                "Tu aventura comienza aquí, en la casa de tu madre.",

            ZoneType.Forest =>
                "Un bosque tranquilo sin efectos especiales.",

            ZoneType.GrandmaHouse =>
                "Entrega dos ramos de flores a la abuela para completar la aventura.",

            ZoneType.Swamp =>
                "Al entrar puedes perder objetos. Tendrás una oportunidad de recuperar objetos perdidos en el pantano.",

            ZoneType.Village =>
                "Compra y vende recursos utilizando monedas.",

            ZoneType.Camp => GetCampDesc(),

            ZoneType.VerticalRiver or ZoneType.HorizontalRiver =>
                "Un río bloquea el camino. Necesitarás un tronco para construir un puente y cruzarlo.",

            ZoneType.FlowerField =>
                "Un campo con mayor probabilidad de encontrar flores.",

            ZoneType.Ruins =>
                "Contiene un cofre con recompensas valiosas. Necesitas una reliquia ancestral para abrirlo.",

            ZoneType.ForgottenCrossroads =>
                "Una zona mágica dónde puedes teletransportarte a zonas que ya hayas descubierto.",

            ZoneType.WolfDen =>
                "La guarida del lobo, donde almacena los objetos robados a los jugadores.",

            _ => "No hay información disponible sobre esta zona."
        };
    }

    private static string GetCampDesc()
    {
        return MapManager.instance.enemyType switch
        {
            EnemyType.Wolf => "Un lugar seguro donde el lobo no puede entrar.",
            EnemyType.Owl => "Un lugar seguro que el búho no puede maldecir.",
            _ => "Una zona sin valor alguno."
        };
    }
}
