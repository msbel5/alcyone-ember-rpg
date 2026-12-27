using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Save;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-41 NIGHT-02 with the keys and the feet of the game: up the stair of the inn and of the temple, a save up there,
    /// down again, and the keeper who goes to bed.</summary>
    public sealed class StairTests : SceneDriver
    {
        private static void Put(Vector3 at, float yaw)
        {
            var feet = Rig.GetComponent<CharacterController>();
            feet.enabled = false;
            Rig.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            feet.enabled = true;
        }

        private IEnumerator Climb(HouseStair stair, bool up, bool run = false)
        {
            var feet = Rig.GetComponent<CharacterController>();
            bool struck = false;
            GridPosition from = stair.Cell(up ? 0 : 4, 0), to = stair.Cell(up ? 4 : 0, 0);
            yield return Face(Spot(to) + Vector3.up * Rig.position.y);
            float began = Time.time, lastY = Rig.position.y, jolt = 0f;
            if (run) Press(Keys.leftShiftKey);
            Press(Keys.wKey);
            while (Time.time - began < 9f && (up ? Rig.position.y < HouseStair.Storey - 0.02f : Rig.position.y > 0.2f))
            {
                yield return null;
                jolt = Mathf.Max(jolt, Mathf.Abs(Rig.position.y - lastY));
                lastY = Rig.position.y;
                struck |= (feet.collisionFlags & CollisionFlags.Above) != 0;
            }
            LetGo();
            Assert.That(struck, Is.False, $"the head struck something on the way {(up ? "up" : "down")}");
            yield return Frames(3);
            Note($"{(up ? "up" : "down")}{(run ? " at a run" : "")} in {Time.time - began:0.0} s, {jolt * 100f:0} cm at most in one picture, now {Rig.position.y:0.00} m high at {Apart(Rig.position, Spot(to)):0.0} m from the {(up ? "landing" : "foot")}");
            Assert.That(up ? Rig.position.y > HouseStair.Storey - 0.05f : Rig.position.y < 0.3f, Is.True, $"{(up ? "up" : "down")} the stair, but it ended at {Rig.position}, touching {Touching()}");
        }

        [UnityTest]
        public IEnumerator UpTheStair_ASaveUpThere_AndDownAgain([Values(false, true)] bool temple)
        {
            yield return NewAdventure();
            var plan = Game.Town.Plan;
            int house = temple ? plan.Temple : plan.Tavern, upper = plan.UpperOf(house);
            string name = temple ? "temple" : "inn";
            var stair = new HouseStair(plan.Buildings[house]);
            var foot = Spot(stair.Cell(0, 0));
            Put(foot + Vector3.up * 0.1f, 0f);
            yield return Frames(5);
            Assert.That((Game.Hands.House, Game.Hands.Floor), Is.EqualTo((house, 0)));
            yield return LookAt(Spot(stair.Cell(4, 0)) + Vector3.up * 3f);
            yield return Frames(3);
            PlayerRoutes.Picture($"stair-{name}-1-foot");

            yield return Climb(stair, up: true);
            Assert.That((Game.Hands.House, Game.Hands.Floor), Is.EqualTo((upper, 1)));
            PlayerRoutes.Picture($"stair-{name}-2-landing");
            var bed = TownThings.OfHouse(Game.Town, upper).Last(thing => thing.Id.Kind == FixtureKind.Bed);
            var beside = plan.Berths(upper).OrderBy(berth => (berth.X - bed.X) * (berth.X - bed.X) + (berth.Z - bed.Z) * (berth.Z - bed.Z)).First().Beside;
            yield return Face(Spot(beside) + Vector3.up * Rig.position.y);
            for (int cell = 0; cell < 8 && Apart(Rig.position, Spot(beside)) > 0.5f; cell++) // along the cells people walk
            {
                var here = new GridPosition(Mathf.RoundToInt(Rig.position.x), Mathf.RoundToInt(Rig.position.z), 1);
                var next = MovementService.RouteToward(Game.Town.Centre.Plus(here), Game.Town.Centre.Plus(beside), World.NavView);
                if (!next.Moved) break;
                var spot = new Vector3(next.Position.X - Game.Town.Centre.X, Rig.position.y, next.Position.Y - Game.Town.Centre.Y);
                yield return Face(spot);
                Press(Keys.wKey);
                for (int i = 0; i < 90 && Apart(Rig.position, spot) > 0.25f; i++) yield return null;
                Release(Keys.wKey);
            }
            yield return LookAt(new Vector3(bed.X, HouseStair.Storey + 0.4f, bed.Z));
            yield return Frames(3);
            Assert.That(Game.Reaches(bed.Id), Is.True, $"the bed at {bed.X:0.0}, {bed.Z:0.0} from {Rig.position}");
            PlayerRoutes.Picture($"stair-{name}-3-bed");
            var below = TownThings.OfHouse(Game.Town, house).Where(thing => thing.Id.Kind == FixtureKind.Chest).ToList();
            Assert.That(below.Any(chest => Game.Reaches(chest.Id)), Is.False);

            // Saved up there, and there again after a cold load.
            var stood = Rig.position;
            yield return Tap(Keys.f5Key);
            yield return Frames(10);
            var before = Rig;
            Object.FindFirstObjectByType<EmberSaveService>().Load();
            yield return Until(() => Rig != null && Rig != before, "the loaded world");
            yield return TheWorldStands();
            yield return Frames(30);
            Assert.That((Rig.position - stood).magnitude, Is.LessThan(0.3f), $"stood at {stood}, stands at {Rig.position}");
            Assert.That((Game.Hands.House, Game.Hands.Floor), Is.EqualTo((upper, 1)));

            Put(Spot(stair.Cell(4, 0)) + Vector3.up * (HouseStair.Storey + 0.1f), 0f);
            yield return Frames(5);
            yield return Climb(stair, up: false);
            Assert.That((Game.Hands.House, Game.Hands.Floor), Is.EqualTo((house, 0)));

            // And at a run, when nobody looks where they put their feet.
            Put(Spot(stair.Cell(4, 0)) + Vector3.up * (HouseStair.Storey + 0.1f), 0f);
            yield return Frames(5);
            yield return Climb(stair, up: false, run: true);
        }

        [UnityTest]
        public IEnumerator TheKeeper_GoesUpToBed()
        {
            yield return NewAdventure();
            var plan = Game.Town.Plan;
            var stair = new HouseStair(plan.Buildings[plan.Tavern]);
            var keeper = World.Actors.Get(Residents.BodyOf(World.NpcSeeds.First(seed => seed.Role == NpcRole.Innkeeper && seed.Home.Value == Game.CurrentSettlementKey).Id));
            Game.WaitFor((ScheduleSystem.WorkEndHour - 1 - World.Time.Hour) * 60 + 50); // ten minutes before the work ends
            Assert.That(keeper.Position.Floor, Is.Zero);
            var room = plan.Room(plan.Tavern).OrderBy(cell => cell.ManhattanDistanceTo(stair.Cell(0, 0))).Skip(2).First();
            Put(Spot(room) + Vector3.up * 0.1f, 0f);
            yield return LookAt(Spot(stair.Cell(2, 0)) + Vector3.up * 1.6f);
            yield return Until(() => ActorView.Of(keeper.Id.Value) != null, "the figure of the keeper");
            var figure = ActorView.Of(keeper.Id.Value);
            float highest = 0f, jolt = 0f, last = figure.position.y;
            int onTheSteps = 0, taken = 0;
            float began = Time.time;
            while (Time.time - began < 120f && !(keeper.Position.Equals(keeper.Home) && figure.GetComponent<ActorView>().HasArrived && figure.position.y > 2.8f))
            {
                yield return null;
                float y = figure.position.y;
                jolt = Mathf.Max(jolt, Mathf.Abs(y - last));
                if (y > 0.3f && y < 2.7f)
                {
                    var at = plan.Buildings[plan.Tavern];
                    Assert.That(stair.IsOn(figure.position.x - at.OriginX, figure.position.z - at.OriginZ) || y > 2.3f || y < 0.6f, Is.True, $"they float at {figure.position}");
                    if (onTheSteps++ % 25 == 0 && taken < 4) PlayerRoutes.Picture($"stair-keeper-{taken++}");
                }
                last = y;
                highest = Mathf.Max(highest, y);
            }
            Note($"the keeper went up in {onTheSteps} pictures, {jolt * 100f:0} cm at most between two of them, and stands {highest:0.00} m high");
            Assert.That((onTheSteps > 10, highest > 2.8f, jolt < 0.4f), Is.EqualTo((true, true, true)), $"{onTheSteps} pictures on the steps, {highest:0.00} m, {jolt:0.00} m in one");

            // At night they lie in their bed up there.
            Game.WaitFor((23 - World.Time.Hour) * 60);
            yield return Until(() => figure.GetComponent<ActorView>().Bed != null, "the bed");
            yield return Frames(30);
            var board = figure.Find("Billboard").position;
            Assert.That((board.y > HouseStair.Storey + 0.3f, board.y < HouseStair.Storey + 0.9f), Is.EqualTo((true, true)), $"they lie {board.y:0.00} m high");
            Put(Spot(plan.Room(plan.UpperOf(plan.Tavern))[0]) + Vector3.up * (HouseStair.Storey + 0.1f), 0f);
            yield return LookAt(board);
            yield return Frames(5);
            PlayerRoutes.Picture("stair-keeper-asleep");
        }
    }
}
