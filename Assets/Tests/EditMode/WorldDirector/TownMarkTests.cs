#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.WorldDirector;
using EmberCrpg.Tests.EditMode.Overland;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.WorldDirector
{
    /// <summary>CITY-06, as far as numbers can tell: towns near each other never share what one knows a town by, and nothing on a square
    /// stands where the plan has people walk. Whether a person tells ten of them apart is for a person to try.</summary>
    public sealed class TownMarkTests
    {
        private static IEnumerable<(Landmark Kind, int Cut)> Looks => from kind in Enum.GetValues(typeof(Landmark)).Cast<Landmark>() where kind != Landmark.None from cut in new[] { 0, 1 } select (kind, cut);

        [Test]
        public void EveryLandmark_IsSeenFromAfar_AndKeepsToItsSpot([ValueSource(nameof(Looks))] (Landmark Kind, int Cut) look)
        {
            var root = new GameObject("square");
            try
            {
                var stand = RuntimeLandmarks.Build(root.transform, look.Kind, look.Cut, BiomeKind.Plains, Vector3.zero, 0);
                var corners = stand.GetComponentsInChildren<MeshFilter>().SelectMany(part => part.sharedMesh.vertices).ToList();
                float high = corners.Max(corner => corner.y), wide = corners.Where(corner => corner.y < 2f).Max(corner => Mathf.Max(Mathf.Abs(corner.x), Mathf.Abs(corner.z)));
                int triangles = stand.GetComponentsInChildren<MeshFilter>().Sum(part => part.sharedMesh.triangles.Length / 3);
                TestContext.WriteLine($"{look.Kind} {look.Cut}: {high:0.0} m high, {wide:0.00} m to the side where people walk, {triangles} triangles");
                Assert.That(high, Is.InRange(3f, 9f));
                Assert.That(wide, Is.LessThanOrEqualTo(1.6f), "nobody walks through it"); // the plan keeps 1.2 m and a cell round that
                Assert.That(triangles, Is.LessThan(1500));
                Assert.That(stand.GetComponentsInChildren<BoxCollider>(), Is.Not.Empty, "and it stops one");
                Assert.That(corners.All(corner => !float.IsNaN(corner.x + corner.y + corner.z)), Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void NoTwoTownsNearEachOther_AreKnownByTheSame([Values(7u, 11u, 703503887u, 1309757276u)] uint seed)
        {
            var world = GrownTownTests.World(seed);
            var map = OverlandWorldgen.Generate(world, FinishableWorldTests.Size(world), OverlandMap.DryTowns);
            var towns = map.Settlements.Where(place => place.Kind != SettlementKind.Dungeon).ToList();
            var marks = towns.ToDictionary(place => place.Id, place => TownMarks.Of(map, place.Id));
            Assert.That(marks.Values.All(mark => mark.Landmark != Landmark.None), Is.True);
            int nearest = int.MaxValue;
            foreach (var town in towns)
                foreach (var other in towns.Where(other => !other.Id.Equals(town.Id)).OrderBy(other => other.TilePosition.ChebyshevDistanceTo(town.TilePosition)).Take(8))
                {
                    Assert.That((marks[other.Id].Landmark, marks[other.Id].Cut), Is.Not.EqualTo((marks[town.Id].Landmark, marks[town.Id].Cut)), $"{town.Name} and {other.Name}");
                    if (marks[other.Id].Landmark == marks[town.Id].Landmark) nearest = Math.Min(nearest, other.TilePosition.ChebyshevDistanceTo(town.TilePosition));
                }
            TestContext.WriteLine($"seed {seed}: {towns.Count} towns, {marks.Values.Select(mark => (mark.Landmark, mark.Cut)).Distinct().Count()} landmarks of 26, {marks.Values.Distinct().Count()} different squares. "
                + $"Among eight neighbours the nearest of one kind in another cut are {nearest} tiles apart. " + string.Join(", ", marks.Values.GroupBy(mark => mark.Landmark).OrderBy(group => group.Key).Select(group => $"{group.Key} {group.Count()}")));
            Assert.That(TownPlan.Of(map, towns[0].Id).Layout.Grown.Mark, Is.EqualTo(marks[towns[0].Id]));
        }

        [Test]
        public void EveryOrderOfTheSquare_KeepsItsThingsApart_AndLeavesTheRoadOpen([NUnit.Framework.Range(0, TownMark.OrderCount - 1)] int order)
        {
            var mark = new TownMark(Landmark.Cross, 0, 0, 0, order);
            int Corner(SquareThing thing, int from) => (from + mark.TurnOf(thing)) & 3; // counted from the north-east against the sun
            int well = Corner(SquareThing.Well, 0), cart = Corner(SquareThing.Cart, 1), landmark = Corner(SquareThing.Landmark, 2), banner = Corner(SquareThing.Banner, 0);
            Assert.That(new[] { well, cart, landmark }.Distinct().Count(), Is.EqualTo(3));
            Assert.That(new[] { well, cart, landmark, banner }, Has.No.Member(3), "the fourth corner is open");
            Assert.That(banner, Is.EqualTo(order < TownMark.OrderCount / 2 ? well : cart));
            Assert.That(new[] { SquareThing.Well, SquareThing.Cart, SquareThing.Landmark, SquareThing.Banner }.All(thing => new TownMark().TurnOf(thing) == 0), Is.True, "an older town keeps its order");
        }
    }
}
#endif
