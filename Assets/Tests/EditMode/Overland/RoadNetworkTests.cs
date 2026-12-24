using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.Worldgen;
using NUnit.Framework;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Tests.EditMode.Overland
{
    /// <summary>FRP-30B, ROAD-01 and the planning half of ROAD-06 and 07: the fastest way over a small map drawn by hand and over real worlds.</summary>
    public sealed class RoadNetworkTests
    {
        private const int Day = RoadNetwork.DayMinutes;

        // . plain, f forest, s swamp, d desert, ^ mountain, ~ water, a digit a town with that id on a plain
        private static OverlandMap Draw(params string[] rows)
        {
            var tiles = new List<RegionTile>();
            var places = new List<OverlandSettlement>();
            for (int y = 0; y < rows.Length; y++)
                for (int x = 0; x < rows[y].Length; x++)
                {
                    char c = rows[y][x];
                    var here = new List<SettlementId>();
                    if (char.IsDigit(c))
                    {
                        here.Add(new SettlementId((ulong)(c - '0')));
                        places.Add(new OverlandSettlement(here[0], SettlementKind.Town, new GridPosition(x, y), "Town " + c, "test"));
                    }
                    var biome = c == 'f' ? BiomeKind.Forest : c == 's' ? BiomeKind.Swamp : c == 'd' ? BiomeKind.Desert : c == '^' ? BiomeKind.Mountain : c == '~' ? BiomeKind.Coast : BiomeKind.Plains;
                    tiles.Add(new RegionTile(x, y, new RegionId(1), biome, here, 1u));
                }
            return new OverlandMap(rows[0].Length, rows.Length, tiles, places);
        }

        private static RoadNetwork Net(string[] rows, params (ulong, ulong)[] built) => Net(rows, Draw(rows), built);
        private static RoadNetwork Net(string[] rows, OverlandMap map, params (ulong, ulong)[] built) => new RoadNetwork(map, (x, y) => rows[y][x] != '~', (x, y) => 0d,
            built.Select(pair => (new SettlementId(pair.Item1), new SettlementId(pair.Item2))).ToList());

        private static string Way(RoutePlan plan) => string.Join(" ", plan.Legs.Select(leg => $"{leg.X},{leg.Y}{(leg.Kind == WayKind.Ship ? "~" : leg.Kind == WayKind.Road ? "=" : "")}"));

        [Test]
        public void ARoadRoundTheMountains_BeatsNothing_AndAPassIsOnlyCrossedOnItsRoad()
        {
            // The straight way leads over a mountain. History never cut a pass there, so the road goes round it.
            string[] rows = { "............", ".1.^.2......", "...^........", "...^........", "............", "........3..." };
            var net = Net(rows, (1, 3));
            var plan = net.Plan(new WorldSpot(1, 1), new SettlementId(2), 0);
            Assert.That(plan.Found, Is.True, plan.Refusal);
            foreach (var leg in plan.Legs) Assert.That(rows[leg.Y][leg.X], Is.Not.EqualTo('^').Or.Matches<char>(_ => net.HasRoad(leg.X, leg.Y)), Way(plan));
            TestContext.WriteLine($"{Way(plan)}: {plan.Minutes / (double)Day:0.00} days");
        }

        [Test]
        public void ASlantingStep_NeverSlipsBetweenTwoCorners()
        {
            string[] rows = { "~~~~~~", "~1.~~~", "~..~~~", "~~~.2~", "~~~..~", "~~~~~~" };
            var plan = Net(rows).Plan(new WorldSpot(1, 1), new SettlementId(2), 0, byLand: true);
            Assert.That(plan.Found, Is.False, Way(plan));
            Assert.That(plan.Refusal, Does.Contain("Town 2"));
        }

        [Test]
        public void TheAnswer_IsThatOfAPlainSearch_OverEveryStep([Values(1, 2, 3, 4, 5, 6, 7, 8)] int seed)
        {
            var dice = new System.Random(seed);
            const string ground = "....ffssd^~~";
            var rows = Enumerable.Range(0, 14).Select(_ => new string(Enumerable.Range(0, 22).Select(__ => ground[dice.Next(ground.Length)]).ToArray()).ToCharArray()).ToArray();
            for (int i = 1; i <= 9; i++) rows[dice.Next(14)][dice.Next(22)] = (char)('0' + i);
            var drawn = rows.Select(row => new string(row)).ToArray();
            var map = Draw(drawn);
            var net = Net(drawn, map, (1, 2), (3, 4));
            foreach (var from in map.Settlements)
            {
                var best = Relax(net, map, from);
                var all = net.Reach(new WorldSpot(from.TilePosition.X, from.TilePosition.Y), 0);
                foreach (var to in map.Settlements)
                {
                    if (to == from) continue;
                    var plan = net.Plan(new WorldSpot(from.TilePosition.X, from.TilePosition.Y), to.Id, 0);
                    long wanted = best[to.TilePosition.Y * map.Width + to.TilePosition.X];
                    Assert.That(plan.Found ? plan.Minutes : long.MaxValue, Is.EqualTo(wanted), $"{from.Name} to {to.Name}: {plan.Refusal} {Way(plan)}");
                    Assert.That(all.TryGetValue(to.Id.Value, out int told) ? told : long.MaxValue, Is.EqualTo(wanted), "the list on the map says the same");
                    int x = from.TilePosition.X, y = from.TilePosition.Y;
                    foreach (var leg in plan.Legs)
                    {
                        int dx = Math.Abs(WorldSpot.Wrap(leg.X - x + 1, map.Width) - 1);
                        Assert.That(Math.Max(dx, Math.Abs(leg.Y - y)), Is.EqualTo(1), "one tile at a time: " + Way(plan));
                        (x, y) = (leg.X, leg.Y);
                    }
                    Assert.That((x, y), plan.Found ? Is.EqualTo((to.TilePosition.X, to.TilePosition.Y)) : Is.EqualTo((from.TilePosition.X, from.TilePosition.Y)));
                    Assert.That(Way(net.Plan(new WorldSpot(from.TilePosition.X, from.TilePosition.Y), to.Id, 0)), Is.EqualTo(Way(plan)), "and always the same way");
                }
            }
        }

        // The slow and simple search: try every step from every tile until nothing gets better. It asks the network only for single steps.
        private static long[] Relax(RoadNetwork net, OverlandMap map, OverlandSettlement from)
        {
            var best = Enumerable.Repeat(long.MaxValue, map.Width * map.Height).ToArray();
            best[from.TilePosition.Y * map.Width + from.TilePosition.X] = 0;
            for (bool better = true; better;)
            {
                better = false;
                for (int at = 0; at < best.Length; at++)
                {
                    if (best[at] == long.MaxValue) continue;
                    foreach (var (to, minutes) in net.StepsFrom(at % map.Width, at / map.Width, best[at]))
                        if (best[at] + minutes < best[to]) { best[to] = best[at] + minutes; better = true; }
                }
            }
            return best;
        }

        [Test]
        public void Ships_SailFromQuayToQuay_OnTheirDay_AndTheirPriceIsNamed()
        {
            string[] rows = { "~~~~~~~~~~", "~.1~~~~2.~", "~..~~~~..~", "~3~~~~~~~~", "~~~~~~~~~~" };
            var net = Net(rows);
            var plan = net.Plan(new WorldSpot(2, 1), new SettlementId(2), 0, travellers: 3);
            Assert.That(plan.Found, Is.True, plan.Refusal);
            Assert.That(plan.Legs.Select(leg => rows[leg.Y][leg.X]).Take(plan.Legs.Count - 1), Is.All.EqualTo('~'), "no ship sails over land: " + Way(plan));
            Assert.That(plan.Legs.All(leg => leg.Kind == WayKind.Ship), Is.True);
            Assert.That((plan.Boardings, plan.Fare % 3, plan.Fare > 0), Is.EqualTo((1, 0, true)), "one ticket for each of the three");
            Assert.That((plan.Legs[0].Wait / 60 + 0) % 24, Is.EqualTo(7), "ships leave in the morning");
            Assert.That(net.Plan(new WorldSpot(2, 1), new SettlementId(2), 0, byLand: true).Refusal, Does.Contain("only ships do"));
            for (long now = 0; now < 9 * Day; now += 777) Assert.That(RoadNetwork.WaitFor(net.Lines[0], now), Is.InRange(0, net.Lines[0].EveryDays * Day));
        }

        [Test]
        public void AnIslandWithoutAHarbour_IsRefusedWithItsReason()
        {
            // Town 2 stands inland on its island.
            string[] rows = { "~~~~~~~~~~~", "~1.~~~...~~", "~..~~~.2.~~", "~3~~~~...~~", "~~~~~~~~~~~", "~~~~~~~~~~~" };
            var plan = Net(rows).Plan(new WorldSpot(1, 1), new SettlementId(2), 0);
            Assert.That(plan.Refusal, Does.Contain("Town 2 lies across the water and no ship sails there"));
        }

        [Test]
        public void ThePartyIsWhereItsMinutesLeadIt_AlsoAcrossTheEdgeOfTheMap()
        {
            string[] rows = { "............", "1..........2", "............", "....3......." };
            var map = Draw(rows);
            var net = Net(rows, map);
            var plan = net.Plan(new WorldSpot(0, 1), new SettlementId(2), 0);
            Assert.That((plan.Legs.Count, plan.Minutes), Is.EqualTo((1, Day)), "round the world is the short way: " + Way(plan));
            var world = new WorldState { Overland = map };
            var journey = JourneyRules.Begin(world, plan, 1, new SettlementId(2), new WorldSpot(0, 1));
            int spent = 0;
            while (!journey.IsAtGoal)
            {
                int minutes = JourneyRules.NextStretch(journey);
                var before = journey.Spot(map);
                Assert.That(JourneyRules.Walk(world, net, minutes), Is.Null);
                spent += minutes;
                Assert.That(before.MetresTo(journey.Spot(map), map), Is.EqualTo(minutes * 40000d / Day).Within(0.01), "every minute is as long as the next");
                if (spent == Day / 4) Assert.That(journey.Spot(map).East, Is.EqualTo(-10000).Within(0.01));
                if (spent == Day * 3 / 4) Assert.That((journey.Spot(map).X, journey.Spot(map).East), Is.EqualTo((11, 10000d)));
            }
            Assert.That((spent, journey.Spent, journey.Spot(map)), Is.EqualTo((Day, Day, new WorldSpot(11, 1))));
        }

        [Test]
        public void WhoeverLeftTheRoad_StartsWhereTheyStand()
        {
            string[] rows = { "............", "1..........2", "............", "....3......." };
            var map = Draw(rows);
            var net = Net(rows, map);
            var plan = net.Plan(new WorldSpot(0, 1), new SettlementId(3), 0);
            var halfway = new WorldSpot(0, 1, 5000, 0);
            var rest = net.Plan(halfway, new SettlementId(3), 0);
            Assert.That(plan.Minutes - rest.Minutes, Is.InRange(1, Day), "a part of the way lies behind");
            Assert.That(rest.Legs[0].Minutes, Is.LessThan(plan.Legs[0].Minutes * 1.42));
        }

        [TestCase(7u)]
        [TestCase(42u)]
        public void ARealWorld_JoinsItsPlaces_AndPlansFast(uint seed)
        {
            var world = WorldgenService.Generate(seed, WorldgenParameters.For(WorldStyle.DarkFantasyGrim, WorldGenre.Survival));
            var map = OverlandWorldgen.Generate(world, new OverlandParameters(world.Geography.Width, world.Geography.Height));
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var net = RoadNetwork.Of(map);
            long laid = clock.ElapsedMilliseconds;
            var from = map.Settlements[0];
            var reach = net.Reach(new WorldSpot(from.TilePosition.X, from.TilePosition.Y), 0);
            long told = clock.ElapsedMilliseconds - laid;
            TestContext.WriteLine($"seed {seed}: {map.Width}x{map.Height}, {map.Settlements.Count} places, {net.Lines.Count} lines, laid in {laid} ms, all {reach.Count} places told in {told} ms, "
                + $"the farthest {reach.Values.Max() / (double)Day:0} days, the middle one {reach.Values.OrderBy(m => m).ElementAt(reach.Count / 2) / (double)Day:0}");
            Assert.That(reach.Count, Is.GreaterThan(map.Settlements.Count * 0.9), "hardly a place is out of reach");
            Assert.That(laid, Is.LessThan(5000));
        }
    }
}
