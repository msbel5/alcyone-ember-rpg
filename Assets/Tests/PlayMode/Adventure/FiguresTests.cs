using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Actors.Actions;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>Writes down where a figure is drawn, after everybody who moves it has had a turn.</summary>
    [DefaultExecutionOrder(9000)]
    public sealed class FigureEye : MonoBehaviour
    {
        public readonly List<(Vector3 Root, float Sole)> Seen = new List<(Vector3, float)>();
        private SpriteRenderer _sprite;

        private void Awake() => _sprite = GetComponentsInChildren<SpriteRenderer>(true).First(s => s.name == "Billboard");
        private void LateUpdate() => Seen.Add((transform.position, _sprite.transform.position.y));
        public Vector3 Body => _sprite.bounds.center;
    }

    /// <summary>FRP-28 BODY-01 to 03: what the player sees of somebody is where the simulation has them.</summary>
    public sealed class FiguresTests : SceneDriver
    {
        /// <summary>
        /// Who has to be seen here, asked of the world and not of the picture: whoever lives here and is not out on the road,
        /// whoever is passing through, and the friends of the player. A town with more people than the scene draws shows the
        /// nearest ones. The others are counted as far away.
        /// </summary>
        private static List<(ActorView View, ActorRecord Actor)> Census(out List<string> wrong, out int farAway)
        {
            ulong here = Game.CurrentSettlementKey;
            var all = World.Actors.Records.Where(a => a.IsAlive && a.Role != ActorRole.Player && (CompanionService.IsCompanion(World, a.Id)
                || (Wayfarers.IsAway(World, a.Id) ? Wayfarers.IsMetIn(World, a.Id, here) : Residents.SeedOf(World, a.Id)?.Home.Value == here))).ToList();
            var far = all.ToDictionary(a => a.Id, a => Apart(Local(a.Position), Rig.position));
            float limit = all.Count <= RuntimeNpcDensity.Cap ? float.MaxValue : Mathf.Min(80f, far.Values.OrderBy(metres => metres).ElementAt(RuntimeNpcDensity.Cap - 1) - 12f);
            var drawn = ActorView.Shown.Where(v => v.HasDomainActorId).ToLookup(v => v.DomainActorId);
            wrong = new List<string>();
            farAway = 0;
            var pairs = new List<(ActorView, ActorRecord)>();
            foreach (var actor in all)
            {
                var views = drawn[actor.Id].ToList();
                if (far[actor.Id] > limit && views.Count == 0) { farAway++; continue; }
                if (views.Count == 0) { wrong.Add($"{actor.Name} is here at {Local(actor.Position)} and nobody is to be seen"); continue; }
                if (views.Count > 1) wrong.Add($"{actor.Name} is to be seen {views.Count} times");
                var picture = views[0].GetComponentsInChildren<SpriteRenderer>(true).FirstOrDefault(s => s.name == "Billboard");
                if (picture == null || !picture.enabled && views[0].GetComponent<RuntimeFigureBody>()?.IsShown != true || !picture.gameObject.activeInHierarchy || picture.sprite == null || picture.color.a < 0.2f) wrong.Add($"{actor.Name} stands there and is not drawn");
                pairs.Add((views[0], actor));
            }
            foreach (var stranger in drawn.Where(row => !far.ContainsKey(row.Key) && World.Actors.TryGet(row.Key, out var someone) && someone.IsAlive)) wrong.Add($"{World.Actors.Get(stranger.Key).Name} is drawn here and is somewhere else");
            return pairs;
        }

        /// <summary>People of this place who live behind a door. An outlaw sleeps under the open sky.</summary>
        private static List<(ActorView View, ActorRecord Actor)> Residents_()
        {
            var seen = Census(out var wrong, out _);
            Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
            return seen.Where(p => Residents.SeedOf(World, p.Actor.Id) is { } seed && seed.Home.Value == Game.CurrentSettlementKey && seed.Role != NpcRole.Outlaw && seed.Role != NpcRole.Bandit
                && !CompanionService.IsCompanion(World, p.Actor.Id)).ToList();
        }

        private static Vector3 Local(GridPosition cell)
        {
            var origin = Game.BillboardOriginCell();
            return new Vector3(cell.X - origin.X, 0f, cell.Y - origin.Y);
        }

        private static int House(Vector3 at) => BuildingAccessibilityVolume.All.ToList().FindIndex(house => house.Contains(at));

        private static void WaitUntil(int hour, int minute)
        {
            int ahead = (hour * 60 + minute - (World.Time.Hour * 60 + World.Time.Minute) + 1440) % 1440;
            Game.WaitHours(ahead / 60);
            Game.AdvanceTick(Game.TickIndex + ahead % 60);
        }

        private static List<string> NotAtHome()
        {
            var wrong = new List<string>();
            var beds = new HashSet<Berth>();
            foreach (var (view, actor) in Residents_())
            {
                var body = view.GetComponent<FigureEye>() is { } eye ? eye.Body : view.transform.position;
                int home = House(Local(actor.Home)), seen = House(body);
                if (actor.Role == ActorRole.Guard && actor.ActionState.CurrentAction != ActorActionType.Sleep) continue; // one of them has the watch tonight
                if (actor.ActionState.CurrentAction != ActorActionType.Sleep) wrong.Add($"{actor.Name} is not asleep but {actor.ActionState.CurrentAction}");
                else if (home < 0 || home != seen) wrong.Add($"{actor.Name} sleeps at {body}, in house {seen}, and lives at {Local(actor.Home)}, in house {home}");
                else
                {
                    var origin = Game.BillboardOriginCell();
                    var bed = Plan.BerthBeside(actor.Home.Translate(-origin.X, -origin.Y));
                    if (bed == null || !beds.Add(bed)) wrong.Add($"{actor.Name} has no bed of their own at {Local(actor.Home)}");
                    else if (Apart(body, new Vector3(bed.X, 0f, bed.Z)) > 0.25f || Mathf.Abs(body.y - bed.Beside.Floor * HouseStair.Storey - (bed.IsBed ? 0.5f : 0.12f)) > 0.04f)
                        wrong.Add($"{actor.Name} lies at {body} and the {(bed.IsBed ? "bed" : "mat")} is at {bed.X:0.0}, {bed.Z:0.0}");
                }
            }
            return wrong;
        }

        private static IEnumerator Watched()
        {
            foreach (var (view, _) in Residents_())
                if (view.GetComponent<FigureEye>() == null) view.gameObject.AddComponent<FigureEye>();
            yield return Frames(3);
        }

        /// <summary>FRP-37B: the eye of these tests is tried first. Somebody hidden, somebody drawn twice and somebody who lies on
        /// the wrong side of a wall are each found out and named.</summary>
        [UnityTest]
        public IEnumerator TheseTests_SeeWhoIsMissing_WhoIsThereTwice_AndWhoLiesInTheStreet()
        {
            yield return NewAdventure();
            WaitUntil(3, 0);
            yield return Frames(150);
            yield return Watched();
            var (view, actor) = Residents_()[0];
            Assert.That(NotAtHome(), Is.Empty);
            var picture = view.GetComponentsInChildren<SpriteRenderer>(true).First(s => s.name == "Billboard");

            picture.enabled = false;
            Census(out var wrong, out _);
            picture.enabled = true;
            Assert.That(wrong, Has.Count.EqualTo(1).And.Some.Contains(actor.Name + " stands there and is not drawn"));

            view.gameObject.SetActive(false);
            Census(out wrong, out _);
            view.gameObject.SetActive(true);
            Assert.That(wrong, Has.Count.EqualTo(1).And.Some.Contains(actor.Name).And.Some.Contains("nobody is to be seen"));

            var twin = Object.Instantiate(view.gameObject, view.transform.parent);
            Census(out wrong, out _);
            Object.DestroyImmediate(twin);
            Assert.That(wrong, Has.Count.EqualTo(1).And.Some.Contains(actor.Name + " is to be seen 2 times"));

            var bed = picture.transform.position;
            var door = RuntimeBuildingBuilder.Entrance(Plan.Buildings[House(Local(actor.Home))], out var outward);
            picture.transform.position = new Vector3(door.x, bed.y, door.z) + outward * 1.5f;
            var asleep = NotAtHome();
            picture.transform.position = bed;
            Assert.That(asleep, Has.Count.EqualTo(1).And.Some.Contains(actor.Name + " sleeps at"));
            Census(out wrong, out _);
            Assert.That(wrong, Is.Empty, "and all is well again");
        }

        /// <summary>The same count in a large town, by day in two places of it: nobody near is missing and nobody is there twice.</summary>
        [UnityTest]
        public IEnumerator InALargeTown_EverybodyNearIsSeen_AndTheRestIsCounted()
        {
            yield return NewAdventure(7u, "crossroads", "wanderer", shortAdventure: false);
            var city = World.Overland.Settlements.Where(s => World.Overland.FactsOf(s.Id)?.People > 0).OrderByDescending(s => World.Overland.FactsOf(s.Id).People).First();
            yield return JourneyHands.SetDownInFor(city.Id);
            for (int walk = 0; walk < 2; walk++)
            {
                yield return Frames(90);
                var seen = Census(out var wrong, out int farAway);
                Assert.That(wrong, Is.Empty, string.Join("\n", wrong));
                Note($"{city.Name}, {World.Overland.FactsOf(city.Id).People} people: {seen.Count} of those who are about are seen, {farAway} are too far away to be drawn");
                Assert.That(seen.Count, Is.GreaterThan(10));
                Assert.That(seen.Max(p => Apart(p.View.transform.position, Local(p.Actor.Position))), Is.LessThan(6f), "and each is where the world has them");
                if (walk == 0) yield return WalkTo(Spot(Plan.Doorstep(Plan.Homes().OrderBy(house => Mathf.Abs(Apart(Rig.position, Spot(Plan.Doorstep(house))) - 45f)).First())), 1.2f);
            }
        }

        [UnityTest]
        public IEnumerator AtNight_EverybodyIsSeenAsleepAtHome([Values(7u, 11u, 42u, 101u, 777u, 2024u, 325615775u)] uint seed)
        {
            yield return NewAdventure(seed);
            WaitUntil(3, 0);
            yield return Frames(150);
            Assert.That(Residents_().Count, Is.GreaterThan(7));
            yield return Watched();
            Assert.That(NotAtHome(), Is.Empty, string.Join("\n", NotAtHome()));

            // A side room is lower than the words over a head. From the street nobody reads them over the roof.
            yield return Until(() => !Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Any(sign => sign.name is "ActivityLabel" or "PoseIcon" or "EventEcho"
                && sign.enabled && !InteractProp.UnderOneRoof(Rig.position, sign.transform.position)), "the last sign over a roof to go out");
        }

        /// <summary>A save from before beds had a place: homes in a wall, in the street and all in one cell.</summary>
        [UnityTest]
        public IEnumerator AnOldSave_GivesEverybodyABed()
        {
            yield return NewAdventure();
            WaitUntil(2, 0);
            var street = World.Actors.Get(Residents_()[0].Actor.Id).DayAnchor;
            int which = 0;
            foreach (var (_, actor) in Residents_())
            {
                actor.Rehome(which % 3 == 0 ? street : which % 3 == 1 ? actor.Home.Translate(0, 1) : actor.Home.Translate(2, 0), actor.DayAnchor);
                actor.MoveTo(actor.Home);
                if (World.Reservations.TryGetByActor(actor.Id.Value, out var row)) row.ItemTag = $"bed:{actor.Home.X}:{actor.Home.Y}";
                which++;
            }
            yield return Tap(Keys.f5Key);
            var before = Rig;
            yield return Tap(Keys.f9Key);
            yield return Until(() => Rig != before && Rig != null, "the load");
            yield return TheWorldStands();
            yield return Frames(200); // the ones who had lost their bed lie down again
            yield return Watched();
            Assert.That(NotAtHome(), Is.Empty, "right after the load\n" + string.Join("\n", NotAtHome()));
            WaitUntil(3, 0);
            yield return Frames(90);
            Assert.That(NotAtHome(), Is.Empty, "a night later\n" + string.Join("\n", NotAtHome()));
        }

        [UnityTest]
        public IEnumerator WhoeverIsWokenOrGetsUp_StandsBesideTheBed()
        {
            yield return NewAdventure();
            WaitUntil(3, 0);
            yield return Frames(90);
            var friend = Residents_().First(p => p.View.GetComponent<NightCurfewView>().LiesDown);
            Assert.That(CompanionService.TryRecruit(World, friend.Actor.Id, null, out var why, 1000), Is.True, why);
            yield return Until(() => !friend.View.GetComponent<NightCurfewView>().LiesDown && Apart(friend.View.transform.position, Rig.position) < 5f, "the friend to get up and come", 1800);
            Assert.That(friend.View.GetComponentInChildren<Collider>().enabled, Is.True, "one can talk to a friend who is awake");

            WaitUntil(5, 58);
            yield return Frames(30);
            var asleep = Residents_().Where(p => p.View.GetComponent<NightCurfewView>().LiesDown).Select(p => (p.View, p.Actor, House: House(Local(p.Actor.Home)))).ToList();
            Assert.That(asleep.Count, Is.GreaterThan(7));
            foreach (var (view, actor, house) in asleep)
                Assert.That(House(view.transform.position), Is.EqualTo(house), actor.Name + " gets up on the wrong side of the wall");
            yield return Until(() => asleep.All(p => !p.View.GetComponent<NightCurfewView>().LiesDown), "everybody to get up", 900);
            Assert.That(asleep.All(p => p.View.transform.Find("Billboard").up.y > 0.9f), Is.True, "they stand upright");
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(t => t.name == "SleepingMat"), Is.False, "the mats are rolled up");
        }

        /// <summary>The evening is watched frame by frame: out of the street, through the door, into the bed.</summary>
        [UnityTest]
        public IEnumerator TheWayToBed_LeadsThroughTheDoor([Values(7u, 325615775u)] uint seed)
        {
            yield return NewAdventure(seed);
            WaitUntil(14, 10); // before they are tired and go home
            yield return Frames(90);
            Assert.That(Residents_().Count(p => House(p.View.transform.position) < 0), Is.GreaterThan(4), "people in the street");
            var eyes = Residents_().Select(p => (p.View, p.Actor, Eye: p.View.gameObject.AddComponent<FigureEye>())).ToList();
            var through = new List<string>();
            float farthest = 0f;
            for (int frame = 0, bedtime = 9000; frame < bedtime; frame++)
            {
                if (bedtime == 9000 && frame % 60 == 59 && eyes.Count(p => House(p.View.transform.position) < 0) < 3)
                {
                    Debug.Log($"[Figures] everybody is home at {World.Time.Hour}:{World.Time.Minute:00}");
                    WaitUntil(21, 58);
                    yield return Frames(45); // skipped hours put everybody where they are by then
                    foreach (var (_, _, eye) in eyes) eye.Seen.Clear();
                    bedtime = frame + 700;
                }
                yield return null;
                foreach (var (view, actor, eye) in eyes)
                {
                    int last = eye.Seen.Count - 1;
                    if (last < 1) continue;
                    Vector3 from = eye.Seen[last - 1].Root + Vector3.up, to = eye.Seen[last].Root + Vector3.up;
                    farthest = Mathf.Max(farthest, Apart(to, Local(actor.Position)));
                    foreach (var hit in Physics.RaycastAll(from, to - from, Apart(from, to), ~0, QueryTriggerInteraction.Ignore))
                        if (hit.collider.name.Contains("Wall") && through.Count < 9) through.Add($"{actor.Name} walks through {hit.collider.name} at {to}, {World.Time.Hour}:{World.Time.Minute:00}");
                }
            }
            Assert.That(through, Is.Empty, string.Join("\n", through));
            Assert.That(farthest, Is.LessThan(5f), "a figure lags behind its person");
            Assert.That(NotAtHome(), Is.Empty, string.Join("\n", NotAtHome()));
        }

        /// <summary>FRP-32 FIG-01: ten steps and a turn, and what somebody carries is still in the same hand. Nobody wears a mark either.</summary>
        [UnityTest]
        public IEnumerator WhateverIsCarried_StaysInTheSameHand()
        {
            yield return NewAdventure();
            WaitUntil(11, 40); // on the way to the table and back to work
            var from = Residents_().ToDictionary(p => p.Actor.Name, p => (Last: p.View.transform.position, Way: 0f, Turns: 0, Heading: Vector3.zero));
            var pictures = Residents_().ToDictionary(p => p.Actor.Name, p => p.View.transform.Find("Billboard").GetComponent<SpriteRenderer>());
            for (int frame = 0; frame < 2400; frame++)
            {
                yield return null;
                foreach (var (view, actor) in Residents_())
                {
                    var (last, way, turns, heading) = from[actor.Name];
                    var step = view.transform.position - last;
                    step.y = 0f;
                    if (step.magnitude > 0.002f)
                    {
                        var now = step.normalized;
                        if (heading != Vector3.zero && Vector3.Angle(now, heading) > 40f) turns++;
                        heading = now;
                    }
                    from[actor.Name] = (view.transform.position, way + step.magnitude, turns, heading);
                    var picture = pictures[actor.Name];
                    Assert.That(picture.flipX || picture.transform.lossyScale.x < 0f, Is.False, $"{actor.Name} was turned over after {way:0.0} m");
                    Assert.That(view.GetComponentsInChildren<SpriteRenderer>().Count(s => s.enabled && s.name != "Billboard" && s.name.Contains("Gear")), Is.Zero);
                }
            }
            var walkers = from.Where(p => p.Value.Way > 7f && p.Value.Turns > 0).ToList(); // ten steps of 0.7 metres
            Note($"{walkers.Count} people walked more than ten steps and turned: " + string.Join(", ", walkers.Select(p => $"{p.Key} {p.Value.Way:0} m, {p.Value.Turns} turns")));
            Assert.That(walkers.Count, Is.GreaterThan(2));
        }

        /// <summary>FIELD-01, for the eye as well: somebody goes home past the player who stands in the doorway, sleeps in
        /// the bed and gets up beside it. What is written down is the same person at the same moment.</summary>
        [UnityTest]
        public IEnumerator AnEvening_FromTheStreetToTheMorning()
        {
            yield return NewAdventure();
            WaitUntil(14, 10);
            yield return Frames(30);
            Berth BedOf(ActorRecord who)
            {
                var origin = Game.BillboardOriginCell();
                return Plan.BerthBeside(who.Home.Translate(-origin.X, -origin.Y));
            }
            var (view, actor) = Residents_().Where(p => House(p.View.transform.position) < 0 && p.Actor.Role != ActorRole.Guard) // the watch may be up all night
                .OrderBy(p => BedOf(p.Actor).IsBed ? 0 : 1).ThenBy(p => Apart(Local(p.Actor.Home), Rig.position)).First();
            var bed = BedOf(actor);
            int house = House(Local(actor.Home));
            AskedInto(house); // they lock up when they go to bed
            var door = RuntimeBuildingBuilder.Entrance(Plan.Buildings[house], out var outward);
            yield return WalkTo(door + outward * 0.6f, 0.4f);
            var curfew = view.GetComponent<NightCurfewView>();
            var eye = view.gameObject.AddComponent<FigureEye>();
            string At() => $"{World.Time.Hour:00}:{World.Time.Minute:00} {actor.Name} {actor.ActionState.CurrentAction}: the simulation at {Local(actor.Position)}, "
                + $"the figure at {view.transform.position} in house {House(view.transform.position)}, the body at {eye.Body}, lies {curfew.LiesDown}";
            Note($"{actor.Name} lives in house {house}, bed at {bed.X:0.0}, {bed.Z:0.0}; the player stands in the doorway at {Rig.position}");
            PlayerRoutes.Film("evening");
            int minute = -1;
            for (int look = 0; look < 600 && !curfew.LiesDown; look++)
            {
                if (World.Time.Hour < 21 && look > 60 && House(view.transform.position) == house && view.HasArrived) WaitUntil(21, 58);
                yield return Face(view.transform.position);
                yield return Frames(4);
                if (World.Time.Minute != minute && (minute = World.Time.Minute) % 3 == 0) Note(At());
            }
            Assert.That(curfew.LiesDown, Is.True, "still up: " + At());
            yield return WalkTo(Local(actor.Home), 0.9f);
            yield return Face(new Vector3(bed.X, 0f, bed.Z));
            Nudge(0f, -260f);
            int before = eye.Seen.Count;
            yield return Frames(150);
            var night = eye.Seen.Skip(before).ToList();
            Note(At());
            Note($"five seconds in bed: the picture moves {(night.Max(s => s.Sole) - night.Min(s => s.Sole)) * 1000f:0.0} mm");
            Assert.That(Apart(eye.Body, new Vector3(bed.X, 0f, bed.Z)), Is.LessThan(0.25f));
            Assert.That(night.Max(s => s.Sole) - night.Min(s => s.Sole), Is.LessThan(0.005f));
            Game.WaitHours(5);
            WaitUntil(5, 57);
            for (int look = 0; look < 200 && curfew.LiesDown; look++) yield return Frames(4);
            yield return Frames(60);
            Note(At());
            PlayerRoutes.Film(null);
            Assert.That(House(view.transform.position), Is.EqualTo(house), "gets up at home");
            Assert.That(curfew.LiesDown, Is.False);
        }

        [UnityTest]
        public IEnumerator WhoeverRests_KeepsTheirHeight([Values(30, 60)] int rate, [Values(12, 3)] int hour)
        {
            yield return NewAdventure();
            WaitUntil(hour, 0);
            FrameTime = 1f / rate;
            yield return Frames(rate * 5);
            var eyes = Residents_().Select(p => (p.Actor, Eye: p.View.gameObject.AddComponent<FigureEye>())).ToList();
            yield return Frames(rate * 10);
            var restless = new List<string>();
            int indoors = 0;
            float most = 0f;
            foreach (var (actor, eye) in eyes)
            {
                // Frames in which this person neither came nor went.
                var still = Enumerable.Range(1, eye.Seen.Count - 1).Where(i => Apart(eye.Seen[i].Root, eye.Seen[i - 1].Root) < 0.0005f).Select(i => eye.Seen[i]).ToList();
                if (still.Count < rate) continue;
                if (House(still[0].Root) >= 0) indoors++;
                float root = still.Max(s => s.Root.y) - still.Min(s => s.Root.y), sole = still.Max(s => s.Sole) - still.Min(s => s.Sole);
                most = Mathf.Max(most, root, sole);
                if (root > 0.005f || sole > 0.005f) restless.Add($"{actor.Name} in house {House(still[0].Root)}: the figure moves {root * 100f:0.0} cm up and down, its picture {sole * 100f:0.0} cm");
            }
            Note($"{rate} pictures a second at {hour}:00, {eyes.Count} people, {indoors} of them at rest indoors, nobody moves more than {most * 1000f:0.0} mm up or down");
            Assert.That(indoors, Is.GreaterThan(0));
            Assert.That(restless, Is.Empty, string.Join("\n", restless));
        }
    }
}
