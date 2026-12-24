using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Actors.Actions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Composition;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Living.Actions;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>Follows every grain: what there is must be what there was, plus the harvests, less seed, meals and theft.</summary>
    internal sealed class WheatBook
    {
        private static readonly Regex Amount = new Regex(@"(?:qty|delivered):(\d+)");
        private readonly int _start;
        private long _seen;
        public int Harvested, Arrived, Sown, Eaten, Stolen;

        public WheatBook(WorldState world)
        {
            _start = Held(world);
            _seen = world.Events.TotalAppended;
        }

        public int Expected => _start + Harvested + Arrived - Sown - Eaten - Stolen;

        /// <summary>In the stores, in somebody's arms, and the meal somebody has just picked up.</summary>
        public static int Held(WorldState world) => world.Stockpiles.Sum(p => p.Get("wheat")) + world.Actors.Records.Sum(InHand);

        private static int InHand(ActorRecord actor)
        {
            var state = actor.ActionState;
            if (state.CarriedUnits > 0) return state.CarriedMatterTag == "wheat" ? state.CarriedUnits : 0;
            return state.CurrentAction == ActorActionType.TakeFood && state.Phase == ActionPhase.Succeeded
                || state.CurrentAction == ActorActionType.ConsumeFood && state.Phase == ActionPhase.Running ? 1 : 0;
        }

        /// <summary>To be called often enough that the event log has not dropped anything in between.</summary>
        public void Read(WorldState world)
        {
            world.Events.TryIndexForSeq(_seen, out int start);
            for (int i = start; i < world.Events.Events.Count; i++)
            {
                var evt = world.Events.Events[i];
                var reason = evt.Reason ?? string.Empty;
                if (evt.Kind == WorldEventKind.PlantPlanted) Sown++;
                if (!reason.Contains(":wheat")) continue;
                int amount = Amount.Match(reason) is { Success: true } found ? int.Parse(found.Groups[1].Value) : 0;
                if (evt.Kind == WorldEventKind.PlantHarvested) Harvested += amount;
                else if (evt.Kind == WorldEventKind.VerminTheft) Stolen += amount;
                else if (reason.StartsWith("meal_eaten")) Eaten++;
                else if (reason.StartsWith("history_caravan_arrived")) Arrived += amount;
            }
            _seen = world.Events.TotalAppended;
        }

        public override string ToString()
            => $"start {_start}, harvested {Harvested}, arrived {Arrived}, sown {Sown}, eaten {Eaten}, stolen {Stolen}";
    }

    /// <summary>FRP-08 ECO-01: a town lives off its own fields and forge, and nothing comes from nowhere.</summary>
    public sealed class TownEconomyTests
    {
        internal static readonly SettlementId Town = new SettlementId(1UL);
        internal static readonly SiteId Site = Residents.SiteOf(Town);
        private static readonly GridPosition Centre = new GridPosition(1000, 1000);
        internal static readonly NpcRole[] Roles =
        {
            NpcRole.Blacksmith, NpcRole.Sage, NpcRole.Innkeeper, NpcRole.Guard, NpcRole.Merchant, NpcRole.Farmer, NpcRole.Healer, NpcRole.Bard,
            NpcRole.Rogue, NpcRole.Farmer, NpcRole.Beggar, NpcRole.Artisan, NpcRole.Priest, NpcRole.Farmer, NpcRole.Scholar, NpcRole.Merchant,
        };

        internal static WorldState World(uint seed, params NpcRole[] roles)
        {
            var region = new RegionId(1UL);
            var world = new WorldState { RoomSeed = (int)seed };
            world.EnsureInvariants();
            world.Time = new GameTime(8 * 60);
            world.Overland = new OverlandMap(1, 1,
                new[] { new RegionTile(0, 0, region, EmberCrpg.Domain.Overland.BiomeKind.Plains, new[] { Town }, seed) },
                new[] { new OverlandSettlement(Town, SettlementKind.Town, new GridPosition(0, 0), "Testburg", "test") });
            world.Sites.Add(new SiteRecord(Site, SiteKind.Settlement, "Testburg", Centre.Translate(-9, -9), Centre.Translate(9, 9)));
            var larder = new StockpileComponent(Site);
            larder.Add("wheat", 150);
            world.Stockpiles.Add(larder);
            world.NpcSeeds = new List<NpcSeedRecord>();
            for (int i = 0; i < roles.Length; i++)
            {
                var person = new NpcSeedRecord(new NpcId((ulong)i + 1UL), Town, new FactionId(1UL), roles[i] + " " + i, 970, roles[i]);
                world.NpcSeeds.Add(person);
                var body = new ActorRecord(Residents.BodyOf(person.Id), person.Name, roles[i] == NpcRole.Guard ? ActorRole.Guard : ActorRole.Talker,
                    new EmberStatBlock(10, 10, 10, 10, 10, 10), new ActorVitals(new VitalStat(30, 30), new VitalStat(30, 30), new VitalStat(10, 10)),
                    Centre, 10, 5, 0, 1);
                var trade = NpcRoleJobMapper.ToJobKind(roles[i]);
                if (trade.HasValue) body.ApplyJobPreferences(new[] { new ActorJobPreference(trade.Value, JobPriority.Active(1)) });
                world.Actors.Add(body);
            }
            TownPlan.At(world.Overland, default).BlockWalls(Centre, world.Blocked);
            TownWorkplaces.Ensure(world, Town);
            return world;
        }

        private static int Count(WorldState world, WorldEventKind kind, long from)
            => world.Events.Events.Count(e => e.Kind == kind && e.Tick.TotalMinutes >= from);

        [Test]
        public void AMonth_TheTownFeedsItself_AndTheForgeRunsUntilTheOreIsGone([Values(7u, 42u)] uint seed, [Values] bool threeCameHome)
        {
            var world = World(seed, Roles);
            if (threeCameHome)
            {
                world.IsShortAdventure = true;
                world.MainQuest.FinalDelveId = 2UL;
                world.MainQuest.Act = 4;
                Assert.That(EmberCrpg.Simulation.Quest.Homecoming.TryReturn(world, Town, Town), Is.True);
            }
            var composer = new WorldTickComposer();
            var pile = world.Stockpiles[0];
            var people = world.NpcSeeds.Select(s => { world.Actors.TryGet(Residents.BodyOf(s.Id), out var a); return a; }).ToList();
            int tick = 0, lowest = int.MaxValue;
            var book = new WheatBook(world);
            composer.Advance(world, tick);
            for (int day = 1; day <= 30; day++)
            {
                long from = world.Time.TotalMinutes;
                for (int minute = 0; minute < 1440; minute++)
                {
                    composer.Advance(world, ++tick);
                    book.Read(world);
                    foreach (var person in people)
                    {
                        if (world.Blocked.Contains(person.Position)) Assert.Fail($"{person.Name} stands in a wall on day {day}");
                    }
                    lowest = System.Math.Min(lowest, pile.Get("wheat"));
                }
                var meals = world.Events.Events.Where(e => e.Tick.TotalMinutes >= from && e.Reason != null && e.Reason.StartsWith("meal_eaten")).ToList();
                TestContext.WriteLine($"day {day}: wheat {pile.Get("wheat")} ore {pile.Get("iron_ore")} fuel {pile.Get("fuel")} ingots {pile.Get("iron_ingot")}"
                    + $" meals {meals.Count}"
                    + $" harvests {Count(world, WorldEventKind.PlantHarvested, from)} sown {world.Soils.Rows.Count(r => r.Value.HasPlant)}/{world.Soils.Rows.Count()}");
                Assert.That(WheatBook.Held(world), Is.EqualTo(book.Expected), $"day {day}: every grain is accounted for ({book})");
                foreach (var person in people)
                    Assert.That(meals.Count(e => e.ActorId.Equals(person.Id)), Is.GreaterThanOrEqualTo(1), $"{person.Name} gets nothing to eat on day {day}");
            }
            TestContext.WriteLine(book.ToString());
            Assert.That(book.Harvested > 0 && book.Sown > 0 && book.Eaten > 0, Is.True);
            Assert.That(lowest, Is.GreaterThan(40), "the larder never runs low");
            Assert.That(pile.Get("iron_ingot"), Is.EqualTo(threeCameHome ? 30 : 20), "two ore make one ingot, not one more");
            Assert.That(pile.Get("iron_ore"), Is.Zero);
            Assert.That(world.Jobs.Requests.Any(j => j.WorksiteKind == WorksiteKind.Furnace), Is.False, "no order without ore");
            Assert.That(people.All(p => p.IsAlive), Is.True);
        }

        [Test]
        public void ASecondVisitChangesNothing_AndATownWithoutATradeFindsHands()
        {
            var world = World(9u, NpcRole.Guard, NpcRole.Bard, NpcRole.Innkeeper, NpcRole.Beggar);
            bool Has(NpcRole role, JobKind job)
            {
                world.Actors.TryGet(Residents.BodyOf(world.NpcSeeds.First(s => s.Role == role).Id), out var body);
                return body.JobPreferences.Any(p => p.Kind == job);
            }
            Assert.That(Has(NpcRole.Bard, JobKind.Farmer) && Has(NpcRole.Beggar, JobKind.Smith), Is.True);
            Assert.That(Has(NpcRole.Guard, JobKind.Farmer) || Has(NpcRole.Innkeeper, JobKind.Smith), Is.False);

            var before = (world.Soils.Rows.Count(), world.Worksites.Count, world.Jobs.Count, world.Stockpiles[0].Get("iron_ore"));
            Assert.That(before.Item1, Is.EqualTo(4));
            TownWorkplaces.Ensure(world, Town);
            Assert.That((world.Soils.Rows.Count(), world.Worksites.Count, world.Jobs.Count, world.Stockpiles[0].Get("iron_ore")), Is.EqualTo(before));
        }
    }
}
