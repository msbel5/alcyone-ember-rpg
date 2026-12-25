using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>The one place that turns the id of a generated person into the id of their body and back.</summary>
    public static class Residents
    {
        private const ulong BodyOffset = 10_000UL;
        private const ulong SiteOffset = 200_000UL;
        /// <summary>The site of a whole region.</summary>
        public const ulong RegionOffset = 100_000UL;

        public static ActorId BodyOf(NpcId npc) => new ActorId(BodyOffset + npc.Value);
        public static NpcId PersonOf(ActorId body) => new NpcId(body.Value - BodyOffset);
        public static bool IsGenerated(ActorId id) => id.Value > BodyOffset;

        /// <summary>The site a generated town works and eats at.</summary>
        public static SiteId SiteOf(SettlementId town) => new SiteId(SiteOffset + town.Value);

        public static bool TryTownOf(SiteId site, out SettlementId town)
        {
            town = site.Value > SiteOffset ? new SettlementId(site.Value - SiteOffset) : default;
            return !town.IsEmpty;
        }

        public static NpcSeedRecord SeedOf(WorldState world, ActorId id)
            => IsGenerated(id) ? SeedOf(world, PersonOf(id)) : null;

        public static NpcSeedRecord SeedOf(WorldState world, NpcId id)
        {
            var seeds = world?.NpcSeeds; // a plain loop: every visible person asks for this each frame
            for (int i = 0; seeds != null && i < seeds.Count; i++)
                if (seeds[i] != null && seeds[i].Id.Equals(id)) return seeds[i];
            return null;
        }

        /// <summary>Home town by body id. Towns lie next to each other on the shared grid, so being close is
        /// not being in the same place.</summary>
        public static Dictionary<ulong, SettlementId> Homes(WorldState world)
        {
            var homes = new Dictionary<ulong, SettlementId>();
            if (world?.NpcSeeds != null)
                foreach (var seed in world.NpcSeeds)
                    if (seed != null) homes[BodyOf(seed.Id).Value] = seed.Home;
            return homes;
        }
    }
}
