using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Process;

// CAN SUYU H1+H3: the first EVENT CASCADE. ShortageDetector existed but nothing consumed its
// output — a shortage was a log line, not a cause. Now: daily sweep runs the detector over
// every stockpile's food tags; a ShortageDetected transition POSTS a planting job to the job
// board (if none pending for that site), which the existing JobAssignmentSystem hands to an
// idle, fed, willing farmer. Scarcity → work → replanting → harvest: the loop answers itself.
namespace EmberCrpg.Simulation.World
{
    /// <summary>Daily: detect food shortages and answer them with planting jobs.</summary>
    public sealed class ShortageResponseSystem
    {
        public const int ShortageThreshold = 4;
        private const ulong RestockJobIdBase = 7_700_000UL;
        private const ulong FieldJobIdBase = 10_000_000_000UL;
        private const ulong ForgeJobIdBase = 20_000_000_000UL;
        private const int IngotsPerDay = 2;
        private const int EnoughPerPlot = 20; // about a week of meals in the larder, more would only rot

        /// <summary>Returns jobs posted this sweep (proof metric). STATELESS by design: the step
        /// instance is shared across worlds in the registry — any instance state leaks between
        /// same-seed runs and breaks determinism (the golden caught exactly that). Everything is
        /// derived from the world: dedup via the pending-job guard, JobId from (site, day).</summary>
        public int Tick(WorldState world) => Tick(world, world?.Time ?? default);

        // Catchup contract: day index and event stamps come from the boundary stamp.
        public int Tick(WorldState world, GameTime stamp)
        {
            if (world?.Stockpiles == null || world.Events == null || world.Jobs == null) return 0;

            var tags = FoodTags(world);
            ulong dayIndex = (ulong)(stamp.TotalMinutes / 1440L);
            int posted = 0;
            foreach (var pile in world.Stockpiles)
            {
                if (pile == null) continue;
                foreach (var tag in tags)
                {
                    if (pile.Get(tag) >= ShortageThreshold) continue;
                    if (HasPendingPlanting(world, pile.SiteId)) continue;

                    world.Events.Append(new WorldEvent(
                        stamp, WorldEventKind.ShortageDetected, default, pile.SiteId,
                        $"shortage item:{tag} stock:{pile.Get(tag)} threshold:{ShortageThreshold}"));

                    var jobId = new JobId(RestockJobIdBase + pile.SiteId.Value * 512UL + (dayIndex % 512UL));
                    if (world.Jobs.Contains(jobId)) continue; // same-day repost guard
                    var requester = FirstCivilianId(world);
                    if (requester.IsEmpty) continue; // nobody left to want food — the colony is gone
                    // W33-02 §7.3 post gate: a planting job must point at a FREE soil cell —
                    // the old "beside an existing plant" advisory targeted OCCUPIED plots, and
                    // no free soil means NO job at all (the daily post→cancel oscillation and
                    // the commit-time plot-invalid cancel both become unreachable).
                    var field = FreeSoilPositionFor(world, pile.SiteId);
                    if (field == null) continue;
                    var job = FarmingJobRequestFactory.CreatePlantingJob(
                        jobId, pile.SiteId, field.Value, requester, JobPriority.Active(1), quantity: 1);
                    world.Jobs.Add(job);
                    posted++;
                    world.Events.Append(new WorldEvent(
                        stamp, WorldEventKind.JobAssigned, default, pile.SiteId,
                        "restock_job_posted reason:shortage"));
                }
            }
            return posted + PostDailyWork(world, stamp);
        }

