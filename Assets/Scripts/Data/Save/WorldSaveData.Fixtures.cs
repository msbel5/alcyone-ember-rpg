using System;

namespace EmberCrpg.Data.Save
{
    /// <summary>One touched door, window, chest or seat. See FixtureState.</summary>
    [Serializable]
    public sealed class FixtureSaveData
    {
        public ulong id, keeperId, changedBy;
        public bool open;
        public int locked; // 0 by the habits of the house, 1 locked, 2 unlocked
        public int damage, mended;
        public long changedAt, knockedAt;
        public bool filled; // a chest somebody has looked into, empty or not
        public InventorySaveData contents;
        public string missing;
    }

    [Serializable]
    public sealed class HousePermitSaveData
    {
        public ulong house, guestId, givenBy;
        public long untilMinutes;
        public int gifts;
    }

    [Serializable]
    public sealed class ShopSaveData
    {
        public ulong town, keeperId;
        public InventorySaveData stock;
        public int gold, usualGold;
        public string[] usualIds, usualNames; // one row for each kind, in order
        public int[] usualQuantities;
        public long suppliedAt;
    }

    [Serializable]
    public sealed class LooseItemSaveData
    {
        public ItemSaveData item;
        public ulong town;
        public float x, y, z;
    }
}
