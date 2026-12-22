using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Domain.Overland
{
    /// <summary>Maps generated settlements to their world site ids, and sites back to overland biomes.</summary>
    public static class SettlementSites
    {
        /// <summary>Generated settlement N owns site id <c>SiteIdOffset + N</c>.</summary>
        public const ulong SiteIdOffset = 200_000UL;

        /// <summary>Biome of the settlement that owns the site. False for sites that are not on the overland map.</summary>
        public static bool TryGetBiome(OverlandMap map, SiteId siteId, out BiomeKind biome)
        {
            biome = default;
            if (map == null || siteId.Value <= SiteIdOffset)
                return false;
            if (!map.TryGetSettlement(new SettlementId(siteId.Value - SiteIdOffset), out var settlement))
                return false;
            if (!map.TryGetTile(settlement.TilePosition.X, settlement.TilePosition.Y, out var tile))
                return false;

            biome = tile.Biome;
            return true;
        }
    }
}
