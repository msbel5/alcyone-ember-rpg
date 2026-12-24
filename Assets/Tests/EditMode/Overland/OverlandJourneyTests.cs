#if UNITY_EDITOR
using System;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Composition;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Overland
{
    /// <summary>FRP-30A and C, ROAD-02 to 04, 07 and 09 through the live adapter: a journey is an intention, and the party is where its minutes led it.</summary>
    public sealed class OverlandJourneyTests
    {
        private const int Day = 1440;

        [TearDown]
        public void TearDown() => RuntimeMainQuestMirror.FinaleRequested = false;

        private static DomainSimulationAdapter LargeWorld(out WorldState world)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            adapter.AdvanceTick(0);
            return adapter;
        }

        private static OverlandSettlement Place(WorldState world, ulong id) => world.Overland.Settlements.First(s => s.Id.Value == id);

        private static void Walk(DomainSimulationAdapter adapter, int minutes)
        {
            long until = adapter.Journey.Spent + minutes;
            while (adapter.Journey.Spent < until) if (!adapter.AdvanceTravelStep()) adapter.PassBy();
        }

        private static void ToTheEnd(DomainSimulationAdapter adapter)
        {
            while (adapter.AdvanceTravelStep() || adapter.PassBy()) { }
            adapter.ArriveAtDestination();
        }

        [Test]
        public void SettingOut_IsAnIntention_AndNothingOfTheGoalIsThereYet()
        {
            var adapter = Begin(out var world);
            ulong home = adapter.CurrentSettlementKey, delve = world.MainQuest.FinalDelveId;
            long began = world.Time.TotalMinutes;
            Assert.That(adapter.TryBeginTravel(delve, out int days, out var road), Is.True, road);
            Assert.That((days, adapter.CurrentSettlementKey, world.Time.TotalMinutes), Is.EqualTo((1, 0UL, began)), "the party has left and is nowhere yet");
            adapter.ArriveAtDestination();
            Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(0UL), "nobody arrives with the road still ahead");
            Assert.That(adapter.ReadDelveChest(), Is.EqualTo((false, false)), "no chest in open land");
            Assert.That(adapter.TryPickUpDelveKey(out _), Is.False);
            Assert.That(adapter.HudText, Does.Contain("open land").And.Contain("of " + Place(world, home).Name), "the nearest town is a bearing, not a place");
            Assert.That(adapter.GetSpawnableActors(), Is.Empty);
            ToTheEnd(adapter);
            Assert.That((adapter.CurrentSettlementKey, world.Time.TotalMinutes - began, world.Journey), Is.EqualTo((delve, (long)Day, (Journey)null)));
        }

        [TestCase(10)]
        [TestCase(60)]
        [TestCase(710)]
        [TestCase(730)]
        [TestCase(1430)]
        public void AHalt_StandsWhereTheMinutesLed_OnceAndForAll(int minutes)
        {
            var adapter = Begin(out var world);
            ulong home = adapter.CurrentSettlementKey, delve = world.MainQuest.FinalDelveId;
            var from = Place(world, home).TilePosition;
            int side = Place(world, delve).TilePosition.X - from.X;
            long began = world.Time.TotalMinutes;
            int gold = world.PlayerGold;
            Assert.That(adapter.TryBeginTravel(delve, out _, out var road), Is.True, road);
            Walk(adapter, minutes);
            Assert.That(adapter.HaltJourney(), Is.True);
            string stands = WorldStateDigest.Compute(world);
            var spot = adapter.PlayerSpot;
            Assert.That((adapter.HaltJourney(), WorldStateDigest.Compute(world)), Is.EqualTo((false, stands)), "a second word changes nothing");
            double metres = minutes * 40000d / Day;
            if (metres <= 600d) Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(home), "still at the last houses");
            else if (metres >= 39400d) Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(delve));
            else
            {
                Assert.That(new WorldSpot(from.X, from.Y).To(spot, world.Overland).East, Is.EqualTo(side * metres).Within(1d));
                Assert.That(spot.X, Is.EqualTo(metres < 20000d ? from.X : from.X + side));
                Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(0UL));
            }
            Assert.That((world.Time.TotalMinutes - began, world.PlayerGold, world.MainQuest.Act), Is.EqualTo(((long)minutes, gold, 1)));

            // On from the same spot, also after a load, and not a minute is lost or won.
            adapter = Reload(adapter, out world);
            Assert.That(adapter.PlayerSpot.MetresTo(spot, world.Overland), Is.LessThan(1.01));
            Assert.That(adapter.TryResumeJourney(out road), Is.True, road);
            ToTheEnd(adapter);
            Assert.That((adapter.CurrentSettlementKey, world.Time.TotalMinutes - began), Is.EqualTo((delve, (long)Day)));
        }

        [Test]
        public void TheSameRoad_InOneGo_InSteps_AndWithHaltsAndLoads_IsTheSameWorld()
        {
            string Go(Action<DomainSimulationAdapter, WorldState> way)
            {
                var adapter = Begin(out var world);
                way(adapter, world);
                return $"{world.Time.TotalMinutes} {world.PlayerGold} {adapter.CurrentSettlementKey} " + WorldStateDigest.Compute(world);
            }
            string whole = Go((adapter, world) => Assert.That(adapter.TryTravelToSettlement(Place(world, world.MainQuest.FinalDelveId).Name, out var road), Is.True, road));
            Assert.That(Go((adapter, world) =>
            {
                adapter.TryBeginTravel(world.MainQuest.FinalDelveId, out _, out _);
                ToTheEnd(adapter);
            }), Is.EqualTo(whole));
            Assert.That(Go((adapter, world) =>
            {
                adapter.TryBeginTravel(world.MainQuest.FinalDelveId, out _, out _);
                foreach (int stretch in new[] { 130, 400, 777 })
                {
                    Walk(adapter, stretch);
                    adapter.HaltJourney();
                    Assert.That(adapter.TryResumeJourney(out var road), Is.True, road);
                }
                ToTheEnd(adapter);
            }), Is.EqualTo(whole));
        }

        [Test]
        public void ACamp_TakesTimeAndNoGround_AndWhoeverWalkedAway_StartsFromThere()
        {
            var adapter = Begin(out var world);
            var friend = Resident(adapter, world, NpcRole.Sage);
            Assert.That(CompanionService.TryRecruit(world, friend.Id, friend.Position, out var reason), Is.True, reason);
            Assert.That(adapter.TryBeginTravel(world.MainQuest.FinalDelveId, out _, out var road), Is.True, road);
            Walk(adapter, 600);
            adapter.HaltJourney();
            Assert.That(adapter.GetSpawnableActors().Select(a => a.Id), Is.EqualTo(new[] { friend.Id.Value }), "the party and nobody else");
            var spot = adapter.PlayerSpot;
            int left = world.Journey.MinutesLeft;
            adapter.WaitHours(9);
            Assert.That((adapter.PlayerSpot.MetresTo(spot, world.Overland) < 1.01, world.Journey.MinutesLeft), Is.EqualTo((true, left)), "a night moves nobody");
            Assert.That(friend.Position.ChebyshevDistanceTo(Player(world).Position), Is.LessThanOrEqualTo(3));

            // Three hundred metres on foot. The old way is not gone back to, the new one starts here.
            adapter.UpdateQuestGuidancePlayerLocalPosition(new GridPosition(0, 300));
            Assert.That(adapter.HasLeftTheWay, Is.True);
            Assert.That(adapter.TryResumeJourney(out road), Is.False);
            Assert.That(road, Does.Contain("from here"));
            var plan = adapter.PlanJourney(world.MainQuest.FinalDelveId);
            Assert.That(plan.Minutes, Is.InRange(left - 5, left + 30));
            var here = adapter.PlayerSpot;
            Assert.That(adapter.TryBeginTravel(world.MainQuest.FinalDelveId, out _, out road), Is.True, road);
            Assert.That(world.Journey.Start.MetresTo(here, world.Overland), Is.LessThan(1.01));
            ToTheEnd(adapter);
            Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(world.MainQuest.FinalDelveId));
        }

        [Test]
        public void TheLargeWorld_PlansOverLandAndSea_AndTheRoadTakesWhatTheMapSaid()
        {
            var adapter = LargeWorld(out var world);
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var far = adapter.MinutesToPlaces();
            double laid = clock.Elapsed.TotalMilliseconds;
            adapter.MinutesToPlaces();
            double told = clock.Elapsed.TotalMilliseconds - laid;
            var byLand = adapter.MinutesToPlaces(byLand: true);
            TestContext.WriteLine($"{world.Overland.Width}x{world.Overland.Height}, {world.Overland.Settlements.Count} places, {far.Count} in reach, {byLand.Count} of them by land. "
                + $"Laid and told in {laid:0} ms, told again in {told:0} ms. Nearest {far.Values.Where(m => m > 0).Min() / (double)Day:0.0}, middle {far.Values.OrderBy(m => m).ElementAt(far.Count / 2) / (double)Day:0}, farthest {far.Values.Max() / (double)Day:0} days.");
            foreach (var place in world.Overland.Settlements.Where(s => far.ContainsKey(s.Id.Value) && s.Id.Value != adapter.CurrentSettlementKey))
            {
                var plan = adapter.PlanJourney(place.Id.Value);
                Assert.That(plan.Minutes, Is.EqualTo(far[place.Id.Value]), place.Name + ": the list and the way agree");
                if (plan.Minutes < Day * 60 && plan.Minutes > Day * 50) TestContext.WriteLine($"{place.Name}: {plan.Days} days, {plan.Legs.Count} tiles, {plan.Boardings} ships, {plan.Fare} gold");
            }
            var near = world.Overland.Settlements.Where(s => far.ContainsKey(s.Id.Value) && s.Id.Value != adapter.CurrentSettlementKey).OrderBy(s => far[s.Id.Value]).First();
            long began = world.Time.TotalMinutes;
            Assert.That(adapter.TryTravelToSettlement(near.Name, out var road), Is.True, road);
            Assert.That((adapter.CurrentSettlementKey, world.Time.TotalMinutes - began), Is.EqualTo((near.Id.Value, (long)far[near.Id.Value])));
        }

        [Test]
        public void AShip_IsPaidOnce_WaitedFor_AndNeverLeftAtSea()
        {
            var adapter = LargeWorld(out var world);
            var (goal, plan) = world.Overland.Settlements.Where(s => s.Id.Value != adapter.CurrentSettlementKey).Select(s => (s, adapter.PlanJourney(s.Id.Value)))
                .Where(way => way.Item2.Found && way.Item2.Boardings > 0).OrderBy(way => way.Item2.Minutes).First();
            int fare = plan.Fare;
            long began = world.Time.TotalMinutes;
            world.PlayerGold = fare - 1;
            string before = WorldStateDigest.Compute(world);
            Assert.That(adapter.TryBeginTravel(goal.Id.Value, out _, out var road), Is.False);
            Assert.That(road, Does.Contain($"costs {fare} gold and you have {fare - 1}"));
            Assert.That(WorldStateDigest.Compute(world), Is.EqualTo(before), "a refusal changes nothing");

            world.PlayerGold = fare + 50;
            Assert.That(adapter.TryBeginTravel(goal.Id.Value, out _, out road), Is.True, road);
            Assert.That(plan.Legs[0].Fare > 0 || world.PlayerGold == fare + 50, Is.True, "nothing is paid before the quay");
            int guard = 0;
            world.Journey.Events.AddRange(new[] { RoadEvents.Rider, RoadEvents.Water, RoadEvents.Fire, RoadEvents.Face }.Select(kind => $"0|{kind}|pass")); // nothing comes twice, so this road is quiet
            world.Journey.Coming = null;
            while (!world.Journey.OnBoard && guard++ < 100000) adapter.AdvanceTravelStep();
            Walk(adapter, 70);
            int paid = fare + 50 - world.PlayerGold;
            Assert.That(paid, Is.InRange(1, fare));
            Assert.That(adapter.HaltJourney(), Is.True);
            Assert.That((adapter.CurrentSettlementKey, adapter.PlaceInWords.StartsWith("on board")), Is.EqualTo((0UL, true)), adapter.PlaceInWords);

            // Nobody gets off here. Whoever has enough of it leaves the ship where it makes fast.
            var harbour = adapter.NextHarbour;
            Assert.That(harbour, Is.Not.Null);
            var elsewhere = adapter.PlanJourney(world.Overland.Settlements.First(s => s.Id.Value != goal.Id.Value && !s.Id.Equals(harbour.Id)).Id.Value);
            Assert.That(elsewhere.Refusal, Does.Contain("at sea").And.Contain(harbour.Name));
            var tired = Reload(adapter, out var other);
            tired.AbandonJourney();
            Assert.That((other.Journey.To, other.Journey.OnBoard, other.PlayerGold), Is.EqualTo((harbour.Id.Value, true, world.PlayerGold)));
            Assert.That(tired.TryResumeJourney(out road), Is.True, road);
            ToTheEnd(tired);
            Assert.That((tired.CurrentSettlementKey, other.PlayerGold), Is.EqualTo((harbour.Id.Value, world.PlayerGold)));

            // A load in the middle of the sea opens on the same ship, and it sails on without a second fare.
            var spot = adapter.PlayerSpot;
            adapter = Reload(adapter, out world);
            Assert.That((adapter.PlayerSpot.MetresTo(spot, world.Overland) < 1.01, world.Journey.OnBoard, fare + 50 - world.PlayerGold), Is.EqualTo((true, true, paid)));
            Assert.That(adapter.TryResumeJourney(out road), Is.True, road);
            Assert.That(fare + 50 - world.PlayerGold, Is.EqualTo(paid));
            ToTheEnd(adapter);
            Assert.That((adapter.CurrentSettlementKey, world.PlayerGold, world.Time.TotalMinutes - began), Is.EqualTo((goal.Id.Value, 50, (long)plan.Minutes)));
            TestContext.WriteLine($"{plan.Minutes / (double)Day:0.0} days, {plan.Boardings} ships, {fare} gold, {plan.Legs.Count(l => l.Kind == WayKind.Ship)} tiles at sea");
        }

        [TestCase(300, 0, "near")]
        [TestCase(-450, 450, "near")]
        [TestCase(600, 0, "1 km east of")]
        [TestCase(0, 1700, "2 km north of")]
        [TestCase(-9000, -9000, "13 km south-west of")]
        public void OpenLand_IsNearAPlace_OrSoFarFromIt(double east, double north, string way)
        {
            var adapter = Begin(out var world);
            var delve = Place(world, world.MainQuest.FinalDelveId);
            typeof(DomainSimulationAdapter).GetMethod("StandInOpenLand", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .Invoke(adapter, new object[] { new WorldSpot(delve.TilePosition.X, delve.TilePosition.Y, east, north) });
            Assert.That(adapter.PlaceInWords, Is.EqualTo($"open land, {way} {delve.Name}"));
        }

        /// <summary>ROAD-07: a ship that can no longer be paid is not boarded. The party stands on the quay with what it has.</summary>
        [Test]
        public void AnEmptyPurse_EndsTheWayAtTheQuay_UntilThereIsGold()
        {
            var adapter = LargeWorld(out var world);
            world.PlayerGold = 1000;
            var (goal, plan) = world.Overland.Settlements.Where(s => s.Id.Value != adapter.CurrentSettlementKey).Select(s => (s, adapter.PlanJourney(s.Id.Value)))
                .Where(way => way.Item2.Found && way.Item2.Boardings > 0 && way.Item2.Legs[0].Fare == 0).OrderBy(way => way.Item2.Minutes).First();
            int quay = plan.Legs.FindIndex(leg => leg.Fare > 0), fare = plan.Legs[quay].Fare;
            Assert.That(adapter.TryBeginTravel(goal.Id.Value, out _, out var road), Is.True, road);
            world.PlayerGold = fare - 1; // stolen on the way
            while (adapter.AdvanceTravelStep() || adapter.PassBy()) { }
            Assert.That((world.Journey.Status, world.Journey.Leg, world.Journey.Minutes, world.PlayerGold), Is.EqualTo((JourneyStatus.Halted, quay, 0, fare - 1)));
            Assert.That((adapter.PlayerSpot.X, adapter.PlayerSpot.Y), Is.EqualTo((plan.Legs[quay - 1].X, plan.Legs[quay - 1].Y)));
            string before = WorldStateDigest.Compute(world);
            Assert.That(adapter.TryResumeJourney(out road), Is.False);
            Assert.That(road, Does.Contain($"costs {fare} gold and you have {fare - 1}"));
            Assert.That(WorldStateDigest.Compute(world), Is.EqualTo(before), "to ask costs nothing");
            world.PlayerGold = 1000;
            Assert.That(adapter.TryResumeJourney(out road), Is.True, road);
            Assert.That(world.PlayerGold, Is.EqualTo(1000 - fare));
            ToTheEnd(adapter);
            Assert.That((adapter.CurrentSettlementKey, world.PlayerGold), Is.EqualTo((goal.Id.Value, 1000 - plan.Fare)));
        }

        /// <summary>ROAD-04: no road is over after fourteen days that is longer, and one that was broken off there and gone on with
        /// after a load leads to the same save as one walked without a halt.</summary>
        [TestCase(15)]
        [TestCase(105, Explicit = true)]
        public void AfterFourteenDays_NobodyHasArrived_AndALoadThere_ChangesNothing(int days)
        {
            string Go(bool broken)
            {
                var adapter = LargeWorld(out var world);
                var (to, minutes) = adapter.MinutesToPlaces().OrderBy(way => Math.Abs(way.Value - (days * Day + 600))).Select(way => (way.Key, way.Value)).First();
                Assert.That(minutes, Is.GreaterThan(14 * Day));
                world.PlayerGold = 1000;
                Assert.That(adapter.TryBeginTravel(to, out _, out var road), Is.True, road);
                Walk(adapter, 14 * Day);
                Assert.That((adapter.CurrentSettlementKey, world.Journey.IsAtGoal, world.Journey.Spent >= 14 * Day), Is.EqualTo((0UL, false, true)), "still on the road");
                adapter.ArriveAtDestination();
                Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(0UL));
                if (broken)
                {
                    if (world.Journey.Status == JourneyStatus.Event) adapter.PassBy();
                    adapter.HaltJourney();
                    adapter = Reload(adapter, out world);
                    Assert.That(adapter.TryResumeJourney(out road), Is.True, road);
                }
                ToTheEnd(adapter);
                Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(to));
                return adapter.ExportStateJson();
            }
            string whole = Go(false), halted = Go(true);
            Assert.That(halted == whole, Is.True, "first difference: " + Difference(whole, halted));
        }

        /// <summary>
        /// FRP-30E, ROAD-04 and ROAD-10: on the road nobody is asked again before something has changed, and an undisturbed
        /// night is written down at once. The same road with everybody stirred in every single minute is the plain clock,
        /// and it has to lead to the same save, letter for letter: gold, meals, people, deaths, news, quests and dice.
        /// </summary>
        [TestCase(1)]
        [TestCase(7)]
        [TestCase(15, Explicit = true)]
        [TestCase(55, Explicit = true)]
        [TestCase(105, Explicit = true)]
        [TestCase(122, Explicit = true)]
        public void TheQuickClock_AndThePlainOne_LeadToTheSameWorld(int days)
        {
            (string Save, double Seconds, int Minutes) Go(bool plain)
            {
                var adapter = LargeWorld(out var world);
                var net = RoadNetwork.Of(world.Overland);
                var (from, to, byLand, minutes) = world.Overland.Settlements.SelectMany(s => new[] { false, true }.SelectMany(land => net.Reach(new WorldSpot(s.TilePosition.X, s.TilePosition.Y), world.Time.TotalMinutes, land)
                    .Select(way => (s.Id, way.Key, land, way.Value)))).OrderBy(way => Math.Abs(way.Value - days * Day)).First();
                typeof(DomainSimulationAdapter).GetMethod("EnterSettlement", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(adapter, new object[] { from });
                world.PlayerGold = 1000;
                long began = world.Time.TotalMinutes;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                Assert.That(adapter.TryBeginTravel(to, out _, out var road, byLand), Is.True, road);
                var journey = world.Journey;
                int lost = 0;
                while (!journey.IsAtGoal)
                {
                    if (plain) foreach (var actor in world.Actors.Records) actor.Stir();
                    if (adapter.AdvanceTravelStep(plain ? 1 : JourneyRules.StretchMinutes) || journey.IsAtGoal) continue;
                    int left = journey.MinutesLeft;
                    Assert.That(adapter.PassBy(), Is.True);
                    lost += journey.MinutesLeft - left;
                }
                adapter.ArriveAtDestination();
                Assert.That(world.Time.TotalMinutes - began, Is.EqualTo(journey.Legs.Sum(leg => leg.Wait + leg.Minutes) + lost), "every minute is one of the road or one that was lost on it");
                if (journey.Events.Count == 0) Assert.That(world.Time.TotalMinutes - began, Is.EqualTo(minutes), "and the map had said so");
                return (adapter.ExportStateJson(), clock.Elapsed.TotalSeconds, minutes);
            }
            var quick = Go(false);
            var slow = Go(true);
            TestContext.WriteLine($"{quick.Minutes / (double)Day:0.0} days: {quick.Seconds:0.0} s, minute by minute {slow.Seconds:0.0} s, a save of {quick.Save.Length / 1024} KB");
            Assert.That(quick.Save == slow.Save, Is.True, "first difference: " + Difference(quick.Save, slow.Save));
        }

        internal static string Difference(string a, string b)
        {
            int at = 0;
            while (at < a.Length && at < b.Length && a[at] == b[at]) at++;
            string Near(string text) => text.Substring(Math.Max(0, at - 200), Math.Min(320, text.Length - Math.Max(0, at - 200)));
            return a == b ? "none" : Near(a) + "\n--- against ---\n" + Near(b);
        }

        [Test]
        public void AnOlderSave_StandsInItsTown_AndADamagedRoad_LeavesThePartyWhereItWas()
        {
            var adapter = Begin(out var world);
            ulong home = adapter.CurrentSettlementKey;
            string old = Regex.Replace(adapter.ExportStateJson(), "\"schemaVersion\": 4", "\"schemaVersion\": 3");
            old = Regex.Replace(old, "\\s*\"(?:inOpenLand|openLandX|openLandY|journey)\": (?:false|0|null),", string.Empty);
            Assert.That(old, Does.Not.Contain("openLand"));
            DomainSimulationAdapter Open(string json, out WorldState opened)
            {
                opened = new WorldFactory().Create(roomSeed: 7);
                var later = new DomainSimulationAdapter(opened);
                later.RestoreStateJson(json);
                return later;
            }
            Assert.That(Open(old, out var past).CurrentSettlementKey, Is.EqualTo(home));
            Assert.That((past.OpenLand, past.Journey), Is.EqualTo(((GridPosition?)null, (Journey)null)), "no road and no fare is made up for it");

            adapter.TryBeginTravel(world.MainQuest.FinalDelveId, out _, out _);
            Walk(adapter, 500);
            adapter.HaltJourney();
            var spot = adapter.PlayerSpot;
            var torn = Open(Regex.Replace(adapter.ExportStateJson(), "(\"legX\": \\[\\s*)\\d+", "${1}3"), out var hurt);
            Assert.That((hurt.Journey, torn.PlayerSpot.MetresTo(spot, hurt.Overland) < 1.01), Is.EqualTo(((Journey)null, true)));
            Assert.That(torn.PlanJourney(hurt.MainQuest.FinalDelveId).Found, Is.True, "a new plan is offered from there");
        }
    }
}
#endif
