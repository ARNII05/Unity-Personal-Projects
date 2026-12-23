using System.Collections.Generic;
using UnityEngine;

public static class ZoneVault
{
    private static readonly Dictionary<ZoneType, GameObject> zonePrefabs = new();
    private static readonly Dictionary<ZoneType, Sprite> zoneIcons = new();
    
    private const string ZonePrefabPath = "Prefabs/Zones/";
    private const string ZoneIconPath = "Prefabs/ZoneIcons/";

    public static ZoneType GetZoneType(ZoneData zoneData)
    {
        return zoneData switch
        {
            MomHouse => ZoneType.MomHouse,
            Forest => ZoneType.Forest,
            GrandmaHouse => ZoneType.GrandmaHouse,
            Swamp => ZoneType.Swamp,
            Village => ZoneType.Village,
            Camp => ZoneType.Camp,
            VerticalRiver => ZoneType.VerticalRiver,
            HorizontalRiver => ZoneType.HorizontalRiver,
            FlowerField => ZoneType.FlowerField,
            Ruins => ZoneType.Ruins,
            ForgottenCrossroads => ZoneType.ForgottenCrossroads,
            WolfDen => ZoneType.WolfDen,
            _ => ZoneType.None
        };
    }

    public static string GetZoneName(ZoneData zoneData)
    {
        return GetZoneName(GetZoneType(zoneData));
    }

    public static string GetZoneName(ZoneType zoneType)
    {
        return zoneType switch
        {
            ZoneType.MomHouse => "Casa de la Madre",
            ZoneType.GrandmaHouse => "Casa de la abuela",
            ZoneType.Forest => "Bosque",
            ZoneType.ForgottenCrossroads => "Cruce Olvidado",
            ZoneType.FlowerField => "Campo florido",
            ZoneType.Ruins => "Ruinas",
            ZoneType.Swamp => "Pantano",
            ZoneType.Village => "Pueblo",
            ZoneType.Camp => "Campamento",
            ZoneType.VerticalRiver or ZoneType.HorizontalRiver => "Rio",
            ZoneType.WolfDen => "Guarida del lobo",
            _ => "Desconocida"
        };
    }

    public static Sprite GetZoneIcon(ZoneData zoneData)
    {
        return GetZoneIcon(GetZoneType(zoneData));
    }

    public static Sprite GetZoneIcon(ZoneType zoneType)
    {
        if (zoneIcons.TryGetValue(zoneType, out Sprite icon))
            return icon;

        string iconName = zoneType is ZoneType.VerticalRiver or ZoneType.HorizontalRiver
            ? "River"
            : zoneType.ToString();

        icon = Resources.Load<Sprite>($"{ZoneIconPath}{iconName}");

        if (icon != null)
            zoneIcons.Add(zoneType, icon);

        return icon;
    }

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
