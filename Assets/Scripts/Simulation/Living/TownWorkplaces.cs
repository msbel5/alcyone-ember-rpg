using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living.Actions;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>
    /// Makes a generated town a place people can live off, the first time the player is there: beds, fields, a
    /// forge with some ore, and hands for both. A town that has its fields is left alone.
    /// </summary>
    public static class TownWorkplaces
    {
        private const int FewestPlots = 4, MostPlots = 24;
        private const int Fertility = 90, Moisture = 60; // one plot feeds one person, see FarmOperations.YieldOf
        private const int FirstOre = 40, FirstFuel = 20, FirstMeals = 9; // meals a head, three days
        private static readonly string[] Stages = { "ripe", "sprout", "seed" };

        public static void Ensure(WorldState world, SettlementId town)
        {
            var site = Residents.SiteOf(town);
            if (world?.Overland == null || !world.Overland.TryGetSettlement(town, out _)
                || !NeedConsumptionSystem.TryGetSiteCentre(world, site, out var centre)) return;
            var plan = TownPlan.Of(world.Overland, town);
            if (plan.Buildings.Count == 0) return; // a delve
            foreach (var row in world.Soils.Rows)
                if (row.Value.SiteId.Equals(site) && FarmOperations.IsKept(row.Value)) return;

            var people = new List<NpcSeedRecord>();
            foreach (var seed in world.NpcSeeds)
                if (seed.Home.Equals(town) && !World.WagonDrivers.IsDriver(seed.Id) && world.Actors.TryGet(Residents.BodyOf(seed.Id), out var body) && body.IsAlive) people.Add(seed);
            MoveIn(world, plan, centre, people);
            Hire(world, people, JobKind.Farmer);
            Hire(world, people, JobKind.Smith);
            ClearFirstDraft(world, site);
            int grain = GrainAt(world, town); // before there are fields that say that somebody has looked
            LayFields(world, site, centre.Translate(plan.FieldCorner.X, plan.FieldCorner.Y), people.Count, sown: true);
            world.Worksites.Add(new WorksiteRecord(site, centre.Translate(plan.Bench.X, plan.Bench.Y), WorksiteKind.Furnace, isActive: true));
            var pile = FarmOperations.FindOrCreatePile(world, site);
            pile.Add(TownStore.Grain, grain - pile.Get(TownStore.Grain));
            pile.Add("iron_ore", FirstOre);
            pile.Add("fuel", FirstFuel);
            ShortageResponseSystem.PostDailyWork(world, world.Time);
        }

        /// <summary>What lies in the store of a town, or what one finds there who comes for the first time: nobody simulated its harvests
        /// before, and it lived, a poor town from hand to mouth.</summary>
        public static int GrainAt(WorldState world, SettlementId town)
        {
            var site = Residents.SiteOf(town);
            int now = world.FindStockpile(site)?.Get(TownStore.Grain) ?? 0;
            foreach (var row in world.Soils.Rows)
                if (row.Value.SiteId.Equals(site) && FarmOperations.IsKept(row.Value)) return now;
            return Math.Max(now, TownStore.Eaters(world, town) * FirstMeals * Math.Min(100, world.Overland?.FactsOf(town)?.Provision ?? 100) / 100);
        }

        /// <summary>In a world of the older rules the second of two places on one tile was built with the houses of the first.
        /// If somebody has lived in them since, they stay.</summary>
        public static void KeepOldPlans(WorldState world)
        {
            if (world?.Overland == null || world.TownFacts.Count > 0) return;
            var first = new HashSet<GridPosition>();
            foreach (var place in world.Overland.Settlements)
            {
                if (first.Add(place.TilePosition)) continue;
                var site = Residents.SiteOf(place.Id);
                foreach (var row in world.Soils.Rows)
                    if (row.Value.SiteId.Equals(site) && FarmOperations.IsKept(row.Value))
                    {
                        world.Overland.ShareThePlanOfItsTile(place.Id);
                        break;
                    }
            }
        }

        /// <summary>More ground for more people. New plots are bare: the farmers sow them from the larder.</summary>
        public static void OnePlotEach(WorldState world, SettlementId town)
        {
            var site = Residents.SiteOf(town);
            if (world?.Overland == null || !world.Overland.TryGetSettlement(town, out _)
                || !NeedConsumptionSystem.TryGetSiteCentre(world, site, out var centre)) return;
            var plan = TownPlan.Of(world.Overland, town);
            if (plan.Buildings.Count == 0) return;
            int people = 0;
            foreach (var seed in world.NpcSeeds)
                if (seed.Home.Equals(town) && world.Actors.TryGet(Residents.BodyOf(seed.Id), out var body) && body.IsAlive) people++;
            LayFields(world, site, centre.Translate(plan.FieldCorner.X, plan.FieldCorner.Y), people, sown: false);
        }

        private static void MoveIn(WorldState world, TownPlan plan, GridPosition centre, List<NpcSeedRecord> people)
        {
            var places = new Dictionary<ulong, (GridPosition Home, GridPosition Day)>();
            TownHousing.Settle(plan, centre, people, places);
            foreach (var person in people)
            {
                world.Actors.TryGet(Residents.BodyOf(person.Id), out var actor);
                var place = places[person.Id.Value];
                actor.Rehome(place.Home, place.Day);
                if (!CompanionService.IsCompanion(world, actor.Id) && !Overland.Wayfarers.IsAway(world, actor.Id))
                    actor.MoveTo(ScheduleSystem.IsWorkHour(world.Time) ? place.Day : place.Home);
            }
        }

        // A town without a farmer or a smith asks somebody who has no trade of their own.
        private static void Hire(WorldState world, List<NpcSeedRecord> people, JobKind job)
        {
            ActorRecord spare = null;
            foreach (var person in people)
            {
                world.Actors.TryGet(Residents.BodyOf(person.Id), out var actor);
                foreach (var preference in actor.JobPreferences)
                    if (preference.Kind == job) return;
                if (spare == null && actor.JobPreferences.Count == 0 && TownHousing.HasTimeForATrade(person.Role)) spare = actor;
            }
            spare?.ApplyJobPreferences(new[] { new ActorJobPreference(job, JobPriority.Active(1)) });
        }

        private static void LayFields(WorldState world, SiteId site, GridPosition corner, int people, bool sown)
        {
            int plots = Math.Max(FewestPlots, Math.Min(MostPlots, people));
            for (int i = 0; i < plots; i++)
            {
                var spot = corner.Translate(i % TownPlan.FieldSide * TownPlan.PlotStep, i / TownPlan.FieldSide * TownPlan.PlotStep);
                var soil = new WorldComponentId(site.Value * 1000UL + (ulong)i + 1UL);
                if (world.Soils.TryGet(soil, out _)) continue;
                var plant = sown ? FarmOperations.PlantIdFor(soil) : default;
                if (sown) world.Plants.Add(plant, new PlantComponent(plant, site, spot, "wheat", new PlantStageId(Stages[i % Stages.Length]), 0));
                world.Soils.Add(soil, new SoilComponent(soil, site, spot, Fertility, Moisture, plant));
                world.Worksites.Add(new WorksiteRecord(site, spot, WorksiteKind.Field, isActive: true));
            }
        }

        // Worlds saved before towns had a plan kept one plot and the forge on the corner of the site, where a
        // house may stand now.
        private static void ClearFirstDraft(WorldState world, SiteId site)
        {
            if (!world.Sites.TryGet(site, out var record)) return;
            world.Worksites.Remove(site, record.MinBound);
            world.Worksites.Remove(site, record.MinBound.Translate(1, 0));
            world.Jobs.Cancel(new JobId(site.Value * 10UL + 3UL));
            var soil = new WorldComponentId(site.Value * 10UL + 1UL);
            if (!world.Soils.TryGet(soil, out var plot)) return;
            if (plot.HasPlant) world.Plants.Remove(plot.PlantId);
            world.Soils.Remove(soil);
        }
    }
}
