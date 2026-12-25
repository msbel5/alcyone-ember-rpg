#if UNITY_EDITOR
using System;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Overland
{
    /// <summary>FRP-36A, MEET-04: what the map foretells is what the road takes, a halt changes nothing by itself, and a ship
    /// waits for nobody.</summary>
    public sealed class RoadClockTests
    {
        private const int Day = 1440;

        private static DomainSimulationAdapter World(out WorldState world)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            adapter.AdvanceTick(0);
            world.PlayerGold = 5000;
            return adapter;
        }

        private static DomainSimulationAdapter Reload(DomainSimulationAdapter adapter, out WorldState world)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            var later = new DomainSimulationAdapter(world);
            later.RestoreStateJson(adapter.ExportStateJson());
            later.AdvanceTick(adapter.TickIndex);
            return later;
        }

        private static void Pass(DomainSimulationAdapter adapter, int minutes) => adapter.AdvanceTick(adapter.TickIndex + minutes);

        private static void WaitUntil(DomainSimulationAdapter adapter, WorldState world, int minuteOfDay)
            => Pass(adapter, (int)((minuteOfDay - world.Time.TotalMinutes % Day + Day) % Day));

        private static void Provide(WorldState world, int meals)
        {
            foreach (var item in world.PlayerInventory.Items.Where(item => PackConsumable(item)).ToList()) world.PlayerInventory.TryRemoveStackable(item.TemplateId, item.Quantity);
            if (meals > 0) world.PlayerInventory.TryAdd(new InventoryItem(new ItemId(990_001), "rye_bread", "Rye Bread", meals));
        }

        private static bool PackConsumable(InventoryItem item) => EmberCrpg.Simulation.Inventory.PackConsumable.For(item.TemplateId).IsFood;

        private static ActorRecord Friend(WorldState world)
        {
            var friend = world.Actors.Records.First(actor => actor.Role == ActorRole.Talker && actor.IsAlive && !CompanionService.IsCompanion(world, actor.Id));
            friend.MoveTo(world.Actors.FirstByRole(ActorRole.Player).Position);
            Assert.That(CompanionService.TryRecruit(world, friend.Id, null, out var why, 1000), Is.True, why);
            return friend;
        }

        /// <summary>Five in the morning and six hours: one meal each. Seven and six hours: none. Exactly six: the start is not
        /// counted, the arrival is.</summary>
        [TestCase(5 * 60, 360, 1)]
        [TestCase(7 * 60, 360, 0)]
        [TestCase(6 * 60, 360, 0)]
        [TestCase(6 * 60 - 1, 1, 1)]
        [TestCase(6 * 60, Day, 1)]
        [TestCase(7 * 60, Day, 1)]
        [TestCase(5 * 60, Day + 120, 2)]
        [TestCase(23 * 60, 8 * 60, 1)]
        public void TheMapForetellsTheMeals_AndTheRoadTakesThem(int start, int minutes, int mornings)
        {
            var adapter = World(out var world);
            Friend(world);
            var to = adapter.MinutesToPlaces(byLand: true).Where(way => way.Value > 6 * Day).OrderBy(way => way.Value).First().Key;
            WaitUntil(adapter, world, start);
            Provide(world, 40);
            string told = adapter.ProvisionsFor(minutes);
            if (mornings == 0) Assert.That(told, Is.Null);
            else Assert.That(told, Does.StartWith($"Provisions: 40 meals for {mornings * 2}."));

            Assert.That(adapter.TryBeginTravel(to, out _, out var road, byLand: true), Is.True, road);
            for (int gone = 0; gone < minutes;)
            {
                long before = world.Time.TotalMinutes;
                if (world.Journey.Status == JourneyStatus.Event) adapter.PassBy();
                adapter.AdvanceTravelStep(minutes - gone);
                gone += (int)(world.Time.TotalMinutes - before);
            }
            Assert.That(40 - JourneyRules.Meals(world), Is.EqualTo(mornings * 2), "eaten on the way");
        }

        [Test]
        public void TheFirstMorningOfTheWorld_CountsToo()
        {
            var adapter = World(out var world);
            Provide(world, 5);
            world.Time = new GameTime(5 * 60);
            Assert.That(adapter.ProvisionsFor(120), Does.StartWith("Provisions: 5 meals for 1."));
            world.Time = new GameTime(0);
            Assert.That(adapter.ProvisionsFor(Day), Does.StartWith("Provisions: 5 meals for 1."));
        }

        /// <summary>Halt and go on, with no minute between: what is still to come stays, at its minute and with its person.</summary>
        [TestCase(RoadEvents.Rider, 13 * 60)]
        [TestCase(RoadEvents.Fire, 22 * 60)]
        [TestCase(RoadEvents.Water, 22 * 60)]
        public void AHaltWithoutAMinute_ChangesNothing(string kind, int hour)
        {
            var adapter = OnTheRoadBefore(kind, hour, out var world);
            var journey = world.Journey;
            var settled = (journey.Coming, journey.ComingAt, journey.Leg, journey.Minutes, journey.Spent, journey.MinutesLeft, world.PlayerGold, world.Time.TotalMinutes);
            for (int again = 0; again < 4; again++)
            {
                Assert.That(adapter.HaltJourney(), Is.True);
                if (again == 2) adapter = Reload(adapter, out world);
                Assert.That(adapter.TryResumeJourney(out var road), Is.True, road);
                journey = world.Journey;
                Assert.That((journey.Coming, journey.ComingAt, journey.Leg, journey.Minutes, journey.Spent, journey.MinutesLeft, world.PlayerGold, world.Time.TotalMinutes), Is.EqualTo(settled), "after halt " + again);
                adapter.AdvanceTravelStep(1);
                settled = (settled.Coming, settled.ComingAt, settled.Leg, settled.Minutes + 1, settled.Spent + 1, settled.MinutesLeft - 1, settled.PlayerGold, settled.TotalMinutes + 1);
            }
        }

        // On a stretch with that ahead of it in two or three hours.
        private static DomainSimulationAdapter OnTheRoadBefore(string kind, int hour, out WorldState world)
        {
            var adapter = World(out world);
            WaitUntil(adapter, world, hour - 180);
            Assert.That(adapter.TryBeginTravel(adapter.MinutesToPlaces(byLand: true).OrderByDescending(way => way.Value).First().Key, out _, out var road, byLand: true), Is.True, road);
            world.Journey.Coming = kind;
            world.Journey.ComingAt = 180;
            return adapter;
        }

        /// <summary>A night beside the road is no other road: the rider comes the next day, and it is the same rider.</summary>
        [Test]
        public void ANightAtTheHalt_BringsTheSameLater()
        {
            var adapter = OnTheRoadBefore(RoadEvents.Rider, 16 * 60, out var world);
            Assert.That(adapter.HaltJourney(), Is.True);
            Pass(adapter, 9 * 60); // the hour of the meeting is now deep in the night
            Assert.That(adapter.TryResumeJourney(out var road), Is.True, road);
            Assert.That(world.Journey.Coming, Is.EqualTo(RoadEvents.Rider), "nothing is lost by a night");
            while (world.Journey.Status == JourneyStatus.Underway && world.Journey.Leg < 2) adapter.AdvanceTravelStep();
            Assert.That(world.Journey.Waiting, Is.EqualTo(RoadEvents.Rider));
            Assert.That(world.Time.Hour, Is.InRange(7, 17), "a rider without a horse is met by day");
        }

        // A harbour with a ship that leaves in some days, and the party on its quay with the passage paid.
        private static DomainSimulationAdapter OnTheQuay(out WorldState world, out ulong goal, int friends = 0)
        {
            var adapter = World(out world);
            var net = RoadNetwork.Of(world.Overland);
            var tiles = world.Overland.Settlements.ToDictionary(place => place.Id.Value, place => place.TilePosition);
            foreach (var place in world.Overland.Settlements.OrderBy(place => place.Id.Value))
            {
                var spot = new WorldSpot(place.TilePosition.X, place.TilePosition.Y);
                foreach (ulong to in net.Reach(spot, world.Time.TotalMinutes).Keys.OrderBy(id => id))
                {
                    var plan = net.Plan(spot, new SettlementId(to), world.Time.TotalMinutes);
                    if (!plan.Found || plan.Legs.Count < 2 || plan.Legs[0].Fare == 0 || plan.Legs[0].Wait < 600) continue;
                    typeof(DomainSimulationAdapter).GetMethod("EnterSettlement", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(adapter, new object[] { place.Id });
                    for (int i = 0; i < friends; i++) Friend(world);
                    Assert.That(adapter.TryBeginTravel(to, out _, out var road), Is.True, road);
                    goal = to;
                    return adapter;
                }
            }
            Assert.Fail("no harbour in this world");
            goal = 0UL;
            return adapter;
        }

        [Test]
        public void TheShip_LeavesOnItsDay_WhateverThePartyDoesOnLand()
        {
            var adapter = OnTheQuay(out var world, out _);
            var journey = world.Journey;
            int gold = world.PlayerGold;
            long leaves = world.Time.TotalMinutes + journey.Now.Wait - journey.Minutes;
            Assert.That(adapter.HaltJourney(), Is.True);
            Pass(adapter, 300); // five hours in the harbour town, and still in time
            Assert.That(adapter.TryResumeJourney(out var road), Is.True, road);
            Assert.That(world.Time.TotalMinutes + journey.Now.Wait - journey.Minutes, Is.EqualTo(leaves), "the same ship at the same minute");
            Assert.That((world.PlayerGold, road), Is.EqualTo((gold, (string)null)), "paid once, and nothing to tell");

            // Too late for it. The passage is good for the next one.
            Assert.That(adapter.HaltJourney(), Is.True);
            Pass(adapter, (int)(leaves - world.Time.TotalMinutes) + 90);
            var line = RoadNetwork.Of(world.Overland).LineFrom(journey.Start.X, journey.Start.Y, journey.Legs, 0);
            int next = RoadNetwork.WaitFor(line, world.Time.TotalMinutes);
            Assert.That(adapter.TryResumeJourney(out road), Is.True, road);
            Assert.That(road, Does.Contain("left without you").And.Contain("still good"));
            Assert.That(journey.Now.Wait - journey.Minutes, Is.EqualTo(next));
            Assert.That(world.PlayerGold, Is.EqualTo(gold), "no second fare");
            adapter = Reload(adapter, out world);
            while (!world.Journey.OnBoard && world.Journey.Status == JourneyStatus.Underway) adapter.AdvanceTravelStep();
            if (world.Journey.Status == JourneyStatus.Event) adapter.PassBy();
            Assert.That(world.Time.TotalMinutes % Day, Is.EqualTo((leaves % Day)).Within(10), "it leaves in the morning, as ever");
        }

        [Test]
        public void MorePeople_CostMore_OnlyAfterAYes_AndFewerGetTheirMoneyBack()
        {
            var adapter = OnTheQuay(out var world, out _);
            int seat = world.Journey.Now.Fare, gold = world.PlayerGold;
            Assert.That(adapter.HaltJourney(), Is.True);
            var friend = Friend(world);
            Assert.That(adapter.MoreForThePassage, Is.EqualTo(seat));
            string before = adapter.ExportStateJson();
            Assert.That(adapter.TryResumeJourney(out var road), Is.False);
            Assert.That(road, Does.Contain(seat + " gold more"));
            Assert.That(adapter.ExportStateJson(), Is.EqualTo(before), "a no changes nothing");
            Assert.That(adapter.TryResumeJourney(out road, agreed: true), Is.True, road);
            Assert.That((world.PlayerGold, world.Journey.Now.Fare, adapter.MoreForThePassage), Is.EqualTo((gold - seat, seat * 2, 0)));
            Assert.That(adapter.HaltJourney(), Is.True);
            Assert.That(adapter.TryResumeJourney(out road, agreed: true), Is.True, road);
            Assert.That(world.PlayerGold, Is.EqualTo(gold - seat), "once");
            Assert.That(adapter.HaltJourney(), Is.True);
            world.CompanionIds.Remove(friend.Id);
            Assert.That(adapter.TryResumeJourney(out road), Is.True, road);
            Assert.That((world.PlayerGold, world.Journey.Now.Fare), Is.EqualTo((gold, seat)));
            Assert.That(road, Does.Contain(seat + " gold back"));
        }
    }
}
#endif
