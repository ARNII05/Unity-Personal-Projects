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
        return GameLocalization.Get(LocalizationKeys.ZonesTable, GetZoneTextKey(zoneType) + LocalizationKeys.Zones.NameSuffix);
    }

    private static string GetZoneTextKey(ZoneType zoneType)
    {
        return zoneType switch
        {
            ZoneType.MomHouse => LocalizationKeys.Zones.MomHouse,
            ZoneType.Forest => LocalizationKeys.Zones.Forest,
            ZoneType.GrandmaHouse => LocalizationKeys.Zones.GrandmaHouse,
            ZoneType.ForgottenCrossroads => LocalizationKeys.Zones.ForgottenCrossroads,
            ZoneType.FlowerField => LocalizationKeys.Zones.FlowerField,
            ZoneType.Ruins => LocalizationKeys.Zones.Ruins,
            ZoneType.Swamp => LocalizationKeys.Zones.Swamp,
            ZoneType.Village => LocalizationKeys.Zones.Village,
            ZoneType.Camp => LocalizationKeys.Zones.Camp,
            ZoneType.WolfDen => LocalizationKeys.Zones.WolfDen,
            ZoneType.VerticalRiver or ZoneType.HorizontalRiver => LocalizationKeys.Zones.River,
            _ => LocalizationKeys.Zones.Unknown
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
        return GameLocalization.Get(LocalizationKeys.ZonesTable, GetZoneTextKey(zoneType) + LocalizationKeys.Zones.TypeSuffix);
    }

    public static string GetZoneDescription(ZoneType zoneType)
    {
        if (zoneType == ZoneType.Camp)
            return GetCampDesc();

        return GameLocalization.Get(LocalizationKeys.ZonesTable, GetZoneTextKey(zoneType) + LocalizationKeys.Zones.DescriptionSuffix);
    }

    private static string GetCampDesc()
    {
        string key = MapManager.Instance.enemyType switch
        {
            EnemyType.Wolf => LocalizationKeys.Zones.CampWolf,
            EnemyType.Owl => LocalizationKeys.Zones.CampOwl,
            _ => LocalizationKeys.Zones.CampOther
        };

        return GameLocalization.Get(LocalizationKeys.ZonesTable, key);
    }
}
