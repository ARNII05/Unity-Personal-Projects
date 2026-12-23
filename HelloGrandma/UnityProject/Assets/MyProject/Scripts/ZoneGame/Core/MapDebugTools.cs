using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

public static class MapDebugTools
{
    public static Vector2Int GoTo(
        ZoneData[,] map,
        Predicate<ZoneData> condition,
        Vector2Int initialPos)
    {
        Vector2Int nearestPosition = initialPos;
        int nearestDistance = int.MaxValue;

        ZoneData[] zonesDesired = map.Cast<ZoneData>()
            .Where(zone => condition(zone))
            .ToArray();

        foreach (ZoneData zone in zonesDesired)
        {
            int distance = GridUtils.ManhattanDistance(
                zone.position,
                initialPos
            );

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestPosition = zone.position;
            }
        }

        return nearestPosition;
    }

    public static void PrintZoneCount(ZoneData[,] map)
    {
        Dictionary<ZoneType, int> zones = new();

        foreach (ZoneData zone in map)
        {
            zones[ZoneVault.GetZoneType(zone)] = zones.GetValueOrDefault(ZoneVault.GetZoneType(zone)) + 1;
        }

        foreach (var zone in zones)
        {
            Debug.Log($"{zone.Key} => {zone.Value}");
        }
    }

    public static void PrintMap(ZoneData[,] map,
        Player player1,
        Vector2Int grandmaPos,
        bool showPIconOnMap = true
        )
    {
        StringBuilder mapLayout =
            new();

        mapLayout.AppendLine(
            "\n=== MAP GRID (7x7) ==="
        );

        for (
            int y = map.GetLength(0) - 1;
            y >= 0;
            y--)
        {
            for (
                int x = 0;
                x < map.GetLength(1);
                x++)
            {
                Vector2Int currentPos =
                    new(x, y);

                if (
                    player1 != null &&
                    currentPos ==
                    player1.NetworkMapPos.Value &&
                    showPIconOnMap)
                {
                    mapLayout.Append("[P]");
                }
                else if (
                    currentPos == grandmaPos)
                {
                    mapLayout.Append("[A]");
                }
                else if (
                    map[y, x] != null)
                {
                    string zoneName =
                        map[y, x]
                            .GetType()
                            .Name;

                    string tag =
                        zoneName.Length >= 2
                            ? zoneName.Substring(
                                0,
                                2)
                            : zoneName.PadRight(2);

                    mapLayout.Append(
                        $"[{tag}]"
                    );
                }
                else
                {
                    mapLayout.Append("[??]");
                }
            }

            mapLayout.AppendLine();
        }

        Debug.Log(
            mapLayout.ToString()
        );
    }
}
