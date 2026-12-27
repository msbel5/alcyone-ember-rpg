using System;
using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Save;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-30C and D, ROAD-02, 03, 06 and 08 with the player's own hands: halting between two places, camping there,
    /// standing on a ship and walking from one village into the next.</summary>
    public sealed class RoadTests : JourneyHands
    {
        private static float Ground(Vector3 at) => Game.HeightAt(at.x, at.z);

        private static void StandsInOpenLand()
        {
            var under = Game.Ground.At(Game.PlayerSpot);
            Assert.That((World.OpenLand.HasValue, Game.CurrentSettlementKey), Is.EqualTo((true, 0UL)));
            Assert.That(under.IsWater, Is.False, "nobody stands in water");
            Assert.That(Rig.position.y, Is.EqualTo(Ground(Rig.position)).Within(0.4f), "the body is on the ground");
            Assert.That(Touching(), Is.EqualTo("nothing"));
            Assert.That(ActorView.Shown.Count(view => view.HasDomainActorId && !CompanionService.IsCompanion(World, view.DomainActorId)), Is.EqualTo(0), "nobody of a town is out here");
            Assert.That(Shows("open land"), Is.True, Everything);
        }

        /// <param name="day">The part of the day on the road after which the player says stop.</param>
        [UnityTest]
        public IEnumerator AHalt_StandsOnTheRoad_AndTheMapLeadsOn([Values(0.05f, 0.5f, 0.95f)] float day, [Values("button", "key")] string how)
        {
            yield return NewAdventure();
            ulong delve = World.MainQuest.FinalDelveId;
            long left = World.Time.TotalMinutes;
            yield return SetOutFor(delve, false);
            yield return Until(() => Game.Journey.Spent >= day * Day, "that part of the day", 3000);
            yield return Halt(how);
            int spent = Game.Journey.Spent;
            Assert.That(spent, Is.InRange(day * Day, Day - 1));
            Assert.That(World.Time.TotalMinutes - left, Is.InRange(spent, spent + 2));
            StandsInOpenLand();
            Assert.That(Game.Ground.At(Game.PlayerSpot).Track, Is.GreaterThan(0.9), "on the road itself");
            Assert.That((World.MainQuest.Act, World.Camp.HasValue), Is.EqualTo((1, false)));
            Assert.That(Stored("auto").playerPosition.magnitude, Is.LessThan(3f), "the halt is a checkpoint");
            yield return Frames(20);
            Assert.That(GameObject.Find("SignPost"), Is.Not.Null, "a post at the road says where it leads");
            PlayerRoutes.Picture($"halt-{day:0.00}");
            yield return Frames(3);
            yield return Tap(Keys.mKey);
            yield return Until(() => Shows("World Map"), "the map");
            Assert.That(Shows("CONTINUE ·") && Shows("GIVE UP THIS JOURNEY"), Is.True, Everything);
            var before = Rig;
            yield return Click("CONTINUE ·");
            yield return Until(() => Rig != before && Game != null && Game.CurrentSettlementKey == delve, "the arrival", 3000);
            Assert.That(World.Time.TotalMinutes - left, Is.InRange(Day, Day + 20), "not a minute more than the map said");
        }

        [UnityTest]
        public IEnumerator ACamp_IsKept_AndTheWayGoesOnFromWhereTheBodyIs()
        {
            yield return NewAdventure();
            var friend = World.Actors.Records.First(a => a.Role == ActorRole.Talker && a.IsAlive && a.Position.ChebyshevDistanceTo(Hero.Position) < 60);
            Assert.That(CompanionService.TryRecruit(World, friend.Id, null, out var why, 1000), Is.True, why);
            ulong delve = World.MainQuest.FinalDelveId;
            yield return SetOutFor(delve, false);
            yield return Until(() => Game.Journey.Spent >= 600, "the middle of the day", 3000);
            yield return Halt("button");
            StandsInOpenLand();

            // Forty steps off the road, then a night by the fire.
            var halt = Game.PlayerSpot;
            yield return StepAside(40f);
            Assert.That(Game.PlayerSpot.MetresTo(halt, World.Overland), Is.InRange(34d, 46d));
            Assert.That(Rig.position.y, Is.EqualTo(Ground(Rig.position)).Within(0.4f));
            int meals = JourneyRules.Meals(World), spent = Game.Journey.Spent;
            yield return Tap(Keys.hKey);
            yield return Until(() => Shows("SLEEP UNTIL DAWN"), "the page to rest");
            yield return Tap(Keys.hKey);
            yield return Until(() => Shows("You make camp."), "the camp");
            PlayerRoutes.Picture("camp-page");
            yield return Until(() => Free && World.Time.Hour >= 6 && World.Time.Hour < 12, "the dawn", 3000);
            Assert.That(meals - JourneyRules.Meals(World), Is.EqualTo(Mathf.Min(2, meals)), "one meal for each of the two");
            Assert.That(Game.Journey.Spent, Is.EqualTo(spent), "a night takes nobody along the road");
            Assert.That(NpcSays(friend.Id), Does.Contain("we camped").And.Contain("first watch"));
            yield return Frames(30);
            var fire = GameObject.Find("Camp");
            Assert.That(fire, Is.Not.Null);
            Assert.That(Apart(fire.transform.position, Rig.position), Is.LessThan(4f));
            yield return Face(Rig.position - (fire.transform.position - Rig.position)); // a step back, to see all of it
            Press(Keys.sKey);
            yield return Frames(45);
            Release(Keys.sKey);
            yield return Face(fire.transform.position);
            yield return Frames(30);
            PlayerRoutes.Picture("camp-morning");
            yield return Frames(3);
            var figure = ActorView.Of(friend.Id.Value);
            Assert.That(figure, Is.Not.Null, "the friend is there");
            Assert.That(figure.position.y, Is.EqualTo(Ground(figure.position)).Within(0.35f), "and on the ground");

            var kept = (Spot: Game.PlayerSpot, World.Camp, World.Time.TotalMinutes, Meals: JourneyRules.Meals(World), World.PlayerGold, Game.Journey.Spent, Game.Journey.Leg);
            float yaw = Yaw;
            yield return Tap(Keys.f5Key);
            yield return NewAdventure(42u);
            yield return QuickLoad();
            Assert.That((World.Camp, JourneyRules.Meals(World), World.PlayerGold, Game.Journey.Spent, Game.Journey.Leg), Is.EqualTo((kept.Camp, kept.Meals, kept.PlayerGold, kept.Spent, kept.Leg)));
            Assert.That(World.Time.TotalMinutes, Is.InRange(kept.TotalMinutes, kept.TotalMinutes + 3));
            Assert.That(Game.PlayerSpot.MetresTo(kept.Spot, World.Overland), Is.LessThan(1.5), "nobody is drawn back to an older spot");
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, Yaw)), Is.LessThan(1f));
            yield return Frames(30);
            Assert.That(GameObject.Find("Camp"), Is.Not.Null, "the fire is still there");
            Assert.That(ActorView.Of(friend.Id.Value), Is.Not.Null);
            StandsInOpenLand();

            // Farther than the camp is wide: the old way is not gone back to, the new one begins here.
            yield return StepAside(45f);
            Assert.That(Game.HasLeftTheWay, Is.True);
            yield return Tap(Keys.mKey);
            yield return Until(() => Shows("World Map"), "the map");
            Assert.That(Texts("CONTINUE ·"), Is.Empty, Everything);
            var here = Game.PlayerSpot;
            string goal = World.Overland.Settlements.First(s => s.Id.Value == delve).Name;
            yield return Click(goal);
            var before = Rig;
            yield return Click("TRAVEL ·");
            Assert.That(Game.Journey.Start.MetresTo(here, World.Overland), Is.LessThan(1.5));
            yield return Until(() => Rig != before && Game != null && Game.CurrentSettlementKey == delve, "the arrival", 3000);
            Assert.That(CompanionService.IsCompanion(World, friend.Id), Is.True);
        }

        /// <summary>ROAD-05 with the hands: a fire beside the road, once bought off and once fought out.</summary>
        [UnityTest]
        public IEnumerator AFireBesideTheRoad_IsPaidOrFought([Values("pay", "fight")] string way)
        {
            yield return NewAdventure(7u, "crossroads", "warrior", shortAdventure: false);
            World.PlayerGold = 200;
            ulong goal = Game.MinutesToPlaces(byLand: true).Where(r => r.Value > 5 * Day).OrderBy(r => r.Value).First().Key;
            yield return SetOutFor(goal, true);
            var outlaw = World.Actors.RecordsByRole(ActorRole.Enemy).First(a => a.IsAlive && !a.Home.Equals(a.DayAnchor));
            outlaw.MoveTo(Game.Journey.Spot(World.Overland).Moved(5000d, 5000d, World.Overland).Cell);
            (Game.Journey.Coming, Game.Journey.ComingAt, Game.Journey.ComingWho) = (RoadEvents.Fire, Game.Journey.Minutes + 300, 0UL);
            yield return Until(() => Shows("A fire beside the road"), "the fire", 3000);
            Assert.That(Game.ReadRoad().Person, Is.EqualTo(outlaw.Id));
            long asked = World.Time.TotalMinutes;
            yield return Frames(60);
            PlayerRoutes.Picture("fire-question");
            Assert.That(World.Time.TotalMinutes, Is.EqualTo(asked), "the clock waits for the answer");
            Assert.That(Stored("auto").domainStateJson, Does.Contain("\"waiting\": \"fire\""), "the checkpoint holds the question");

            // Whoever leaves the game now is asked the same when they come back.
            yield return NewAdventure(42u);
            EmberSaveService.PreparePendingLoad(Stored("auto"));
            yield return Loading(LoadTheWorldAgain());
            yield return Until(() => Shows("A fire beside the road"), "the same question");
            Assert.That((World.PlayerGold, World.Time.TotalMinutes), Is.EqualTo((200, asked)));
            yield return Click("LOOK CLOSER");
            yield return Until(() => Shows(World.Actors.Get(outlaw.Id).Name), "a face behind the fire");
            var foe = World.Actors.Get(outlaw.Id);
            if (way == "pay")
            {
                yield return Click("PAY 15 GOLD");
                yield return Until(() => Shows("STOP HERE"), "what came of it");
                Assert.That(World.PlayerGold, Is.EqualTo(185));
                var before = Rig;
                yield return Click("STOP HERE");
                yield return Until(() => Rig != before && Rig != null, "the halt", 3000);
                yield return Until(() => Free, "the first free step");
                Assert.That((World.PlayerGold, foe.IsAlive, Game.IsPursued(out _)), Is.EqualTo((185, true, false)), "paid once, and nobody follows");
                Assert.That(Game.Journey.Events.Count, Is.EqualTo(1));
                yield break;
            }
            yield return Click("DRAW YOUR WEAPON");
            yield return Until(() => Shows("TO ARMS"), "the blade");
            var scene = Rig;
            yield return Click("TO ARMS");
            yield return Until(() => Rig != scene && Rig != null, "the ground to fight on", 3000);
            yield return Until(() => Free, "the first free step");
            Assert.That(ActorView.Of(foe.Id.Value), Is.Not.Null, "he stands there");
            Assert.That(Apart(ActorView.Of(foe.Id.Value).position, Rig.position), Is.InRange(5f, 18f));
            PlayerRoutes.Picture("fire-foe");
            Hero.ApplyVitals(Hero.Vitals.WithHealth(Hero.Vitals.Health.Refill()));
            yield return Until(() => Threat() != null, "the outlaw to come");
            yield return Fight(new Tally());
            Assert.That(foe.IsAlive, Is.False, Everything);
            Assert.That(Hero.IsAlive, Is.True);
            while (InGameUiController.AnyScreenOpen) yield return Tap(Keys.escapeKey); // a level gained
            yield return Until(() => Free, "the end of the fight");
            yield return Tap(Keys.mKey);
            yield return Until(() => Shows("World Map"), "the map");
            Assert.That(Shows("CONTINUE ·") || Shows("TRAVEL ·"), Is.True, Everything);
            Assert.That(Game.Journey.Events.Count, Is.EqualTo(1));
        }

        private static IEnumerator LoadTheWorldAgain()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(EmberCrpg.Presentation.Ember.EmberScenes.GeneratedWorld);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AtSea_OneStandsOnTheDeck_AndTheShipGoesOn()
        {
            yield return NewAdventure(7u, "crossroads", "mage", shortAdventure: false);
            var (from, goal, plan) = World.Overland.Settlements.Where(s => s.Kind != SettlementKind.Dungeon).SelectMany(s => RoadNetwork.Of(World.Overland).Reach(new WorldSpot(s.TilePosition.X, s.TilePosition.Y), World.Time.TotalMinutes)
                    .Where(way => way.Value < 9 * Day && way.Key != s.Id.Value).Select(way => (s, World.Overland.Settlements.First(t => t.Id.Value == way.Key), RoadNetwork.Of(World.Overland).Plan(new WorldSpot(s.TilePosition.X, s.TilePosition.Y), new SettlementId(way.Key), World.Time.TotalMinutes))))
                .Where(way => way.Item3.Boardings == 1 && way.Item3.Legs.Any(leg => leg.Kind != WayKind.Ship) && way.Item2.Kind != SettlementKind.Dungeon).OrderBy(way => way.Item3.Minutes).First();
            yield return SetDownIn(from.Id);
            World.PlayerGold = plan.Fare + 5;
            long left = World.Time.TotalMinutes;
            int all = Game.PlanJourney(goal.Id.Value).Minutes;
            yield return SetOutFor(goal.Id.Value, false);
            yield return Until(() => Game.Journey.OnBoard && Game.Journey.Minutes > Game.Journey.Now.Wait + 60, "the open sea", 3000);
            yield return Halt("button");
            long halted = World.Time.TotalMinutes;
            Assert.That(World.PlayerGold, Is.EqualTo(5), "the fare is paid");
            Assert.That(Shows("on board"), Is.True, Everything);
            Assert.That(GameObject.Find("ShipDeck"), Is.Not.Null);
            Assert.That(Touching(), Is.EqualTo("nothing"));
            PlayerRoutes.Picture("deck");
            yield return Frames(3);

            // Whatever one does, one stays on it.
            foreach (var key in new[] { Keys.wKey, Keys.aKey, Keys.sKey, Keys.dKey })
            {
                Press(key);
                yield return Frames(200);
                Release(key);
                var on = GameObject.Find("ShipDeck").transform.InverseTransformPoint(Rig.position);
                Assert.That(Mathf.Abs(on.x) < 3.6f && Mathf.Abs(on.z) < 12.1f && on.y > -0.1f, Is.True, $"overboard at {on}");
            }
            yield return Tap(Keys.f5Key);
            var spot = Game.PlayerSpot;
            yield return QuickLoad();
            Assert.That((World.PlayerGold, Game.Journey.OnBoard, Game.PlayerSpot.MetresTo(spot, World.Overland) < 30d), Is.EqualTo((5, true, true)));
            Assert.That(GameObject.Find("ShipDeck"), Is.Not.Null);
            Assert.That(Rig.position.y, Is.GreaterThan(-0.1f));
            yield return Tap(Keys.mKey);
            yield return Until(() => Shows("World Map"), "the map");
            var before = Rig;
            long stood = World.Time.TotalMinutes - halted;
            yield return Click("CONTINUE ·");
            yield return Until(() => Rig != before && Game != null && Game.CurrentSettlementKey == goal.Id.Value, "the arrival", 3000);
            Assert.That(World.PlayerGold, Is.EqualTo(5), "and not paid again");
            Assert.That(World.Time.TotalMinutes - left - stood, Is.InRange(all, all + 20), "the way takes what the map said, standing about comes on top");
            Note($"{from.Name} to {goal.Name}: {all / (float)Day:0.0} days, {plan.Fare} gold, {plan.Legs.Count(leg => leg.Kind == WayKind.Ship)} tiles at sea");
        }

        /// <summary>
        /// The body where it really is, with its height over the zero of the map. It may go anywhere, but only by steps.
        /// </summary>
        private (WorldSpot Spot, double Height) Body
        {
            get
            {
                var middle = WorldSpot.At(Game.BillboardOriginCell());
                return (middle.Moved(Rig.position.x, Rig.position.z, World.Overland), Game.Ground.At(middle).Height + Rig.position.y);
            }
        }

        private IEnumerator WalkTowards(WorldSpot goal, Func<bool> there, string what)
        {
            var last = Body;
            float longest = 0f, seen = Time.realtimeSinceStartup; // by the clock, a covered window has a time of its own
            Press(Keys.leftShiftKey);
            for (float left = Time.time; !there();) // by the time that passes: a player's screen shows many more pictures in it
            {
                Assert.That(Time.time - left, Is.LessThan(660f), $"never saw {what}, now at {Body.Spot}, touching {Touching()}. {Everything}");
                var (east, north) = Body.Spot.To(goal, World.Overland);
                Steer(Rig.position + new Vector3((float)east, 0f, (float)north));
                yield return null;
                var now = Body;
                double step = last.Spot.MetresTo(now.Spot, World.Overland);
                Assert.That(step, Is.LessThan(0.6d), $"a leap from {last.Spot} to {now.Spot}");
                Assert.That(Math.Abs(now.Height - last.Height), Is.LessThan(0.6d), $"a drop at {now.Spot}, from {last.Height:0.00} to {now.Height:0.00}");
                Assert.That(Rig.position.y, Is.GreaterThan(Ground(Rig.position) - 0.4f), $"fallen through the land at {now.Spot}");
                longest = Mathf.Max(longest, Time.realtimeSinceStartup - seen);
                seen = Time.realtimeSinceStartup;
                last = now;
            }
            LetGo();
            yield return Frames(10);
            Note($"{what}: at {Body.Spot}, the slowest picture on the way {longest * 1000f:0} ms");
        }

        // In a player the engine draws whatever was given no material in its error magenta, and at night that glows. The Editor
        // lends such a thing a grey one of its own, which is therefore just as wrong.
        private static string Bare() => string.Join(", ", UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
            .Where(r => r.enabled && (r.sharedMaterial == null || r.sharedMaterial.shader.name == "Hidden/InternalErrorShader"
                || r.sharedMaterial == UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.defaultMaterial))
            .GroupBy(r => r.name).Select(g => $"{g.Count()} x {g.Key}"));

        /// <summary>OWN-07. Whatever comes into the scene has its colour in the first picture that shows it.</summary>
        [UnityTest]
        public IEnumerator NothingIsShown_BeforeItHasItsColour([Values("load", "arrival", "on foot")] string how)
        {
            yield return NewAdventure(8u, "crossroads", "mage", shortAdventure: false);
            while (World.Time.Hour != 23) Game.WaitHours(1); // with the stars, the moon and the lamps
            var next = Game.MinutesToPlaces(byLand: true).Where(way => way.Value > 0).OrderBy(way => way.Value)
                .Select(way => World.Overland.Settlements.First(s => s.Id.Value == way.Key)).First(s => s.Kind != SettlementKind.Dungeon);
            var before = Rig;
            if (how == "load")
            {
                yield return Tap(Keys.f5Key);
                Press(Keys.f9Key);
                yield return null;
                Release(Keys.f9Key);
                yield return Until(() => Rig != before && Rig != null, "the load");
            }
            else if (how == "arrival")
            {
                yield return SetOutFor(next.Id.Value, true);
                yield return Until(() => Rig != before && Rig != null && Game?.CurrentSettlementKey == next.Id.Value, "the arrival", 3000);
            }
            else
            {
                var middle = Game.MiddleOf(next.Id);
                yield return SetDownAt(middle.Moved(-575d, 0d, World.Overland));
                yield return WalkTowards(middle, () => Game.CurrentSettlementKey == next.Id.Value, "the village ahead");
            }
            int withCrops = 0;
            for (int i = 0; i < 300 && withCrops < 5; i++) // the crops come up to two seconds after the houses
            {
                Assert.That(Bare(), Is.Empty, $"{how}, picture {i}");
                if (UnityEngine.Object.FindFirstObjectByType<EmberCrpg.Presentation.Ember.WorldDirector.CropStalkView>() != null) withCrops++;
                yield return null;
            }
            Assert.That(withCrops, Is.EqualTo(5), "without a field this proves nothing");
        }

        private static int Places => UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name == "Place");
        private static int Squares => UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Count(t => t.name == "TableTop" && t.parent.name == "Place"); // every square has its one long table

        [UnityTest]
        public IEnumerator FromOneVillageIntoTheNext_OnFoot()
        {
            yield return NewAdventure(7u, "crossroads", "mage", shortAdventure: false);
            var net = RoadNetwork.Of(World.Overland);
            var (home, next) = World.Overland.Settlements.Where(s => s.Kind != SettlementKind.Dungeon).SelectMany(s => World.Overland.Settlements.Where(t => t.Kind != SettlementKind.Dungeon && t.Id.Value != s.Id.Value
                && net.HasRoad(s.TilePosition.X, s.TilePosition.Y, t.TilePosition.X, t.TilePosition.Y)).Select(t => (s, t))).First();
            var friend = World.Actors.Records.First(a => a.Role == ActorRole.Talker && a.IsAlive && a.Position.ChebyshevDistanceTo(Hero.Position) < 60);
            Assert.That(CompanionService.TryRecruit(World, friend.Id, null, out var why, 1000), Is.True, why);
            var from = new WorldSpot(home.TilePosition.X, home.TilePosition.Y);
            var to = new WorldSpot(next.TilePosition.X, next.TilePosition.Y);
            var (east, north) = from.To(to, World.Overland);
            double length = Math.Sqrt(east * east + north * north);
            WorldSpot After(double metres) => from.Moved(east / length * metres, north / length * metres, World.Overland);

            // The border between the two tiles lies in the middle of the way.
            yield return SetDownAt(After(length / 2d - 150d));
            var tile = Body.Spot.Tile;
            yield return WalkTowards(to, () => !Body.Spot.Tile.Equals(tile) && Body.Spot.MetresTo(After(length / 2d), World.Overland) > 100d, "the border behind");
            Assert.That(Body.Spot.Tile, Is.EqualTo(to.Tile));
            Assert.That(Game.Ground.At(Body.Spot).Track, Is.GreaterThan(0.5), "still on the road");
            StandsInOpenLand();
            var crossed = Body.Spot;
            yield return Tap(Keys.f5Key);
            yield return QuickLoad();
            Assert.That(Body.Spot.MetresTo(crossed, World.Overland), Is.LessThan(1d), "a load does not go back over the border");

            // The last stretch into the next village, out again, and in again.
            yield return SetDownAt(After(length - 700d));
            Assert.That(Places, Is.EqualTo(0));
            long gold = World.PlayerGold;
            yield return WalkTowards(to, () => Game.CurrentSettlementKey == next.Id.Value, "the village ahead");
            Assert.That((Places, Squares, World.OpenLand), Is.EqualTo((1, 1, (GridPosition?)null)));
            yield return WalkTowards(to, () => Apart(Rig.position, Vector3.zero) < 78f, "the first houses");
            var edge = Rig.position;
            yield return WalkTo(Spot(Plan.Free(new GridPosition(4, -4)))); // round the houses, like everybody
            PlayerRoutes.Picture("village-on-foot");
            yield return Frames(90);
            Assert.That(Shows(next.Name), Is.True, Everything);
            var people = ActorView.Shown.Where(v => v.HasDomainActorId).Select(v => v.DomainActorId).ToList();
            Assert.That(people.Count, Is.EqualTo(people.Distinct().Count()), "nobody is there twice");
            Assert.That(people.Any(id => !CompanionService.IsCompanion(World, id)), Is.True, "its people are there");
            Assert.That(people.Contains(friend.Id), Is.True, "and the friend came along");
            Assert.That(World.PlayerGold, Is.EqualTo(gold));
            Assert.That(Touching(), Is.EqualTo("nothing"));

            yield return WalkTo(edge);
            yield return WalkTowards(from, () => Game.CurrentSettlementKey == 0UL, "the village behind");
            yield return Frames(5);
            Assert.That((Places, Squares), Is.EqualTo((0, 0)), "nothing of it is left in the scene");
            yield return Frames(90);
            StandsInOpenLand();
            yield return WalkTowards(to, () => Game.CurrentSettlementKey == next.Id.Value, "the village again");
            yield return Frames(5);
            Assert.That((Places, Squares), Is.EqualTo((1, 1)));
        }

        /// <summary>A delve has no houses to walk between. One finds its mouth and climbs down.</summary>
        [UnityTest]
        public IEnumerator TheDelve_CanBeReachedOnFoot_AndAFallOutThere_EndsAtHome()
        {
            yield return NewAdventure();
            ulong home = Game.CurrentSettlementKey, delve = World.MainQuest.FinalDelveId;
            var middle = Game.MiddleOf(new SettlementId(delve));
            var (east, north) = middle.To(new WorldSpot(World.Overland.Settlements.First(s => s.Id.Value == home).TilePosition.X, World.Overland.Settlements.First(s => s.Id.Value == home).TilePosition.Y), World.Overland);
            double length = Math.Sqrt(east * east + north * north);
            yield return SetDownAt(middle.Moved(east / length * 640d, north / length * 640d, World.Overland));
            StandsInOpenLand();

            // Whoever falls out here wakes in the last place, and the scene is that place.
            int gold = World.PlayerGold;
            yield return Fall();
            var before = Rig;
            yield return Click("AWAKEN AT THE LAST SETTLEMENT");
            yield return Until(() => Rig != before && Rig != null && Game != null, "to wake");
            yield return Until(() => Free, "to stand up");
            Assert.That((World.OpenLand, Hero.IsAlive, World.PlayerGold), Is.EqualTo(((GridPosition?)null, true, gold - gold / 5)));
            Assert.That(Places, Is.EqualTo(1));

            yield return SetDownAt(middle.Moved(east / length * 640d, north / length * 640d, World.Overland));
            before = Rig;
            yield return WalkTowards(middle, () => Rig != before || GameObject.Find("DelveMouth") != null, "the mouth of the delve");
            PlayerRoutes.Picture("delve-mouth");
            for (float left = Time.time; Time.time - left < 200f && Rig == before;)
            {
                var (e, n) = Body.Spot.To(middle, World.Overland);
                Press(Keys.leftShiftKey);
                Steer(Rig.position + new Vector3((float)e, 0f, (float)n));
                yield return null;
            }
            LetGo();
            yield return Until(() => Rig != null && Game != null && Free, "the first room");
            Assert.That(Game.CurrentSettlementKey, Is.EqualTo(delve));
            Assert.That(Apart(Rig.position, EmberCrpg.Presentation.Ember.WorldDirector.RuntimeDungeonLayoutInfo.StartRoomWorld), Is.LessThan(3f));
            Assert.That(Touching(), Is.EqualTo("nothing"));
        }

        [UnityTest]
        public IEnumerator TheSea_TurnsOneBack()
        {
            yield return NewAdventure(7u, "crossroads", "mage", shortAdventure: false);
            // A shore far from any town: dry ground with deep water a few hundred steps to the side.
            WorldSpot? dry = null, wet = null;
            double Depth(WorldSpot at) => Game.Ground.At(at) is var under ? under.WaterHeight - under.Height : 0d;
            for (int i = 0; i < World.Overland.Width * World.Overland.Height && wet == null; i++)
                for (double east = -18000d; east < 18000d && wet == null; east += 300d)
                {
                    var here = new WorldSpot(i % World.Overland.Width, i / World.Overland.Width, east, 7000d);
                    var there = here.Moved(300d, 0d, World.Overland);
                    if (Depth(here) < -0.5d && Depth(there) > 5d && Depth(here) > -8d) (dry, wet) = (here, there);
                }
            Assert.That(wet, Is.Not.Null, "a world without a shore");
            yield return SetDownAt(dry.Value);
            double deepest = 0d;
            var start = Body.Spot;
            Press(Keys.leftShiftKey);
            for (float left = Time.time; Time.time - left < 100f;)
            {
                Steer(Rig.position + new Vector3((float)Body.Spot.To(wet.Value, World.Overland).East, 0f, (float)Body.Spot.To(wet.Value, World.Overland).North));
                yield return null;
                deepest = Math.Max(deepest, Depth(Body.Spot));
            }
            LetGo();
            Assert.That(deepest, Is.InRange(1d, 3.5d), "one gets wet and no farther");
            Assert.That(Shows("too deep"), Is.True, Everything);
            Assert.That(Body.Spot.MetresTo(start, World.Overland), Is.GreaterThan(10d));
        }

        private static string NpcSays(EmberCrpg.Domain.Core.ActorId who) => EmberCrpg.Simulation.AiDm.NpcLocalVoice.Recall(World, who);

        // Away from the road, at a right angle to it.
        private IEnumerator StepAside(float metres)
        {
            Assert.That(Game.WayAhead(out float bearing), Is.True);
            var side = Quaternion.Euler(0f, bearing + 90f, 0f) * Vector3.forward;
            var from = Rig.position;
            yield return Face(from + side * 100f);
            Press(Keys.wKey);
            yield return Until(() => Apart(Rig.position, from) >= metres, $"{metres} m on foot", 3000);
            Release(Keys.wKey);
            yield return Frames(10);
        }
    }
}
