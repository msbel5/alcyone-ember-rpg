#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Composition;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Overland
{
    /// <summary>FRP-30E, ROAD-05: what happens on a road happens once, at its minute, to people of this world, and the same way
    /// after a load. It can be passed by, bought, talked over or fought out.</summary>
    public sealed class RoadEventTests
    {
        private const int Day = 1440;

        private static DomainSimulationAdapter World(out WorldState world)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            adapter.AdvanceTick(0);
            return adapter;
        }

        // By land, where nothing but the road itself takes time. A ship leaves on its day, whoever comes late.
        private static ulong Far(DomainSimulationAdapter adapter, double days) => adapter.MinutesToPlaces(byLand: true).OrderBy(way => Math.Abs(way.Value - days * Day)).First().Key;

        private static void UntilSomethingHappens(DomainSimulationAdapter adapter)
        {
            while (adapter.AdvanceTravelStep()) { }
        }

        [Test]
        public void AResumedRoad_HasRoomOnBothSidesOfAnEvent([Values(29, 30, 31, 59, 60, 61)] int remaining)
        {
            // At midnight, this seed brings a flood whenever there is room for it.
            var tiles = Enumerable.Range(0, 3).Select(x => new RegionTile(x, 0, new RegionId(1),
                Domain.Overland.BiomeKind.Plains, Array.Empty<SettlementId>(), 7u)).ToArray();
            var journey = new Journey { Minutes = Day - remaining, Spent = Day - remaining };
            var world = new WorldState { RoomSeed = 1, Time = new GameTime(Day + journey.Minutes), Journey = journey,
                Overland = new OverlandMap(3, 1, tiles, Array.Empty<OverlandSettlement>()) };
            journey.Legs.Add(new JourneyLeg { Minutes = Day, X = 1 });
            journey.Legs.Add(new JourneyLeg { Minutes = Day, X = 2 });
            RoadEvents.Prepare(world);
            if (remaining < 60) Assert.That(journey.Coming, Is.Null);
            else
            {
                Assert.That(journey.Coming, Is.EqualTo(RoadEvents.Water));
                Assert.That(journey.ComingAt, Is.InRange(journey.Minutes + 30, Day - 30));
            }
            for (int i = 0; i < 50 && journey.Leg == 0; ++i)
            {
                int step = JourneyRules.NextStretch(journey);
                Assert.That(step, Is.Positive, "a running leg must make progress");
                world.Time = new GameTime(world.Time.TotalMinutes + step);
                JourneyRules.Walk(world, null, step);
                if (journey.Waiting != null) RoadEvents.Answer(world, "bridge", out _);
            }
            Assert.That(journey.Leg, Is.EqualTo(1));
            Assert.That(journey.Spent, Is.EqualTo(Day + (remaining >= 60 ? 360 : 0)));
        }

        [Test]
        public void AnOldJourney_AlreadyAtTheBoundary_ContinuesWithoutBillingAnotherMinute()
        {
            var adapter = World(out var world);
            Assert.That(adapter.TryBeginTravel(Far(adapter, 20), out _, out var road, byLand: true), Is.True, road);
            var journey = world.Journey;
            journey.Spent = journey.Minutes = journey.Now.Minutes;
            journey.Coming = null; // A previous build has already resolved the event at the boundary.
            int spent = journey.Spent;
            long now = world.Time.TotalMinutes;
            Assert.That(adapter.AdvanceTravelStep(), Is.True);
            Assert.That(journey.Leg, Is.EqualTo(1));
            Assert.That(journey.Minutes, Is.Zero);
            Assert.That(journey.Spent, Is.EqualTo(spent));
            Assert.That(world.Time.TotalMinutes, Is.EqualTo(now));
        }

        [Test]
        public void TheSameWorld_BringsTheSame_AndNothingTwice()
        {
            List<string> Go(double days, out int kinds)
            {
                var adapter = World(out var world);
                world.PlayerGold = 1000;
                var met = Residents.BodyOf(world.NpcSeeds.First(seed => seed.Role == NpcRole.Sage).Id);
                world.NpcMemory.GetOrCreate(met).RecordEvent(new InteractionEvent(world.Time, "met_player", Player(world).Id, "somebody", string.Empty, 0, default));
                Assert.That(adapter.TryBeginTravel(Far(adapter, days), out _, out var road, byLand: true), Is.True, road);
                var journey = world.Journey;
                long began = world.Time.TotalMinutes;
                int planned = journey.MinutesLeft, lost = 0;
                while (!journey.IsAtGoal)
                {
                    UntilSomethingHappens(adapter);
                    if (journey.Status != JourneyStatus.Event) break;
                    int before = journey.MinutesLeft;
                    Assert.That((adapter.PassBy(), journey.Status), Is.EqualTo((true, JourneyStatus.Underway)), "every one of them can be passed by");
                    lost += journey.MinutesLeft - before;
                }
                Assert.That(world.Time.TotalMinutes - began, Is.EqualTo(planned + lost), "the road takes what it took, and what was lost on it");
                var rows = journey.Events.Select(row => row.Split('|')).ToList();
                Assert.That(rows.Select(row => row[1]).Distinct().Count(), Is.EqualTo(rows.Count), "nothing comes twice");
                for (int i = 1; i < rows.Count; i++) Assert.That(int.Parse(rows[i][0]) - int.Parse(rows[i - 1][0]), Is.GreaterThanOrEqualTo(4 * Day));
                kinds = rows.Count;
                return journey.Events.Append(WorldStateDigest.Compute(world)).ToList();
            }
            var first = Go(60, out int seen);
            Assert.That(Go(60, out _), Is.EqualTo(first));
            var other = Go(35, out int more);
            TestContext.WriteLine($"on sixty days: {string.Join("  ", first.Take(seen))}\non thirty-five: {string.Join("  ", other.Take(more))}");
            Assert.That(seen, Is.GreaterThanOrEqualTo(2));
            Assert.That(first.Take(seen).Concat(other.Take(more)).Select(row => row.Split('|')[1]).Distinct().Count(), Is.GreaterThanOrEqualTo(3), "a long life on the road brings more than one thing");
        }

        // A day on the way to somewhere, with that ahead in a few hours.
        private static DomainSimulationAdapter Before(string kind, out WorldState world)
        {
            var adapter = World(out var made);
            world = made;
            world.PlayerGold = 200;
            var player = Player(world);
            for (int i = 0; i < 4; i++) world.PlayerInventory.TryAdd(new Domain.Inventory.InventoryItem(world.PlayerInventory.NextItemId(), "rye_bread", "Rye Bread", 1));
            var met = Residents.BodyOf(world.NpcSeeds.First(seed => seed.Role == NpcRole.Sage).Id);
            world.NpcMemory.GetOrCreate(met).RecordEvent(new InteractionEvent(world.Time, "met_player", player.Id, "somebody", string.Empty, 0, default));
            Assert.That(adapter.TryBeginTravel(Far(adapter, 25), out _, out var road, byLand: true), Is.True, road);
            var outlaw = world.Actors.RecordsByRole(ActorRole.Enemy).First(a => a.IsAlive && !a.Home.Equals(a.DayAnchor) && Residents.SeedOf(made, a.Id)?.Role == NpcRole.Outlaw);
            outlaw.MoveTo(world.Journey.Spot(world.Overland).Moved(9000d, 4000d, world.Overland).Cell);
            (world.Journey.Coming, world.Journey.ComingAt, world.Journey.ComingWho) = (kind, world.Journey.Minutes + 125, 0UL);
            return adapter;
        }

        private static readonly (string Kind, string Choice)[] Ways =
        {
            (RoadEvents.Rider, "dress"), (RoadEvents.Rider, "share"), (RoadEvents.Rider, "pass"), (RoadEvents.Water, "wait"), (RoadEvents.Water, "ford"), (RoadEvents.Water, "bridge"),
            (RoadEvents.Fire, "pay"), (RoadEvents.Fire, "talk"), (RoadEvents.Fire, "fight"), (RoadEvents.Fire, "pass"), (RoadEvents.Face, "sit"), (RoadEvents.Face, "captain"), (RoadEvents.Face, "pass"),
        };

        [TestCaseSource(nameof(Ways))]
        public void EveryAnswer_CountsOnce_AndIsTheSameAfterALoad((string Kind, string Choice) way)
        {
            (string Said, string World, List<string> Events) Go(bool load)
            {
                var adapter = Before(way.Kind, out var world);
                long began = world.Time.TotalMinutes;
                UntilSomethingHappens(adapter);
                Assert.That((world.Journey.Status, world.Time.TotalMinutes - began), Is.EqualTo((JourneyStatus.Event, 125L)), "the clock stops at its minute");
                Assert.That(adapter.AdvanceTravelStep(), Is.False);
                Assert.That(world.Time.TotalMinutes - began, Is.EqualTo(125L), "and stands still until it is answered");
                string first = adapter.ReadRoad().Text;
                if (load) adapter = Reload(adapter, out world);
                Assert.That(adapter.ReadRoad().Text, Is.EqualTo(first));
                Assert.That(adapter.AnswerRoad(RoadEvents.Look, out _), Is.Not.EqualTo(first), "a closer look tells more");
                if (load) adapter = Reload(adapter, out world);
                var scene = adapter.ReadRoad();
                Assert.That(scene.Choices.Any(choice => choice.Id == RoadEvents.Look), Is.False);
                int gold = world.PlayerGold, meals = JourneyRules.Meals(world), reputation = world.PlayerReputation;
                string said = adapter.AnswerRoad(way.Choice, out bool fight);
                Assert.That(said, Is.Not.Null.And.Not.Empty);
                Assert.That(adapter.AnswerRoad(way.Choice, out _), Is.Null, "there is no second answer");
                Assert.That(world.Journey.Events.Count, Is.EqualTo(1));
                if (way.Choice == "pay") Assert.That(gold - world.PlayerGold, Is.EqualTo(15));
                else if (way.Choice != "captain") Assert.That(world.PlayerGold, Is.EqualTo(gold));
                if (way.Choice == "share") Assert.That((meals - JourneyRules.Meals(world), world.PlayerReputation - reputation), Is.EqualTo((1, 1)));
                if (way.Choice == "wait") Assert.That((world.Time.TotalMinutes + world.Journey.Delay) % Day, Is.EqualTo(6 * 60), "until the morning");
                if (!scene.Person.IsEmpty && way.Choice != "pass" && !fight) Assert.That(NpcLocalVoice.Recall(world, scene.Person), Does.Contain("road").Or.Contain("fire").Or.Contain("quay").Or.Contain("captain"), "whoever it was remembers it");
                if (fight)
                {
                    Assert.That((world.Journey.Status, world.OpenLand.HasValue), Is.EqualTo((JourneyStatus.Halted, true)));
                    var foe = world.Actors.Get(scene.Person);
                    Assert.That(foe.Position.ChebyshevDistanceTo(Player(world).Position), Is.InRange(8, 16));
                    Assert.That(adapter.GetSpawnableActors().Select(a => a.Id), Is.EqualTo(new[] { foe.Id.Value }), "and stands before the party");
                    return (said, adapter.ExportStateJson(), world.Journey.Events);
                }
                int left = world.Journey.MinutesLeft;
                long now = world.Time.TotalMinutes;
                while (!world.Journey.IsAtGoal)
                {
                    UntilSomethingHappens(adapter);
                    if (world.Journey.Status != JourneyStatus.Event) continue;
                    int was = world.Journey.MinutesLeft;
                    adapter.PassBy();
                    left += world.Journey.MinutesLeft - was;
                }
                Assert.That(world.Time.TotalMinutes - now, Is.EqualTo(left), "what is left follows from where the party stands");
                var events = world.Journey.Events;
                adapter.ArriveAtDestination();
                return (said, adapter.ExportStateJson(), events);
            }
            var straight = Go(false);
            var loaded = Go(true);
            TestContext.WriteLine($"{way.Kind} {way.Choice}: {straight.Said}");
            Assert.That(loaded.Said, Is.EqualTo(straight.Said), "a load rolls the same dice");
            Assert.That(loaded.Events, Is.EqualTo(straight.Events));
            Assert.That(loaded.World == straight.World, Is.True, "first difference: " + OverlandJourneyTests.Difference(straight.World, loaded.World));
        }

        [Test]
        public void AFight_IsFoughtInOpenLand_AndTheRoadGoesOnAfterIt()
        {
            var adapter = Before(RoadEvents.Fire, out var world);
            UntilSomethingHappens(adapter);
            var foe = world.Actors.Get(adapter.ReadRoad().Person);
            adapter.AnswerRoad(RoadEvents.Fight, out bool fight);
            Assert.That(fight, Is.True);
            int left = world.Journey.MinutesLeft;
            float now = 1f;
            for (int i = 0; i < 40 && !adapter.IsPursued(out _); i++) adapter.TickHostileAi(now += 0.5f);
            Assert.That(adapter.IsPursued(out var warned), Is.True, "he comes and draws");
            Assert.That(adapter.TryResumeJourney(out var refused), Is.False, "nobody walks on with a foe behind them");
            Assert.That(refused, Is.EqualTo(warned));
            int gold = world.PlayerGold;
            for (int i = 0; i < 200 && foe.IsAlive; i++)
            {
                adapter.TickHostileAi(now += 0.5f);
                adapter.StrikeAimed(foe.Id, 60);
            }
            Assert.That(foe.IsAlive, Is.False);
            Assert.That(world.PlayerGold - gold, Is.EqualTo(25 + 50), "the spoils and the bounty on an outlaw, once");
            Assert.That(adapter.TryResumeJourney(out refused), Is.True, refused);
            Assert.That(world.Journey.MinutesLeft, Is.EqualTo(left), "the fight took nobody along the road");
            UntilSomethingHappens(adapter);
            Assert.That(world.Journey.Events.Count(row => row.Contains(RoadEvents.Fire)), Is.EqualTo(1));
            Assert.That(world.Actors.Get(foe.Id).IsAlive, Is.False, "and he stays dead");
        }
    }
}
#endif
