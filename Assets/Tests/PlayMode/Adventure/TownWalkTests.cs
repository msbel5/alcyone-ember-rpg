using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-05 in the real scene, with the body the player has.</summary>
    public sealed class TownWalkTests : SceneDriver
    {
        private static readonly string[] Starts = { "crossroads", "tavern", "forge" };
        private static readonly uint[] Seeds = { 7u, 42u, 20260u };

        [UnityTest]
        public IEnumerator EveryStart_StandsFree_AndTheTownCanBeWalked([Values(0, 1, 2)] int turn)
        {
            // Every start with every seed; the whole walk once for each start and each seed.
            for (int other = 1; other < Seeds.Length; other++)
            {
                yield return NewAdventure(Seeds[(turn + other) % Seeds.Length], Starts[turn]);
                Assert.That(Touching(), Is.EqualTo("nothing"), $"{Starts[turn]}, seed {Seeds[(turn + other) % Seeds.Length]}, at {Rig.position}");
            }
            yield return NewAdventure(Seeds[turn], Starts[turn]);
            Assert.That(Touching(), Is.EqualTo("nothing"), $"{Starts[turn]}, seed {Seeds[turn]}, at {Rig.position}");

            var plan = Plan;
            float since = Time.time;
            yield return WalkTo(Room(plan, Plan.Tavern));
            yield return WalkTo(Standing(plan.Free(new GridPosition(0, 4))));
            yield return WalkTo(Room(plan, Plan.Shop));
            var bench = Spot(plan.Bench);
            yield return WalkTo(plan.Room(Plan.Shop).Select(Spot).Where(s => Apart(s, bench) < 2f && Touching(s + Vector3.up * 0.1f) == "nothing")
                .OrderBy(s => Apart(s, bench)).First(), 0.4f);
            yield return Until(() => EmberPlayerInteractRaycaster.Prompt != "", "something to use at the bench");
            string bythebench = EmberPlayerInteractRaycaster.Prompt;
            var outermost = plan.Buildings.OrderByDescending(b => b.OriginX * b.OriginX + b.OriginZ * b.OriginZ).First();
            var outward = new Vector3(outermost.OriginX, 0f, outermost.OriginZ);
            outward += outward.normalized * 12f;
            yield return WalkTo(Spot(plan.Free(new GridPosition(Mathf.RoundToInt(outward.x), Mathf.RoundToInt(outward.z)))));
            Note($"{Starts[turn]}, seed {Seeds[turn]}: inn, square, workshop ('{bythebench}') and out of town in {Time.time - since:0} s of walking.");
        }

        /// <summary>TOWN-03 for the eye: one spot by day, in the rain and by night, all the way round, then into the inn and out.</summary>
        [UnityTest]
        [UnityPlatform(exclude = new[] { RuntimePlatform.WindowsEditor })] // nothing is drawn there
        public IEnumerator OneSpot_ByDayInTheRainAndByNight_AllTheWayRound()
        {
            yield return NewAdventure();
            yield return WalkTo(Spot(Plan.Free(new GridPosition(0, 6))), 0.3f);
            foreach (string when in new[] { "day", "rain", "night" })
            {
                RuntimeWeatherController.ProofForce(when == "rain" ? "rain" : "clear");
                if (when == "night") Game.WaitHours(14);
                yield return Frames(90);
                yield return AllTheWayRound("town-" + when);
            }
            Game.WaitHours(12);
            yield return WalkTo(Spot(Plan.Doorstep(Plan.Tavern)));
            PlayerRoutes.Picture("inn-from-the-door");
            yield return WalkTo(Room(Plan, Plan.Tavern));
            yield return AllTheWayRound("inn-inside");
            yield return WalkTo(Spot(Plan.Free(new GridPosition(0, 6))), 0.3f);
            PlayerRoutes.Picture("inn-left-again");
            yield return Frames(3);
            RuntimeWeatherController.ProofForce(null);
        }

        private IEnumerator AllTheWayRound(string name)
        {
            for (int turn = 0; turn < 360; turn += 45)
            {
                yield return Face(Rig.position + Quaternion.Euler(0f, turn, 0f) * Vector3.forward);
                yield return Frames(9);
                PlayerRoutes.Picture($"{name}-{turn:000}");
                yield return Frames(3);
            }
        }

        [UnityTest]
        public IEnumerator ThroughOneDay_NobodyStandsInAWall()
        {
            yield return NewAdventure();
            var bad = new List<string>();
            const float girth = 0.12f, shin = HouseStair.Storey / (HouseStair.Cells * HouseStair.StepsPerCell) + girth + 0.01f; // over the next step of a stair
            for (int hour = 0; hour < 24; hour++)
            {
                Game.WaitHours(1);
                yield return Frames(40);
                foreach (var view in ActorView.Shown)
                {
                    foreach (float height in new[] { shin, 1.5f })
                    {
                        var solid = Physics.OverlapSphere(view.transform.position + Vector3.up * height, girth, ~(1 << 2), QueryTriggerInteraction.Ignore)
                            .Where(c => c.GetComponentInParent<ActorView>() == null).Select(c => c.name).ToList();
                        if (solid.Count > 0)
                            bad.Add($"{World.Time.Hour}:00 {view.name} at {view.transform.position} ({(height > 1f ? "head" : "feet")}) in {string.Join(", ", solid)}");
                    }
                }
            }
            Assert.That(bad, Is.Empty, string.Join("\n", bad.Take(20)));
        }

        [UnityTest]
        public IEnumerator TheHost_AnswersInTheRoom_NotFromTheDoor()
        {
            yield return NewAdventure();
            Game.WaitHours(3); // the house is open by now
            yield return Frames(60);
            var plan = Plan;
            var here = new SettlementId(Game.CurrentSettlementKey);
            var host = World.Actors.Get(Residents.BodyOf(World.NpcSeeds.First(n => n.Role == NpcRole.Innkeeper && n.Home.Equals(here)).Id));
            var inn = plan.Buildings[Plan.Tavern];
            yield return WalkTo(Spot(plan.Doorstep(Plan.Tavern)));
            yield return Face(new Vector3(inn.OriginX, 0f, inn.OriginZ));
            yield return Frames(30);
            Assert.That(EmberPlayerInteractRaycaster.Prompt, Does.Not.Contain(host.Name));
            yield return TalkTo(host.Id);
            Assert.That(World.TalkingTo, Is.EqualTo(host.Id));
        }

        [UnityTest]
        public IEnumerator NobodyBarsTheWay()
        {
            yield return NewAdventure();
            yield return WalkTo(Spot(Plan.Free(new GridPosition(0, 6))));
            for (int day = 0; day < 2; day++) // and not after a night either, when they get up again
            {
                var someone = ActorView.Shown.Where(v => Mathf.Abs(v.transform.position.y - Rig.position.y) < 0.3f && BuildingAccessibilityVolume.All.All(b => !b.Contains(v.transform.position)))
                    .OrderBy(v => Apart(v.transform.position, Rig.position)).First();
                yield return Face(someone.transform.position);
                float nearest = 9f;
                for (int frame = 0; frame < 600 && nearest >= 0.7f; frame++) // straight at them, wherever they go meanwhile
                {
                    Steer(someone.transform.position);
                    yield return null;
                    nearest = Mathf.Min(nearest, Apart(someone.transform.position, Rig.position));
                }
                // The two bodies touch at 0.75 metres.
                Assert.That(nearest, Is.LessThan(0.7f), $"day {day}: {someone.name} at {someone.transform.position} stopped the player at {Rig.position}, ahead {Ahead(someone.transform.position - Rig.position)}");
                var met = Rig.position;
                Hold(Keys.wKey, true);
                yield return Frames(30);
                Hold(Keys.wKey, false);
                Assert.That(Apart(met, Rig.position), Is.GreaterThan(1f), $"day {day}: and past {someone.name}, ahead {Ahead(Rig.forward)}");
                Game.WaitHours(24);
                yield return Frames(60);
            }
        }

        // The free spot nearest the middle of a front room. The counter or a table may have the middle itself.
        private static Vector3 Room(TownPlan plan, int building) => plan.Room(building).Select(Spot)
            .First(spot => Touching(spot + Vector3.up * 0.1f) == "nothing");

        private static Vector3 Standing(GridPosition cell) => Spot(cell);
    }
}