        /// <summary>A town that lives off tended fields does not wait for hunger: freed plots are sown again until
        /// the larder is full, and the forge gets its order for the day while there is ore and fuel for it.</summary>
        public static int PostDailyWork(WorldState world, GameTime stamp)
        {
            if (world.Soils == null || world.Worksites == null) return 0;
            ulong dayIndex = (ulong)(stamp.TotalMinutes / 1440L);
            var requester = FirstCivilianId(world);
            if (requester.IsEmpty) return 0;
            var towns = new Dictionary<ulong, int>(); // plots by town
            var busy = new HashSet<(ulong, EmberCrpg.Domain.Actors.GridPosition)>();
            foreach (var job in world.Jobs.Requests) busy.Add((job.SiteId.Value, job.WorksitePosition));
            int posted = 0;
            foreach (var row in world.Soils.Rows)
            {
                var soil = row.Value;
                if (!EmberCrpg.Simulation.Living.Actions.FarmOperations.IsKept(soil)) continue;
                towns.TryGetValue(soil.SiteId.Value, out int plots);
                towns[soil.SiteId.Value] = plots + 1;
            }
            foreach (var row in world.Soils.Rows)
            {
                var soil = row.Value;
                if (soil.HasPlant || !EmberCrpg.Simulation.Living.Actions.FarmOperations.IsKept(soil)) continue;
                var larder = EmberCrpg.Simulation.Living.Actions.FoodOperations.FindPile(world, soil.SiteId.Value);
                if (larder != null && larder.Get("wheat") >= towns[soil.SiteId.Value] * EnoughPerPlot) continue;
                if (!busy.Add((soil.SiteId.Value, soil.Position))) continue;
                world.Jobs.Add(FarmingJobRequestFactory.CreatePlantingJob(new JobId(FieldJobIdBase + soil.Id.Value),
                    soil.SiteId, soil.Position, requester, JobPriority.Active(1)));
                posted++;
            }
            if (towns.Count == 0) return posted;
            var smelt = EmberCrpg.Data.Recipes.ProductionRecipeRegistry.Resolve(EmberCrpg.Data.Recipes.ProductionRecipeRegistry.SmeltIronIngotId);
            foreach (var bench in world.Worksites.Records)
            {
                if (bench.Kind != WorksiteKind.Furnace || !bench.IsActive || !towns.ContainsKey(bench.SiteId.Value)) continue;
                var pile = EmberCrpg.Simulation.Living.Actions.FoodOperations.FindPile(world, bench.SiteId.Value);
                if (pile == null || !busy.Add((bench.SiteId.Value, bench.Position))) continue;
                int batches = IngotsPerDay;
                foreach (var input in smelt.Inputs) batches = System.Math.Min(batches, pile.Get(input.ItemTag) / input.Quantity);
                if (batches <= 0) continue; // a cold forge: the town screen says what is missing
                world.Jobs.Add(new JobRequest(new JobId(ForgeJobIdBase + bench.SiteId.Value * 512UL + dayIndex % 512UL), smelt.Id,
                    bench.SiteId, bench.Position, WorksiteKind.Furnace, JobKind.Smith, JobPriority.Active(1), batches, requester));
                posted++;
            }
            return posted;
        }

        private static EmberCrpg.Domain.Core.ActorId FirstCivilianId(WorldState world)
        {
            foreach (var actor in world.Actors.Records)
                if (actor != null && actor.IsAlive
                    && actor.Role != EmberCrpg.Domain.Actors.ActorRole.Player
                    && actor.Role != EmberCrpg.Domain.Actors.ActorRole.Enemy)
                    return actor.Id;
            return default;
        }

        private static bool HasPendingPlanting(WorldState world, SiteId siteId)
        {
            foreach (var job in world.Jobs.Requests)
                if (job != null && job.SiteId.Equals(siteId)
                    && job.RecipeId.Equals(FarmingJobRequestFactory.PlantCropRecipeId))
                    return true;
            return false;
        }

        private static EmberCrpg.Domain.Actors.GridPosition? FreeSoilPositionFor(WorldState world, SiteId siteId)
        {
            // Rows order = deterministic first-free-soil; null = fully planted or soilless site.
            if (world.Soils == null) return null;
            foreach (var row in world.Soils.Rows)
                if (row.Value != null && row.Value.SiteId.Equals(siteId) && !row.Value.HasPlant)
                    return row.Value.Position;
            return null;
        }

        // HARVEST-CHAIN FIX: delegate to FoodPileCache.FoodTags so "wheat" is a permanent staple
        // — the earlier plants-only derivation left an empty tag set when the LAST plant of a
        // species vanished mid-day, and the daily shortage sweep then never re-armed for that
        // species (matches observation 19374: ShortageDetected fired only once in a 5-day run).
        private static List<string> FoodTags(WorldState world)
            => EmberCrpg.Simulation.Living.FoodPileCache.FoodTags(world);
    }
}
