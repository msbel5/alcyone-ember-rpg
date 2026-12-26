using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.WorldDirector;
using EmberCrpg.Simulation.Worldgen.Planet;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Overland
{
    /// <summary>FRP-41, LAND-01 and the rules of LAND-02: no town stands in the water, on the map or on the ground, and a tree is where
    /// it is seen.</summary>
    public sealed class DryLandTests
    {
        private static bool IsBlue(PlanetImage image, float x, float y)
        {
            int px = Math.Min(image.Width - 1, (int)(x / 100f * image.Width)), py = image.Height - 1 - Math.Min(image.Height - 1, (int)(y / 100f * image.Height));
            int at = (py * image.Width + px) * 4;
            return image.Rgba[at + 2] > image.Rgba[at] + 40 && image.Rgba[at + 2] > image.Rgba[at + 1] + 20;
        }

        // Towns of older games are where they were: their lake has drawn back. New ones are founded beside it.
        [Test]
        public void NoTown_StandsInALakeOrARiver_OnTheMapOrOnTheGround()
        {
            var problems = new ConcurrentBag<string>();
            int wetBefore = 0, places = 0;
            Parallel.For(0, 41, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 3) }, sample =>
            {
                var (world, _) = FinishableWorldTests.World(sample);
                var size = FinishableWorldTests.Size(world);
                foreach (int rules in new[] { OverlandMap.OldRules, OverlandMap.GrownTowns, OverlandMap.DryTowns })
                {
                    var map = OverlandWorldgen.Generate(world, size, rules);
                    if (map.Rules != rules) problems.Add($"{sample}: drawn by {rules}, says {map.Rules}");
                    bool Fresh(OverlandSettlement place) => PlanetAtlas.IsFreshWater(world.PlanetData, map.Width, map.Height, place.TilePosition.X, place.TilePosition.Y);
                    if (rules == OverlandMap.GrownTowns) System.Threading.Interlocked.Add(ref wetBefore, map.Settlements.Count(Fresh));
                    if (rules == OverlandMap.DryTowns) foreach (var place in map.Settlements.Where(Fresh)) problems.Add($"{sample}: {place.Name} was founded in the water");
                    System.Threading.Interlocked.Add(ref places, rules == OverlandMap.DryTowns ? map.Settlements.Count : 0);
                    foreach (var place in map.Settlements)
                        if (PlanetAtlas.IsUnderFreshWater(map, place.TilePosition.X, place.TilePosition.Y)) problems.Add($"{sample}, rules {rules}: {place.Name} lies in the water");
                    if (sample % 10 != 0) continue;

                    // On the map: the dot of each town lies on ground of the colour of land.
                    PlanetAtlas.TryRender(map, 512, 256, out var image);
                    foreach (var place in map.Settlements)
                    {
                        PlanetAtlas.TryGetTileAnchorPercent(map, place.TilePosition.X, place.TilePosition.Y, out float x, out float y);
                        if (IsBlue(image, x, y)) problems.Add($"{sample}, rules {rules}: {place.Name} is on blue ground");
                    }

                    // Under the feet: between the houses, at the doors and on every road that leads out.
                    var ground = WorldGround.Of(map, _ => null);
                    var roads = RoadNetwork.Of(map);
                    foreach (var place in map.Settlements)
                    {
                        int tileX = place.TilePosition.X, tileY = place.TilePosition.Y;
                        double reach = Math.Max(60d, map.FactsOf(place.Id)?.Reach ?? 0d);
                        for (int ring = 1; ring <= 3; ring++)
                            for (int turn = 0; turn < 12; turn++)
                                if (ground.At(new WorldSpot(tileX, tileY, Math.Cos(turn * Math.PI / 6d) * reach * ring / 3d, Math.Sin(turn * Math.PI / 6d) * reach * ring / 3d)).IsWater) problems.Add($"{sample}, rules {rules}: water in {place.Name}");
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (dx == 0 && dy == 0 || tileY + dy < 0 || tileY + dy >= map.Height || !roads.HasRoad(tileX, tileY, WorldSpot.Wrap(tileX + dx, map.Width), tileY + dy)) continue;
                                double length = Math.Sqrt(dx * dx + dy * dy);
                                for (double off = reach + 20d; off < reach + 1500d; off += 90d)
                                    if (ground.At(new WorldSpot(tileX, tileY, dx / length * off, -dy / length * off)).IsWater) problems.Add($"{sample}, rules {rules}: the road out of {place.Name} is under water");
                            }
                    }
                }
            });
            TestContext.WriteLine($"{wetBefore} of {places} places stood in fresh water before.");
            Assert.That(problems.Distinct().OrderBy(text => text), Is.Empty);
            Assert.That(wetBefore, Is.GreaterThan(40), "there was something to dry");
        }

        [Test]
        public void ATree_IsOneThing_ForTheEyeAndForTheFeet()
        {
            var (world, _) = FinishableWorldTests.World(0);
            var map = OverlandWorldgen.Generate(world, FinishableWorldTests.Size(world), OverlandMap.DryTowns);
            var ground = WorldGround.Of(map, _ => null);
            int trees = 0, chunks = 0;
            foreach (var place in map.Settlements.Take(8))
            {
                // One square beside the houses, and one that reaches over the edge of the tile.
                foreach (var corner in new[] { new WorldSpot(place.TilePosition.X, place.TilePosition.Y, 0d, 0d), new WorldSpot(place.TilePosition.X, place.TilePosition.Y, 19750d, 5000d) })
                {
                    var wood = Woods.In(ground, corner, 250d);
                    chunks++;
                    trees += wood.Count;
                    var trunks = wood.Select(tree => tree.Spot.Cell).ToHashSet();
                    foreach (var tree in wood)
                    {
                        Assert.That(ground.MetresToRoad(tree.Spot), Is.GreaterThanOrEqualTo(6d), "nothing grows on a road");
                        Assert.That(ground.At(tree.Spot).IsWater || ground.IsAtTown(tree.Spot) && ground.MetresToTown(tree.Spot) < 60d, Is.False);
                        Assert.That(tree.TrunkRadius, Is.InRange(0.15f, 0.33f));
                        Assert.That(Woods.IsTrunk(ground, tree.Spot.Cell), Is.True, "from wherever one looks");
                    }
                    int blocked = 0;
                    for (int x = 10; x < 240; x++)
                        for (int y = 10; y < 240; y++)
                        {
                            var cell = corner.Moved(x, y, map).Cell;
                            if (!Woods.IsTrunk(ground, cell)) continue;
                            blocked++;
                            Assert.That(trunks.Contains(cell), Is.True, "the feet meet nothing the eye does not see");
                        }
                    Assert.That(blocked, Is.EqualTo(trunks.Count(cell => Within(corner, cell, map, 10, 240))), "and nothing is seen that lets one through");
                }
            }
            Assert.That(trees / (double)chunks, Is.InRange(5d, 200d), "a square of land has trees, and room between them");
        }

        private static bool Within(WorldSpot corner, GridPosition cell, OverlandMap map, int from, int to)
        {
            var (east, north) = corner.To(WorldSpot.At(cell), map);
            return east >= from && east < to && north >= from && north < to;
        }

        // Whoever walks in the open land comes to the other side of each tree, round its trunk, and is not led about for it.
        [Test]
        public void PeopleWalkRoundATrunk_AndLookPastIt()
        {
            var (world, _) = FinishableWorldTests.World(0);
            var map = OverlandWorldgen.Generate(world, FinishableWorldTests.Size(world), OverlandMap.DryTowns);
            var ground = WorldGround.Of(map, _ => null);
            var home = map.Settlements[0].TilePosition;
            var corner = new WorldSpot(home.X, home.Y, 500d, 500d);
            var state = new WorldState();
            var cells = state.Blocked;
            cells.Plant(cell => Woods.IsTrunk(ground, cell), corner.Cell, 2400);
            int walked = 0;
            foreach (var tree in Woods.In(ground, corner, 250d).Take(30))
            {
                var trunk = tree.Spot.Cell;
                foreach (var (dx, dy) in new[] { (4, 0), (-4, 0), (0, 4), (0, -4), (3, 3) })
                {
                    GridPosition at = trunk.Translate(dx, dy), goal = trunk.Translate(-dx, -dy);
                    if (cells.Contains(at) || cells.Contains(goal)) continue;
                    int steps = 0;
                    for (; !at.Equals(goal) && steps < 20; steps++)
                    {
                        at = Domain.Core.MovementService.RouteToward(at, goal, state.NavView).Position;
                        Assert.That(cells.Contains(at), Is.False, "never through a trunk");
                    }
                    Assert.That(steps, Is.InRange(6, 12), "and by the short way");
                    walked++;
                }
                Assert.That(((Domain.Core.IWorldNavigability)state).BlocksSight(trunk), Is.False, "one looks past a trunk");
            }
            Assert.That(walked, Is.GreaterThan(20));
            cells.Clear();
            Assert.That((cells.HasTrees, state.NavView.IsWalkable(corner.Cell)), Is.EqualTo((false, true)));
        }
    }
}
