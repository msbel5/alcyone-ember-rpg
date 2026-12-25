using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-35 in the scene: a city that is only as heavy as the streets round the player, and towns one can tell
    /// from each other without their names.</summary>
    public sealed class SettlementTests : SceneDriver
    {
        private const uint Seed = 11u;

        // The place is chosen by its name, as the character page does it.
        private IEnumerator StartIn(string town) => NewAdventure(Seed, town, shortAdventure: false);

        private static RuntimeHouses Houses => Object.FindFirstObjectByType<RuntimeHouses>();
        private static List<ActorView> Bodies => ActorView.Shown.Where(view => view.HasDomainActorId).ToList();

        private static List<OverlandSettlement> Towns(OverlandMap map) => map.Settlements.Where(place => place.Kind != SettlementKind.Dungeon)
            .OrderByDescending(place => map.FactsOf(place.Id).Homes).ThenBy(place => place.Id.Value).ToList();

        /// <summary>CITY-07: in by the square, over the market, through two quarters, out at the gate and back again.</summary>
        [UnityTest]
        public IEnumerator ACity_FillsUpRoundThePlayer_AndEmptiesBehindThem()
        {
            yield return StartIn("crossroads");
            string city = Towns(World.Overland)[0].Name;
            yield return StartIn(city);
            Assert.That(World.Overland.Settlements.First(place => place.Id.Value == Game.CurrentSettlementKey).Name, Is.EqualTo(city));
            var plan = Game.Town.Plan;
            Note($"{city}: {plan.Layout.Grown.Facts.People} people, {plan.Buildings.Count} houses, {plan.Layout.Grown.Shape}");
            yield return Until(() => Houses.Standing == plan.Buildings.Count, "every house", 1800);
            yield return Frames(90);

            int mostBodies = 0, mostFitted = 0;
            void Weigh(string where)
            {
                var ids = Bodies.Select(view => view.DomainActorId.Value).ToList();
                Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count), where + ": nobody twice");
                Assert.That(World.NpcSeeds.Select(seed => seed.Id.Value).Distinct().Count(), Is.EqualTo(World.NpcSeeds.Count), where);
                mostBodies = Mathf.Max(mostBodies, ids.Count);
                mostFitted = Mathf.Max(mostFitted, Houses.Fitted);
                Note($"{where}: {ids.Count} bodies, {Houses.Fitted} houses with rooms, {Game.FolkAwake} families' people about, {Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Length} pieces drawn, {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576} MB");
            }

            Weigh("square");
            PlayerRoutes.Picture("city-square");
            int market = plan.First(HouseUse.Market) >= 0 ? plan.First(HouseUse.Market) : plan.Shop;
            yield return WalkTo(Spot(plan.Doorstep(market)));
            Weigh("market");
            var homes = plan.Homes();
            foreach (int stop in new[] { homes[homes.Count / 3], homes[homes.Count * 2 / 3] })
            {
                yield return WalkTo(Spot(plan.Doorstep(stop)));
                yield return Frames(60);
                Weigh("quarter of house " + stop);
                Assert.That(Bodies.Count, Is.GreaterThan(3), "people live here too");
                PlayerRoutes.Picture("city-quarter-" + stop);
                yield return Frames(3);
            }

            // Out by a gate, as far as one still sees the town, and in again.
            var gate = plan.Layout.Grown.Lanes.First(lane => lane.Kind == LaneKind.Main && lane.Length > plan.Layout.GroundRadius);
            var (x, z) = gate.At(plan.Layout.GroundRadius + 6f);
            yield return WalkTo(Spot(plan.Free(new GridPosition((int)x, (int)z))));
            yield return Frames(90);
            Weigh("before the gate");
            int outside = Houses.Fitted;
            yield return Face(Vector3.zero);
            PlayerRoutes.Picture("city-gate");
            yield return Frames(3);
            yield return WalkTo(Spot(plan.Doorstep(homes[0])));
            yield return Frames(90);
            Weigh("back on the square");
            Assert.That(mostBodies, Is.LessThanOrEqualTo(RuntimeNpcDensity.Cap + 2));
            Assert.That(outside, Is.LessThan(mostFitted), "the rooms of the streets left behind are gone");
            Assert.That(mostFitted, Is.LessThan(plan.Buildings.Count * 2 / 3));
        }

        /// <summary>CITY-05 with the hands: a stranger's door, a name, a load and the same person.</summary>
        [UnityTest]
        public IEnumerator SomebodyOfTheStreet_IsTheSameAfterALoad()
        {
            yield return StartIn("crossroads");
            var town = Towns(World.Overland).First(place => place.Kind == SettlementKind.Village && World.Overland.FactsOf(place.Id).People > 60);
            yield return StartIn(town.Name);
            yield return Frames(60);
            var folk = Bodies.Where(view => TownFolk.IsFolk(view.DomainActorId)).OrderBy(view => Apart(view.transform.position, Rig.position)).ToList();
            Assert.That(folk, Is.Not.Empty, "families are about in the street");
            var who = folk[0].DomainActorId;
            string name = World.Actors.Get(who).Name;
            yield return TalkTo(who);
            Assert.That(Shows(name), Is.True, Everything);
            PlayerRoutes.Picture("village-neighbour");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
            var home = World.Actors.Get(who).Home;
            yield return Tap(Keys.f5Key);
            yield return Frames(20);
            yield return StartIn("crossroads");
            yield return Tap(Keys.f9Key);
            yield return TheWorldStands();
            yield return Until(() => Game.CurrentSettlementKey == town.Id.Value, "the village");
            yield return Frames(60);
            Assert.That(World.Actors.Records.Count(actor => actor.Id.Equals(who)), Is.EqualTo(1));
            Assert.That((World.Actors.Get(who).Name, World.Actors.Get(who).Home), Is.EqualTo((name, home)));
        }

        /// <summary>CITY-06, for the eye of the owner: ten towns by day from two sides, without a word on the screen.</summary>
        [UnityTest]
        public IEnumerator TenTowns_FromTwoSides([Values(0, 1, 2, 3, 4, 5, 6, 7, 8, 9)] int number)
        {
            yield return StartIn("crossroads");
            var town = Towns(World.Overland).Where(place => place.Kind == SettlementKind.Town || place.Kind == SettlementKind.City).ElementAt(number * 2);
            yield return StartIn(town.Name);
            var plan = Game.Town.Plan;
            var grown = plan.Layout.Grown;
            Note($"town {number}: {town.Name}, {grown.Shape}, {plan.Tile.Biome}, {plan.Buildings.Count} houses, wall {(grown.Wall.Count == 0 ? "none" : grown.WallOfStone ? "stone" : "wood")}, {grown.Landmark}");
            yield return Until(() => Houses.Standing == plan.Buildings.Count, "every house", 1800);
            yield return Frames(120);
            foreach (var page in Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) page.rootVisualElement.style.display = DisplayStyle.None;
            var eye = UnityEngine.Camera.main.transform;
            foreach (var part in eye.GetComponentsInParent<MonoBehaviour>()) if (!(part is PlayerRoutes)) part.enabled = false;
            eye.SetParent(null, worldPositionStays: true);
            IEnumerator Look(string name, Vector3 from, Vector3 at)
            {
                eye.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
                yield return Frames(4);
                PlayerRoutes.Picture($"town-{number}-{name}");
                yield return Frames(3);
            }
            var road = grown.Lanes.First(lane => lane.Kind == LaneKind.Main);
            var along = new Vector3(road.WayX, 0f, road.WayZ);
            float far = plan.Layout.GroundRadius;
            yield return Look("street", along * -5.5f + new Vector3(-along.z, 0f, along.x) * 2.5f + Vector3.up * 1.7f, along * 30f + Vector3.up * 2.2f);
            yield return Look("square", along * 16f + Vector3.up * 1.7f, Vector3.up * 1.6f);
            yield return Look("road", along * (far + 24f) + Vector3.up * 2.4f, Vector3.up * 4f);
            yield return Look("above", new Vector3(-along.z, 0f, along.x) * (far * 0.95f) + along * far * 0.5f + Vector3.up * far * 0.75f, Vector3.zero);
        }
    }
}
