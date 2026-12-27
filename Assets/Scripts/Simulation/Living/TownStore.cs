using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>
    /// The bread of a town: how long what lies in its store lasts, and what can be spared. A measure of grain is one meal, in the store
    /// as in a pack. Those who have a name eat from it. The families eat what they have at home, see <see cref="FamilyStores"/>.
    /// </summary>
    public static class TownStore
    {
        public const string Grain = "wheat";
        private const int MealsADay = 3, DaysToKeep = 2;

        /// <summary>What a town does not sell: the meals of two days.</summary>
        public static int Keeps(WorldState world, SettlementId town) => Eaters(world, town) * MealsADay * DaysToKeep;

        /// <summary>How many measures it is short of that, 0 when it is not.</summary>
        public static int Lacks(WorldState world, SettlementId town)
            => world.FindStockpile(Residents.SiteOf(town)) is { } store ? Math.Max(0, Keeps(world, town) - store.Get(Grain)) : 0;

        /// <summary>What it can sell without going hungry.</summary>
        public static int Spares(WorldState world, SettlementId town)
            => Math.Max(0, TownWorkplaces.GrainAt(world, town) - Keeps(world, town));

        private static readonly NpcRole[] Keepers = { NpcRole.Merchant, NpcRole.Innkeeper, NpcRole.Noble, NpcRole.Priest };

        /// <summary>The one who looks after the store and buys for it, or null.</summary>
        public static NpcSeedRecord KeeperOf(WorldState world, SettlementId town)
        {
            NpcSeedRecord best = null;
            foreach (var seed in Living(world, town))
            {
                int rank = Array.IndexOf(Keepers, seed.Role), least = best == null ? int.MaxValue : Array.IndexOf(Keepers, best.Role);
                if (rank >= 0 && (rank < least || rank == least && seed.Id.Value < best.Id.Value)) best = seed;
            }
            return best;
        }

        public static int Eaters(WorldState world, SettlementId town)
        {
            int people = 0;
            foreach (var _ in Living(world, town)) people++;
            return people;
        }

        private static IEnumerable<NpcSeedRecord> Living(WorldState world, SettlementId town)
        {
            foreach (var seed in world.NpcSeeds)
                if (seed != null && seed.Home.Equals(town) && !TownFolk.IsFolk(seed.Id) && !World.WagonDrivers.IsDriver(seed.Id)
                    && world.Actors.TryGet(Residents.BodyOf(seed.Id), out var body) && body.IsAlive && body.Role != ActorRole.Enemy) yield return seed;
        }
    }
}
