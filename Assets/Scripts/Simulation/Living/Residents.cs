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
            => world?.NpcSeeds != null && RegisterOf(world.NpcSeeds).ById.TryGetValue(id.Value, out var seed) ? seed : null;

        /// <summary>Everybody of this town whose trade is the watch, in the order of the world's list.</summary>
        public static IReadOnlyList<NpcSeedRecord> GuardsOf(WorldState world, SettlementId town)
            => world?.NpcSeeds != null && RegisterOf(world.NpcSeeds).Guards.TryGetValue(town.Value, out var guards) ? guards : (IReadOnlyList<NpcSeedRecord>)System.Array.Empty<NpcSeedRecord>();

        // Every visible person asks each frame and every guard each minute, so the list is read once. An entry never changes. People
        // are added at the end or taken out, so with the same length and the same last one it is the same list.
        private sealed class Register
        {
            public List<NpcSeedRecord> Of;
            public int Count;
            public NpcSeedRecord Last;
            public readonly Dictionary<ulong, NpcSeedRecord> ById = new Dictionary<ulong, NpcSeedRecord>();
            public readonly Dictionary<ulong, List<NpcSeedRecord>> Guards = new Dictionary<ulong, List<NpcSeedRecord>>();
        }

        private static volatile Register _register;

        private static Register RegisterOf(List<NpcSeedRecord> seeds)
        {
            var known = _register;
            var last = seeds.Count == 0 ? null : seeds[seeds.Count - 1];
            if (known != null && ReferenceEquals(known.Of, seeds) && known.Count == seeds.Count && ReferenceEquals(known.Last, last)) return known;
            known = new Register { Of = seeds, Count = seeds.Count, Last = last };
            foreach (var seed in seeds)
            {
                if (seed == null || known.ById.ContainsKey(seed.Id.Value)) continue;
                known.ById.Add(seed.Id.Value, seed);
                if (seed.Role != NpcRole.Guard) continue;
                if (!known.Guards.TryGetValue(seed.Home.Value, out var guards)) known.Guards.Add(seed.Home.Value, guards = new List<NpcSeedRecord>());
                guards.Add(seed);
            }
            return _register = known;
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
