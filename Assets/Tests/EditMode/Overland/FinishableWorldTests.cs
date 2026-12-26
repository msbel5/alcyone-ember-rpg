using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Data.Save;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.Worldgen;
using EmberCrpg.Simulation.Worldgen.Planet;
using EmberCrpg.Simulation.Worldgen.PlanetIntegration;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Overland
{
    /// <summary>FRP-38, PATH-01, 02 and 05: whoever begins a large world can finish its story, and whoever began one before can too.</summary>
    public sealed class FinishableWorldTests
    {
        private const int Morning = 480;
        private static readonly WorldStyle[] Styles = (WorldStyle[])Enum.GetValues(typeof(WorldStyle));
        private static readonly WorldGenre[] Genres = (WorldGenre[])Enum.GetValues(typeof(WorldGenre));

        // 0 is the world its owner could not finish, 1 to 100 are the samples of worlds-04.csv, and nobody has looked at the rest.
        private static (GeneratedWorld World, WorldStyle Style) World(int sample)
        {
            uint seed = sample == 0 ? 703503887u : sample <= 100 ? unchecked((uint)sample * 2654435761u) : unchecked((uint)sample * 805306457u);
            var style = sample == 0 ? WorldStyle.HighFantasy : Styles[sample % Styles.Length];
            var parameters = WorldgenParameters.For(style, sample == 0 ? WorldGenre.Pilgrimage : Genres[sample / Styles.Length % Genres.Length]);
            var planet = PlanetGenerator.Generate(seed, new PlanetParameters(5, Math.Max(16, Math.Min(32, parameters.RegionCount + 8)), 0.62d, 0d, 0.04d));
            return (PlanetToWorldMapper.Map(planet, parameters), style);
        }

        private static OverlandParameters Size(GeneratedWorld world) => new OverlandParameters(world.Geography.Width, world.Geography.Height);
        private static WorldSpot At(OverlandSettlement place) => new WorldSpot(place.TilePosition.X, place.TilePosition.Y);

        private static OverlandSettlement Place(OverlandMap map, SettlementId id) => map.TryGetSettlement(id, out var place) ? place : throw new AssertionException("no place " + id);

        // The way there and the way back, each ending where it should.
        private static string Walks(OverlandMap map, OverlandSettlement from, OverlandSettlement to, bool byLand)
        {
            foreach (var (start, goal) in new[] { (from, to), (to, from) })
            {
                var plan = RoadNetwork.Of(map).Plan(At(start), goal.Id, Morning, 1, byLand);
                if (!plan.Found) return $"{start.Name} to {goal.Name}: {plan.Refusal}";
                if (plan.Legs.Last() is var end && (end.X != goal.TilePosition.X || end.Y != goal.TilePosition.Y)) return $"{start.Name} to {goal.Name} ends at {end.X},{end.Y}";
            }
            return null;
        }

        private static WorldState OlderGame(GeneratedWorld world, OverlandMap map, SettlementId home)
        {
            var game = new WorldFactory().Create(7);
            game.Overland = map;
            game.Time = new GameTime(Morning);
            var delves = map.Settlements.Where(place => place.Kind == SettlementKind.Dungeon).ToList();
            game.MainQuest.Configure(delves.Count, delves.Last().Id.Value);
            return game;
        }

        [Test]
        public void EveryWorld_NewOrOld_LeadsToEachPieceOfItsStory_AndHomeAgain()
        {
            var problems = new ConcurrentBag<string>();
            var rows = new ConcurrentBag<(int Sample, string Text)>();
            int shutBefore = 0;
            Parallel.For(0, 121, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 3) }, sample =>
            {
                var (world, style) = World(sample);
                var size = Size(world);
                var starts = (sample <= 100 ? new[] { SettlementSize.Town } : new[] { SettlementSize.Capital, SettlementSize.City, SettlementSize.Town, SettlementSize.Village, SettlementSize.Hamlet })
                    .Select(kind => world.StartFor(kind, "tavern")).Distinct().ToList();
                foreach (var start in starts)
                {
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    var (delves, ferries) = DelveSites.Choose(world, size, start, style);
                    long took = clock.ElapsedMilliseconds;
                    var map = OverlandWorldgen.Lay(world, size, OverlandMap.GrownTowns, delves);
                    map.Launch(ferries);
                    void Check(bool holds, string what) { if (!holds) problems.Add($"{sample}, from {start}: {what}"); }
                    Check(delves.Count == DelveSites.Pieces, delves.Count + " ruins");
                    Check(map.Settlements.Count == world.Settlements.Count + delves.Count && map.Settlements.Count(place => place.Kind == SettlementKind.Dungeon) == delves.Count, "a place where people live became a ruin");
                    var net = RoadNetwork.Of(map);
                    Check(delves.All(place => net.IsLand(place.TilePosition.X, place.TilePosition.Y) && !PlanetAtlas.IsUnderFreshWater(map, place.TilePosition.X, place.TilePosition.Y)), "a ruin in the water");
                    var home = Place(map, start);
                    var stops = new[] { home }.Concat(delves).Concat(new[] { home }).ToList();
                    bool onFoot = delves.All(place => Walks(map, home, place, byLand: true) == null);
                    for (int i = 1; i < stops.Count && delves.Count > 0; i++) if (Walks(map, stops[i - 1], stops[i], onFoot) is { } shut) Check(false, shut);
                    var reach = net.Reach(At(home), Morning);
                    int readers = world.Npcs.Count(person => InscriptionReaders.CanRead(person.Role) && reach.ContainsKey(person.Home.Value));
                    rows.Add((sample, $"{sample},{world.Seed},{start.Value},{map.Settlements.Count},{reach.Count},{string.Join(",", delves.Select(place => (reach[place.Id.Value] + 1439) / 1440))},{readers},{(onFoot ? "on foot" : ferries.Count > 0 ? "by a boat of its own" : "by ship")},{took} ms"));
                    if (start.Equals(starts[0]) && sample % 10 == 0)
                        Check(DelveSites.Choose(world, size, start, style).Delves.Select(place => (place.Id, place.TilePosition, place.Name)).SequenceEqual(delves.Select(place => (place.Id, place.TilePosition, place.Name))), "another answer the second time");
                }

                // The same world as an older game had it, in which three inhabited places are the delves.
                if (sample > 100) return;
                var before = OverlandWorldgen.Lay(world, size, OverlandMap.GrownTowns, null);
                var old = OlderGame(world, before, starts[0]);
                var town = Place(before, starts[0]);
                var known = RoadNetwork.Of(before).Reach(At(town), Morning);
                int closed = before.Settlements.Count(place => place.Kind == SettlementKind.Dungeon && !known.ContainsKey(place.Id.Value));
                if (closed > 0 && sample > 0) System.Threading.Interlocked.Increment(ref shutBefore);
                var mended = StoryWays.Mend(old, At(town));
                if ((closed == 0) != (mended.Count == 0)) problems.Add($"{sample}, older game: {closed} shut, {mended.Count} boats");
                foreach (var delve in before.Settlements.Where(place => place.Kind == SettlementKind.Dungeon))
                    if (Walks(before, town, delve, byLand: false) is { } shut) problems.Add($"{sample}, older game: {shut}");
                if (StoryWays.Mend(old, At(town)).Count > 0) problems.Add($"{sample}, older game: a boat too many");
            });
            foreach (var row in rows.OrderBy(row => row.Sample)) TestContext.WriteLine(row.Text);
            Assert.That(problems.OrderBy(text => text), Is.Empty);
            Assert.That(rows.Select(row => row.Sample).Distinct().Count(), Is.EqualTo(121));
            Assert.That(shutBefore, Is.EqualTo(38), "so many of the hundred samples could not be finished before");
        }

        // 0 has one delve too far, 28 begins on an island without a harbour and all three are shut, 52 has none on a shore.
        [TestCase(0)]
        [TestCase(28)]
        [TestCase(52)]
        public void AnOlderGame_KeepsItsDelves_AndGetsABoat_ThatIsPaidOnce(int sample)
        {
            var (world, _) = World(sample);
            var map = OverlandWorldgen.Generate(world, Size(world), OverlandMap.GrownTowns);
            var town = Place(map, world.StartFor(SettlementSize.Town, "tavern"));
            var game = OlderGame(world, map, town.Id);
            var delves = map.Settlements.Where(place => place.Kind == SettlementKind.Dungeon).ToList();
            var shut = delves.Where(place => !RoadNetwork.Of(map).Plan(At(town), place.Id, Morning).Found).ToList();
            Assert.That(shut, Is.Not.Empty, "this is one of the worlds that could not be finished");
            string before = string.Join("|", delves.Select(place => $"{place.Id} {place.Name} {place.TilePosition}"));
            var ships = RoadNetwork.Of(map).Lines.Select(line => (line.From, line.To, line.Seat, line.Phase)).ToList();
            int gold = game.PlayerGold;

            var mended = StoryWays.Mend(game, At(town));
            TestContext.WriteLine($"{town.Name}: {string.Join(", ", game.MainQuest.Ferries.Select(boat => $"{boat.FromX},{boat.FromY} to {boat.ToX},{boat.ToY}"))} for {string.Join(", ", mended.Select(place => place.Name))}");
            Assert.That(string.Join("|", map.Settlements.Where(place => place.Kind == SettlementKind.Dungeon).Select(place => $"{place.Id} {place.Name} {place.TilePosition}")), Is.EqualTo(before));
            Assert.That(RoadNetwork.Of(map).Lines.Take(ships.Count).Select(line => (line.From, line.To, line.Seat, line.Phase)), Is.EqualTo(ships), "every other ship sails as before");
            Assert.That((game.PlayerGold, game.MainQuest.InscriptionsFound, game.MainQuest.Act), Is.EqualTo((gold, 0, 1)));
            foreach (var delve in delves)
            {
                var there = RoadNetwork.Of(map).Plan(At(town), delve.Id, Morning);
                var back = RoadNetwork.Of(map).Plan(At(delve), town.Id, Morning);
                Assert.That(there.Found && back.Found, Is.True, delve.Name + ": " + there.Refusal + back.Refusal);
                if (mended.Contains(delve) && delves.Count(place => shut.Contains(place)) == 1) Assert.That((there.Fare > 0, back.Fare < there.Fare), Is.EqualTo((true, true)), $"out {there.Fare}, back {back.Fare}");
                TestContext.WriteLine($"{delve.Name}: out {there.Days} days for {there.Fare} gold, back {back.Days} days for {back.Fare}");
            }

            // Three loads later it is the same boat.
            for (int load = 0; load < 3; load++)
            {
                game = WorldSaveMapper.ToWorld(WorldSaveMapper.ToData(game), new WorldFactory().Create(7));
                game.Overland = OverlandWorldgen.Generate(world, Size(world), OverlandMap.GrownTowns);
                Assert.That(StoryWays.Mend(game, At(town)), Is.Empty);
                Assert.That(game.MainQuest.Ferries.Count, Is.EqualTo(mended.Count));
                Assert.That(delves.All(delve => RoadNetwork.Of(game.Overland).Plan(At(town), delve.Id, Morning).Found), Is.True);
            }
        }

        [Test]
        public void ANewGame_KeepsItsRuins_ThroughASave()
        {
            var (world, style) = World(0);
            var home = world.StartFor(SettlementSize.Town, "tavern");
            var game = new WorldFactory().Create(7);
            game.MainQuest.Delves = DelveSites.Choose(world, Size(world), home, style).Delves;
            var again = WorldSaveMapper.ToWorld(WorldSaveMapper.ToData(game), new WorldFactory().Create(7)).MainQuest.Delves;
            Assert.That(again.Select(place => (place.Id, place.Name, place.TilePosition, place.Kind)), Is.EqualTo(game.MainQuest.Delves.Select(place => (place.Id, place.Name, place.TilePosition, place.Kind))));
            Assert.That(again.Select(place => place.Name).Distinct().Count(), Is.EqualTo(DelveSites.Pieces));
            TestContext.WriteLine(string.Join(", ", again.Select(place => $"{place.Name} at {place.TilePosition}")));
        }
    }
}
