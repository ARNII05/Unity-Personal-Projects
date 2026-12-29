using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Zone : MonoBehaviour
{
    private BorderZone[] borders;
    private Protector[] protectors;

    private void Awake()
    {
        borders = GetComponentsInChildren<BorderZone>(true);
        protectors = GetComponentsInChildren<Protector>(true);

        Transform portectorsParent = transform.Find("Protectors");

        if (!portectorsParent)
            return;

        portectorsParent.gameObject.SetActive(true);
    }

    public void Setup(Vector2Int mapPos, ZoneData[,] map)
    {
        foreach (Direction direction in DirectionUtils.CardinalDirections)
        {
            Vector2Int neighborPos = mapPos + DirectionUtils.GetDirectionOffset(direction);

            bool isCursed = map[mapPos.y, mapPos.x]
                .blockedDirections.Contains(direction);

            bool canMove = !BoundsUtils.IsOutOfBounds(
                neighborPos, map.GetLength(1), map.GetLength(0)) && !isCursed;

            SetBorderAndProtector(direction, canMove, isCursed);
            SetProtectorColor(direction, isCursed);
        }
    }

    public Chest[] InitializeChests(ChestUI chestUI, ZoneData zoneData)
    {
        Chest[] chests = GetComponentsInChildren<Chest>(true);

        foreach (Chest chest in chests)
        {
            if (chest == null)
                continue;

            chest.Init(
                chestUI,
                zoneData.chestOpened,
                zoneData.chestInventory
            );
        }

        return chests;
    }

    private void SetProtectorColor(Direction direction, bool isCursed)
    {
        foreach (var protector in protectors)
        {
            if (protector.directionType != direction)
                continue;

            SpriteRenderer spriteRenderer =
                protector.GetComponentInChildren<SpriteRenderer>(true);

            if (spriteRenderer == null)
                continue;

            spriteRenderer.color = isCursed
                ? new Color32(152, 101, 201, 255)
                : Color.white;
        }
    }

    private void SetBorderAndProtector(Direction direction, bool active, bool isCursed)
    {
        foreach (var border in borders)
        {
            if (border.direction == direction)
            {
                border.gameObject.SetActive(active);
            }
        }

        foreach (var protector in protectors)
        {
            if (protector.directionType == direction)
            {
                protector.gameObject.SetActive(!active);

                GameObject cursedCollider = protector.transform.Find("CursedArea").gameObject;
                cursedCollider.SetActive(!active && isCursed);
            }
        }
    }
}
