using System;
using System.Collections.Generic;
using UnityEngine;

public static class DirectionUtils
{
    public static IReadOnlyList<Direction> CardinalDirections { get; } =
        Array.AsReadOnly(new[]
        {
            Direction.North,
            Direction.South,
            Direction.East,
            Direction.West
        });

    public static Vector2Int GetDirectionOffset(Direction direction)
    {
        return direction switch
        {
            Direction.North => Vector2Int.up,
            Direction.South => Vector2Int.down,
            Direction.East => Vector2Int.right,
            Direction.West => Vector2Int.left,
            _ => Vector2Int.zero
        };
    }
    
    public static Direction GetOppositeDirection(Direction direction)
    {
        return direction switch
        {
            Direction.North => Direction.South,
            Direction.South => Direction.North,
            Direction.East => Direction.West,
            Direction.West => Direction.East,
            _ => Direction.None
        };
    }
}
