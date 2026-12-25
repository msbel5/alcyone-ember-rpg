using System;

namespace EmberCrpg.Data.Save
{
    /// <summary>What a town is laid out from. See TownFacts.</summary>
    [Serializable]
    public sealed class TownFactsSaveData
    {
        public ulong town, lord;
        public int people, named, countryfolk, homes, emptyHomes, newHomes;
        public bool hasFounded, hasSacked, isLate; // a year of 0 is a year like any other
        public int founded, sacked, sacks, now, trades, ties, provision, roads, water, warmth, wet, hills, woods;
    }
}
