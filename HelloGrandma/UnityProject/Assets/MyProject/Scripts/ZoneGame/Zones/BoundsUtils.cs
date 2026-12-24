using System;
using UnityEngine;

public static class BoundsUtils
{
    public static bool IsOutOfBounds(Vector2Int position, int width, int height)
    {
        return position.x < 0 || position.x >= width ||
               position.y < 0 || position.y >= height;
    }
}

public static class GridUtils
{
    public static int ManhattanDistance(Vector2Int first, Vector2Int second)
    {
        return Mathf.Abs(first.x - second.x) + Mathf.Abs(first.y - second.y);
    }

    public static Vector2Int? GetNeighborPosition(
        ZoneData[,] map,
        Vector2Int position,
        Direction direction,
        Predicate<ZoneData> canEnter)
    {
        Vector2Int newPos =
            position + DirectionUtils.GetDirectionOffset(direction);

        if (BoundsUtils.IsOutOfBounds(
            newPos,
            map.GetLength(1),
            map.GetLength(0)))
            return null;

        ZoneData nextZone = map[newPos.y, newPos.x];

        if (nextZone == null || !canEnter(nextZone))
            return null;

        return newPos;
    }
}
