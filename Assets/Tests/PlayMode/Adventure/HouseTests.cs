using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-32 HOUSE-02, 03 and 05 in the real scene: in by the door, through every room and out again.</summary>
    public sealed class HouseTests : SceneDriver
    {
        /// <summary>Free cells of the plan in one part of a house.</summary>
        private static List<Vector3> Floor(TownPlan plan, int index, System.Func<BuildingPlacement, float, float, bool> part)
        {
            var house = plan.Buildings[index];
            var cells = new List<Vector3>();
            for (int x = -7; x <= 7; x++)
                for (int z = -7; z <= 7; z++)
                {
                    var cell = new GridPosition(Mathf.RoundToInt(house.OriginX) + x, Mathf.RoundToInt(house.OriginZ) + z);
                    if (!plan.IsWall(cell.X, cell.Y) && part(house, cell.X - house.OriginX, cell.Y - house.OriginZ)) cells.Add(Spot(cell));
                }
            return cells;
        }

        private static bool IsSideRoom(BuildingPlacement house, float x, float z) => HouseShape.IsInSideRoom(house, x, z, HouseSideRoom.Clear);

        private static bool IsBackRoom(BuildingPlacement house, float x, float z)
        {
            HouseShape.Measure(house, x, z, out float depth, out _, out float halfDepth, out _);
            return house.HasBackRoom && HouseShape.IsInMainRoom(house, x, z, 0.4f) && depth < -halfDepth * 2f * TownPlan.BackRoomDepth - 0.4f;
        }

        [UnityTest]
        public IEnumerator EveryKindOfRoom_IsWalkedIntoAndLeftAgain([Values(7u, 42u)] uint seed)
        {
            yield return NewAdventure(seed);
            var plan = Plan;
            foreach (var (name, part) in new (string, System.Func<BuildingPlacement, float, float, bool>)[] { ("side", IsSideRoom), ("back", IsBackRoom) })
            {
                int index = Enumerable.Range(0, plan.Buildings.Count).OrderBy(i => Apart(Spot(plan.Doorstep(i)), Rig.position)).First(i => Floor(plan, i, part).Count > 0);
                var house = plan.Buildings[index];
                bool Inside() => part(house, Rig.position.x - house.OriginX, Rig.position.z - house.OriginZ) || Floor(plan, index, part).Any(spot => Apart(spot, Rig.position) < 0.5f);
                AskedInto(index);
                yield return WalkTo(Spot(plan.Doorstep(index)));
                Assert.That(Inside(), Is.False);
                var floor = Floor(plan, index, part).OrderBy(spot => Apart(spot, Rig.position)).ToList();
                yield return WalkTo(floor.LastOrDefault(spot => Touching(spot + Vector3.up * 0.1f) == "nothing") is var clear && clear != default ? clear : floor.Last(), 0.2f); // not leaning on the bed
                Assert.That(Inside(), Is.True, $"in the {name} room of house {index}, at {Rig.position}");
                // A big back room has its beds beside the way. Whoever brushes one is up on it, and that is no hole in the boards.
                bool onTheBed = Physics.OverlapSphere(Rig.position + Vector3.up * 0.3f, 0.45f).Any(thing => thing.name.StartsWith("Bed"));
                Assert.That(Rig.position.y, onTheBed ? Is.InRange(HouseShape.FloorTop - 0.09f, 0.6f) : (NUnit.Framework.Constraints.IResolveConstraint)Is.EqualTo(HouseShape.FloorTop).Within(0.09f), $"on the boards of the {name} room of the {plan.UseOf(index)} at {Rig.position}{(onTheBed ? ", on the bed" : string.Empty)}");
                yield return Face(new Vector3(house.OriginX, 0f, house.OriginZ));
                PlayerRoutes.Picture($"{name}-room-{seed}");
                yield return Frames(3);
                yield return WalkTo(Spot(plan.Doorstep(index)));
                Assert.That(Inside(), Is.False, $"out of the {name} room again");
                Note($"seed {seed}: into the {name} room of house {index} and out again");
            }
        }

        /// <summary>One window by day, lit after dark and dark at night, from the street and from the room.</summary>
        [UnityTest]
        public IEnumerator AWindow_ShowsTheRoomAndTheStreet_AndTheLightInIt()
        {
            yield return NewAdventure();
            var plan = Plan;
            var inn = plan.Buildings[Plan.Tavern];
            var middle = new Vector3(inn.OriginX, 0f, inn.OriginZ);
            var wall = HouseShape.Walls(inn).Where(w => w.Gap == WallGap.Window && w.Number != HouseShape.SideEnd).OrderBy(w => w.Number == HouseShape.Right || w.Number == HouseShape.Left ? 0 : 1).First(); // at the side where the stair does not lie, or at the back
            Vector3 window = middle + new Vector3(wall.X, 1.55f, wall.Z), outward = new Vector3(wall.OutX, 0f, wall.OutZ);
            var pane = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.name == "WindowPane").OrderBy(r => (r.bounds.center - window).sqrMagnitude).First();
            Assert.That((pane.bounds.center - window).magnitude, Is.LessThan(0.05f));
            foreach (var hit in Physics.RaycastAll(window + outward * 2f, -outward, 4f))
                Assert.That(hit.collider.name, Is.EqualTo("WindowPane"), "nothing but glass between the street and the room");
            Assert.That(pane.sharedMaterial.color.a, Is.LessThan(0.5f), "one sees through it");

            var street = plan.Free(new GridPosition(Mathf.RoundToInt(window.x + wall.OutX * 3f), Mathf.RoundToInt(window.z + wall.OutZ * 3f)));
            yield return WalkTo(Spot(street), 0.4f);
            var fire = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.name == "HearthLight" && l.transform.position.y < HouseStair.Storey).OrderBy(l => Apart(l.transform.position, middle)).First();
            yield return Looked("window-day", window);
            Assert.That(fire.enabled, Is.True, "the innkeeper is up");
            Color day = pane.sharedMaterial.color;

            Game.WaitHours(21 - World.Time.Hour);
            yield return Looked("window-evening", window);
            Assert.That(fire.enabled, Is.True, "nine in the evening");
            Color lit = pane.sharedMaterial.color;
            Assert.That(lit.r - lit.b, Is.GreaterThan(0.3f), "a warm light falls through it");

            Game.WaitHours(4);
            yield return Looked("window-night", window);
            Assert.That(fire.enabled, Is.False, "one in the morning, everybody is asleep");
            Assert.That(pane.sharedMaterial.color.grayscale, Is.LessThan(day.grayscale * 0.5f), "and the pane is black");

            Game.WaitHours(8);
            yield return WalkTo(plan.Room(Plan.Tavern).Select(Spot).Where(s => Touching(s + Vector3.up * 0.1f) == "nothing").OrderBy(s => Apart(s, window)).First(), 0.4f);
            yield return Looked("window-from-inside", window);
        }

        private IEnumerator Looked(string picture, Vector3 at)
        {
            yield return Face(at);
            yield return Frames(45);
            PlayerRoutes.Picture(picture);
            yield return Frames(3);
        }

        /// <summary>The step under a door from three sides, dry and wet. Two surfaces in one plane would show as torn triangles.</summary>
        [UnityTest]
        [UnityPlatform(exclude = new[] { RuntimePlatform.WindowsEditor })] // nothing is drawn there
        public IEnumerator TheDoorstep_FromThreeSides([Values("clear", "rain")] string weather)
        {
            yield return NewAdventure();
            RuntimeWeatherController.ProofForce(weather);
            var plan = Plan;
            var door = RuntimeBuildingBuilder.Entrance(plan.Buildings[Plan.Tavern], out var outward);
            var aside = new Vector3(outward.z, 0f, -outward.x);
            int side = 0;
            foreach (var from in new[] { outward * 4.4f + aside * 2.2f, outward * 4.6f, outward * 4.4f - aside * 2.2f })
            {
                var spot = door + from;
                yield return WalkTo(Spot(plan.Free(new GridPosition(Mathf.RoundToInt(spot.x), Mathf.RoundToInt(spot.z)))), 0.4f);
                yield return Face(door);
                Nudge(0f, -70f);
                yield return Frames(20);
                PlayerRoutes.Picture($"doorstep-{weather}-{side++}");
                yield return Frames(3);
                Nudge(0f, 70f);
                yield return Frames(3);
            }
            RuntimeWeatherController.ProofForce(null);
        }

        [UnityTest]
        public IEnumerator TheTemple_ServesNobodyInItsDoorway()
        {
            yield return NewAdventure();
            var plan = Plan;
            Game.TakePlayerDamage(12);
            var temple = plan.Buildings[Plan.Temple];
            var door = RuntimeBuildingBuilder.Entrance(temple, out var outward);
            foreach (float metres in new[] { 1.4f, 0.15f })
            {
                if (metres < 1f) yield return OpenDoor(Object.FindObjectsByType<RuntimeDoorView>(FindObjectsSortMode.None).OrderBy(leaf => Apart(leaf.Doorway, door)).First());
                yield return WalkTo(door + outward * metres, 0.15f);
                yield return Frames(12);
                var before = (World.PlayerGold, Hero.Vitals.Health.Current);
                Assert.That(EmberPlayerInteractRaycaster.Prompt, Does.Not.Contain("wounds"), $"{metres} m before the door");
                yield return Tap(Keys.eKey);
                yield return Frames(6);
                Assert.That((World.PlayerGold, Hero.Vitals.Health.Current), Is.EqualTo(before));
                if (!Free) yield return Tap(Keys.escapeKey);
            }
        }
    }
}
