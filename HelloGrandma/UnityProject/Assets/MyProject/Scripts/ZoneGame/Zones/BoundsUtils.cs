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
}
