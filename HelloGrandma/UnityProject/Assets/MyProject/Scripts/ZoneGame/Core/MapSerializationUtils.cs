using System.Collections.Generic;

public static class MapSerializationUtils
{
    public static void PrepareMapData(
        ZoneData[,] map,
        int mapWidth,
        int mapHeight,
        out ZoneType[] zoneTypes,
        out ItemType[] chestItemTypes,
        out int[] chestAmounts,
        out int[] chestItemCounts)
    {
        zoneTypes = new ZoneType[mapWidth * mapHeight];
        List<ItemType> chestItemTypesList = new();
        List<int> chestAmountsList = new();
        chestItemCounts = new int[mapWidth * mapHeight];

        int index = 0;

        for (int y = 0; y < mapHeight; y++)
        {
            for (int x = 0; x < mapWidth; x++)
            {
                ZoneData zone = map[y, x];
                zoneTypes[index] = ZoneVault.GetZoneType(zone);

                int itemCount = zone.chestInventory.Items.Count;
                chestItemCounts[index] = itemCount;

                foreach (var item in zone.chestInventory.Items)
                {
                    chestItemTypesList.Add(item.Item);
                    chestAmountsList.Add(item.Amount);
                }

                index++;
            }
        }

        chestItemTypes = chestItemTypesList.ToArray();
        chestAmounts = chestAmountsList.ToArray();
    }
}
