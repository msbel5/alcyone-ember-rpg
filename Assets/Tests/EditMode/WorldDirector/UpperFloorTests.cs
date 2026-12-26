#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.WorldDirector
{
    /// <summary>FRP-41, 41C-3 and the rules of NIGHT-02: the inn and the temple of a new world have a floor one walks up to, and
    /// what is up there belongs up there.</summary>
    public sealed class UpperFloorTests
    {
        [Test]
        public void EveryInnAndTemple_HasAStair_ThatLeadsToEveryBed([Values(7u, 703503887u)] uint seed)
        {
            var world = GrownTownTests.World(seed);
            var map = GrownTownTests.Map(world, OverlandMap.DryTowns);
            int inns = 0, temples = 0, beds = 0, without = 0;
            foreach (var place in map.Settlements.Where(place => place.Kind != SettlementKind.Dungeon).Take(40))
            {
                var plan = TownPlan.Of(map, place.Id);
                var walls = new BlockedCellSet();
                plan.BlockWalls(default, walls);
                walls.Ways = new WayFields(walls, default, (int)plan.Layout.GroundRadius + 14);
                IWorldNavigability town = new WorldState { Blocked = walls };
                foreach (int house in new[] { plan.Tavern, plan.Temple }.Where(house => house >= 0))
                {
                    if (house == plan.Tavern) inns++; else temples++;
                    int upper = plan.UpperOf(house);
                    if (upper < 0) { without++; continue; }
                    Assert.That((plan.GroundOf(upper), plan.UseOf(upper), plan.IsPublic(upper), plan.HasCounter(upper)), Is.EqualTo((house, HouseUse.Upstairs, true, false)));
                    Assert.That(plan.Room(house).Count, Is.GreaterThanOrEqualTo(4), "there is still a floor below");
                    Assert.That(plan.Berths(upper).Count, Is.EqualTo(3), place.Name);
                    foreach (var berth in plan.Berths(upper))
                    {
                        beds++;
                        var at = plan.Doorstep(house);
                        float high = 0f;
                        int steps = 0, onTheStair = 0;
                        while (!at.Equals(berth.Beside))
                        {
                            var next = MovementService.RouteToward(at, berth.Beside, town);
                            Assert.That(next.Moved && steps++ < 60, Is.True, $"{place.Name}: no way from {at} to the bed at {berth.Beside}");
                            Assert.That(System.Math.Max(System.Math.Abs(next.Position.X - at.X), System.Math.Abs(next.Position.Y - at.Y)), Is.EqualTo(1), "one cell at a time, also onto the stair");
                            at = next.Position;
                            float now = plan.HeightOf(at);
                            Assert.That(now - high, Is.InRange(-0.01f, 1f), "it goes up step by step");
                            if (now > 0.1f && now < HouseStair.Storey - 0.1f) onTheStair++;
                            high = now;
                        }
                        Assert.That((high, onTheStair), Is.EqualTo((HouseStair.Storey, HouseStair.Cells)));
                        var back = MovementService.RouteToward(at, plan.Doorstep(house), town);
                        Assert.That(back.Moved, Is.True, "and down again");
                    }
                    Assert.That(Sight.Clear(town, plan.Room(house)[0], plan.Room(house)[0].On(1)), Is.False, "nobody looks through the ceiling");
                }
                Assert.That(plan.Buildings.Select(house => house.Address).Distinct().Count(), Is.EqualTo(plan.Buildings.Count));
            }
            TestContext.WriteLine($"seed {seed}: {inns} inns and {temples} temples, {without} without a stair, {beds} beds upstairs");
            Assert.That((inns > 5, without), Is.EqualTo((true, 0)));

            var older = GrownTownTests.Map(world, OverlandMap.GrownTowns);
            Assert.That(older.Settlements.SelectMany(place => TownPlan.Of(older, place.Id)?.Buildings ?? new List<BuildingPlacement>()).All(house => house.Stair == 0 && house.Floor == 0), Is.True, "an older world keeps its houses");
        }

        private static (float X, float Z) Metres(DomainSimulationAdapter adapter, GridPosition cell) => (cell.X, cell.Y);

        private static int Upper(DomainSimulationAdapter adapter, int house) => adapter.Town.Plan.UpperOf(house);

        [Test]
        public void WhatIsUpstairs_IsOutOfReachFromBelow()
        {
            var adapter = Begin(out var world);
            var plan = adapter.Town.Plan;
            int upper = Upper(adapter, plan.Tavern);
            Assert.That(upper, Is.GreaterThanOrEqualTo(0));
            foreach (var kind in new[] { FixtureKind.Chest, FixtureKind.Bed, FixtureKind.Table })
            {
                var thing = TownThings.OfHouse(adapter.Town, upper).First(one => one.Id.Kind == kind);
                var beside = plan.Room(upper).OrderBy(cell => (cell.X - thing.X) * (cell.X - thing.X) + (cell.Y - thing.Z) * (cell.Y - thing.Z)).First();
                adapter.StandAt(beside.X, beside.Y);
                Assert.That((adapter.Hands.House, adapter.Reaches(thing.Id)), Is.EqualTo((plan.Tavern, false)), $"{kind} through the ceiling");
                adapter.StandAt(beside.X, beside.Y, HouseStair.Storey + 0.06f);
                Assert.That((adapter.Hands.House, adapter.Hands.Floor, adapter.Reaches(thing.Id)), Is.EqualTo((upper, 1, true)), $"{kind} from beside it");
                Assert.That(TownThings.Near(adapter.Hands).All(near => near.House == upper), Is.True, "and nothing of the taproom");
            }
            // Its chest is filled as one of the house, and belongs to its people.
            var chest = TownThings.OfHouse(adapter.Town, upper).First(one => one.Id.Kind == FixtureKind.Chest);
            Assert.That(Household.Of(world, adapter.Town, upper).Select(person => person.Id), Is.EqualTo(Household.Of(world, adapter.Town, plan.Tavern).Select(person => person.Id)).And.Not.Empty);
            Assert.That(DeedNames.Of(adapter.Hands, chest), Does.Contain("tavern"));
            Assert.That(TownThings.OfHouse(adapter.Town, plan.Tavern).Any(TownThings.IsGuestBed), Is.False, "the beds of this inn are up there");

            // A thing laid down upstairs lies upstairs, also after a load.
            var beds = plan.Room(upper)[0];
            adapter.StandAt(beds.X, beds.Y, HouseStair.Storey + 0.06f);
            var item = new Domain.Inventory.InventoryItem(world.MintItem(), "candle", "Candle", 1);
            Assert.That(world.PlayerInventory.TryAdd(item), Is.True);
            adapter.Do(new DeedCommand(Deed.Drop, default, item.Id));
            var lies = world.LooseItems.Single();
            Assert.That(lies.Y, Is.EqualTo(HouseStair.Storey).Within(0.01f));
            Assert.That(LooseItemRules.IsInReach(adapter.Hands, lies), Is.True);
            adapter = Reload(adapter, out world);
            adapter.StandAt(beds.X, beds.Y);
            Assert.That(LooseItemRules.IsInReach(adapter.Hands, world.LooseItems.Single()), Is.False);
        }

        [Test]
        public void TheKeeperSleepsUpstairs_AndComesDownInTheMorning()
        {
            var adapter = Begin(out var world);
            var plan = adapter.Town.Plan;
            var keeper = Resident(adapter, world, NpcRole.Innkeeper);
            var centre = adapter.Town.Centre;
            Assert.That((keeper.Home.Floor, keeper.DayAnchor.Floor), Is.EqualTo((1, 0)));
            Assert.That(plan.BerthBeside(keeper.Home.Translate(-centre.X, -centre.Y)), Is.Not.Null);
            var seen = new HashSet<int>();
            for (int minute = 0; minute < 24 * 60 && keeper.ActionState.CurrentAction != ActorActionType.Sleep; minute++)
            {
                adapter.AdvanceTick(adapter.TickIndex + 1);
                if (keeper.Position.Floor == 1) seen.Add((int)(plan.HeightOf(keeper.Position.Translate(-centre.X, -centre.Y)) * 10f));
            }
            Assert.That((keeper.ActionState.CurrentAction, keeper.Position), Is.EqualTo((ActorActionType.Sleep, keeper.Home)));
            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(3), "they were seen on the stair: " + string.Join(", ", seen));
            Assert.That(adapter.TryReadActor(keeper.Id, out var view) && view.WorldPosition.y > 2.8f && view.Bed != null, Is.True, "and lie up there in the scene");

            adapter = Reload(adapter, out world);
            keeper = Resident(adapter, world, NpcRole.Innkeeper);
            Assert.That((keeper.Position.Floor, keeper.Home.Floor, keeper.ActionState.CurrentAction), Is.EqualTo((1, 1, ActorActionType.Sleep)), "a load in the night finds them in bed");
            adapter.StandAt(plan.Room(plan.Tavern)[0].X, plan.Room(plan.Tavern)[0].Y);
            Assert.That(adapter.HostOf(plan.Tavern, out _), Is.SameAs(keeper), "they get up for a late guest");
            for (int minute = 0; minute < 12 * 60 && !(world.Time.Hour >= 8 && world.Time.Hour < 20 && keeper.Position.Floor == 0); minute++) adapter.AdvanceTick(adapter.TickIndex + 1);
            Assert.That((keeper.Position.Floor, world.Time.Hour), Is.EqualTo((0, 8)).Or.EqualTo((0, 9)));
        }

        // The town they live in is walked as open ground while the player is elsewhere, with a wood round the player or without.
        [Test]
        public void InATownNobodySees_OneComesDownFirst_AndGoesUpLast([Values(false, true)] bool wood)
        {
            var world = new WorldState();
            if (wood) world.Blocked.Plant(cell => cell.X == 3 && cell.Y == 3, default, 100);
            GridPosition bed = new GridPosition(6, 7, 1), work = new GridPosition(-4, 2), at = work;
            var floors = new List<int>();
            for (int i = 0; i < 40 && !at.Equals(bed); i++) floors.Add((at = MovementService.RouteToward(at, bed, world.NavView).Position).Floor);
            Assert.That((at, floors.Count(floor => floor == 1)), Is.EqualTo((bed, 1)), "up only where the bed is");
            Assert.That(MovementService.RouteToward(at, work, world.NavView).Position, Is.EqualTo(bed.On(0)), "and down before a step over the street");
            for (int i = 0; i < 40 && !at.Equals(work); i++) at = MovementService.StepToward(at, work, world.NavView);
            Assert.That(at, Is.EqualTo(work));
        }

        [Test]
        public void ByDay_TheKeeperIsDownstairs()
        {
            var adapter = Begin(out var world);
            var keeper = Resident(adapter, world, NpcRole.Innkeeper);
            var day = new System.Text.StringBuilder();
            int below = 0, minutes = 0;
            bool lateLight = false, nightLight = false;
            for (int minute = 0; minute < 26 * 60; minute++)
            {
                adapter.AdvanceTick(adapter.TickIndex + 1);
                if (world.Time.Hour == 21 && world.Time.Minute == 30) lateLight = adapter.LitHouses().Contains(adapter.Town.Plan.Tavern);
                if (world.Time.Hour == 1 && world.Time.Minute == 0) nightLight = adapter.LitHouses().Contains(adapter.Town.Plan.Tavern);
                if (world.Time.Hour >= 7 && world.Time.Hour < NeedConsumptionSystem.NightStartHour)
                {
                    minutes++;
                    if (keeper.Position.Floor == 0) below++;
                }
                if (minute % 30 == 0) day.Append($"{world.Time.Hour:00}:{world.Time.Minute:00} floor {keeper.Position.Floor} {keeper.ActionState.CurrentAction} hunger {keeper.Needs.Hunger.Value}; ");
            }
            TestContext.WriteLine($"{below} of {minutes} working minutes below. {day}");
            Assert.That(below, Is.GreaterThan(minutes * 8 / 10));
            Assert.That((lateLight, nightLight), Is.EqualTo((true, false)), "the lamp in the taproom burns till the town goes to bed");
        }

        [Test]
        public void WhoeverLooksForABedBelow_IsToldWhereTheyAre()
        {
            var adapter = Begin(out _);
            var room = adapter.Town.Plan.Room(adapter.Town.Plan.Tavern)[0];
            adapter.StandAt(room.X, room.Y);
            Assert.That(adapter.ConsultFate("I lie down in the bed."), Is.EqualTo("The beds of this house are upstairs."));
        }

        [Test]
        public void NobodyIsHealedThroughTheCeiling()
        {
            var adapter = Begin(out var world);
            var plan = adapter.Town.Plan;
            int below = plan.Temple, upper = Upper(adapter, below);
            var centre = adapter.Town.Centre;
            var healer = Household.Of(world, adapter.Town, below).First(person => HouseServices.RankOf(HouseUse.Temple, Residents.SeedOf(world, person.Id).Role) == 0);
            foreach (var other in Household.Of(world, adapter.Town, below).Where(person => person != healer)) other.MoveTo(centre.Translate(40, 40));
            healer.ApplyActionState(default);
            healer.MoveTo(centre.Plus(plan.Room(upper)[0]));
            Hurt(Player(world), 3);
            world.PlayerGold = 100;
            var low = plan.Room(below)[0];
            adapter.StandAt(low.X, low.Y);
            Assert.That(adapter.TryTempleHeal(), Does.Contain("is upstairs"));
            Assert.That((world.PlayerGold, Player(world).Vitals.Health.Current), Is.EqualTo((100, 3)));
            var high = plan.Room(upper)[1];
            adapter.StandAt(high.X, high.Y, HouseStair.Storey + 0.06f);
            Assert.That(adapter.TryTempleHeal(), Does.Contain("mends your wounds"));
            Assert.That(Player(world).Vitals.Health.Current, Is.EqualTo(Player(world).Vitals.Health.Max));
        }
    }
}
#endif
