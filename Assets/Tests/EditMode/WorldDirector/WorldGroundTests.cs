#if UNITY_EDITOR
using System;
using System.Linq;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.WorldDirector
{
    /// <summary>FRP-30C and D, ROAD-02 and 08: one land for every scene, dry and level on its roads, without a seam at a border.</summary>
    public sealed class WorldGroundTests
    {
        private static WorldState _world;
        private static DomainSimulationAdapter _adapter;

        [OneTimeSetUp]
        public void Begin()
        {
            _world = new WorldFactory().Create(roomSeed: 7);
            _adapter = new DomainSimulationAdapter(_world);
            _adapter.SeedWorld("grim", "survival", "crossroads", 7u);
        }

        [OneTimeTearDown]
        public void End() => (_world, _adapter) = (null, null);

        private static OverlandMap Map => _world.Overland;
        private static WorldGround Land => _adapter.Ground;

        // Every pair of neighbours that a road joins, once.
        private static (WorldSpot From, WorldSpot To)[] Roads()
        {
            var net = RoadNetwork.Of(Map);
            return Enumerable.Range(0, Map.Width * Map.Height).SelectMany(i => new[] { (1, 0), (0, 1), (1, 1), (-1, 1) }.Select(step => (X: i % Map.Width, Y: i / Map.Width, NextX: WorldSpot.Wrap(i % Map.Width + step.Item1, Map.Width), NextY: i / Map.Width + step.Item2)))
                .Where(way => way.NextY < Map.Height && net.HasRoad(way.X, way.Y, way.NextX, way.NextY)).Select(way => (new WorldSpot(way.X, way.Y), new WorldSpot(way.NextX, way.NextY))).ToArray();
        }

        [Test]
        public void ARoad_IsDryAndLevel_AllTheWayFromOneMiddleToTheNext()
        {
            var roads = Roads();
            double steepest = 0d, tilt = 0d;
            int spots = 0;
            foreach (var (from, to) in roads)
            {
                var (east, north) = from.To(to, Map);
                double length = Math.Sqrt(east * east + north * north), e = east / length, n = north / length;
                for (double at = 400d; at < length - 400d; at += 977d)
                {
                    var spot = from.Moved(e * at, n * at, Map);
                    var under = Land.At(spot);
                    Assert.That(under.IsWater, Is.False, $"water on the road from {from} to {to} after {at:0} m");
                    Assert.That(under.Track, Is.EqualTo(1d).Within(0.001), $"no track at {spot}");
                    steepest = Math.Max(steepest, Math.Abs(Land.At(spot.Moved(e * 4d, n * 4d, Map)).Height - under.Height) / 4d);
                    tilt = Math.Max(tilt, Math.Abs(Land.At(spot.Moved(n * 2d, -e * 2d, Map)).Height - under.Height));
                    spots++;
                }
            }
            TestContext.WriteLine($"{roads.Length} stretches of road, {spots} spots, steepest {steepest * 100:0} %, tilt over two metres {tilt * 100:0} cm");
            Assert.That(roads.Length, Is.GreaterThan(50));
            Assert.That(steepest, Is.LessThan(1d), "a road one can walk up");
            Assert.That(tilt, Is.LessThan(0.25d));
        }

        [Test]
        public void ABorderBetweenTwoTiles_IsNoStep()
        {
            double worst = 0d;
            string where = null;
            for (int i = 0; i < Map.Width * Map.Height; i += 7)
            {
                int x = i % Map.Width, y = i / Map.Width;
                if (y + 1 >= Map.Height) continue;
                foreach (double along in new[] { -17000d, -3000d, 0.5d, 900d, 12000d })
                {
                    var east = new WorldSpot(x, y, 19999.9d, along);
                    var south = new WorldSpot(x, y, along, -19999.9d);
                    foreach (var (a, b) in new[] { (east, east.Moved(0.2d, 0d, Map)), (south, south.Moved(0d, -0.2d, Map)) })
                    {
                        Assert.That((a.X, a.Y), Is.Not.EqualTo((b.X, b.Y)));
                        double step = Math.Abs(Land.At(a).Height - Land.At(b).Height);
                        if (step > worst) (worst, where) = (step, $"{a} to {b}");
                    }
                }
            }
            TestContext.WriteLine($"the highest step at a border is {worst * 100:0.0} cm, {where}");
            Assert.That(worst, Is.LessThan(0.3d), where);
        }

        [Test]
        public void RoundATown_TheLandIsWhatItWas_AndTheRoadBeginsBehindTheLastHouse()
        {
            foreach (var place in Map.Settlements.Where((s, i) => i % 9 == 0))
            {
                var middle = _adapter.MiddleOf(place.Id);
                uint seed = Map.TileAt(place.TilePosition.X, place.TilePosition.Y).PropVariationSeed;
                Assert.That(WorldGeoSampler.TryCreate(Map, place.TilePosition, seed, out var before), Is.True);
                double zero = Land.At(middle).Height;
                foreach (var (x, z) in new[] { (0d, 0d), (40d, -30d), (-55d, 10d), (0d, 66d) })
                {
                    var here = Land.At(middle.Moved(x, z, Map));
                    Assert.That(here.Height - zero, Is.EqualTo(before.Sample(x, z).ElevationMeters).Within(0.35d), $"{place.Name} at {x},{z}");
                    // Between the houses only the lanes of the town are trodden, the road of the land begins behind them.
                    var lanes = TownPlan.Of(Map, place.Id).Layout.Grown.Lanes;
                    double aside = lanes.Count == 0 ? double.MaxValue : lanes.Min(lane => lane.MetresTo((float)x, (float)z) - lane.HalfWidth);
                    if (aside > 1.2d && x * x + z * z > 121d) Assert.That(here.Track, Is.EqualTo(0d), $"no road between the houses of {place.Name} at {x},{z}");
                    if (aside < -0.6d) Assert.That(here.Track, Is.GreaterThan(0.8d), $"a trodden lane in {place.Name} at {x},{z}");
                }
            }
        }
    }
}
#endif
