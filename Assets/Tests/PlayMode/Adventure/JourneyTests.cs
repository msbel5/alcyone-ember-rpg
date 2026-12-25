using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Save;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Overland;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>What every test of a road needs: the map, the page of the road, saves and a place to begin in.</summary>
    public abstract class JourneyHands : Swordplay
    {
        protected const int Day = 1440;

        protected SaveData Stored(string slot)
        {
            string file = Path.Combine(Saves, "saves", slot + ".json");
            EmberSaveService.AnySaveExists(); // waits for an autosave, which is written beside the game
            Assert.That(File.Exists(file), Is.True, slot + " was never written");
            Assert.That(SaveEnvelopeCodec.TryDecode(File.ReadAllText(file), out var data, out _), Is.True);
            return data;
        }

        protected IEnumerator QuickLoad() => Loading(Tap(Keys.f9Key));

        protected IEnumerator Loading(IEnumerator press)
        {
            var before = Rig;
            yield return press;
            yield return Until(() => Rig != before && Rig != null, "the load");
            yield return TheWorldStands();
        }

        protected IEnumerator Fall()
        {
            Hero.ApplyVitals(Hero.Vitals.WithHealth(new VitalStat(0, Hero.Vitals.Health.Max)));
            yield return Until(() => Shows("YOU HAVE FALLEN."), "the page that says so");
        }

        /// <summary>Over the map and out of the door. Afterwards the page of the road is up.</summary>
        protected IEnumerator SetOutFor(ulong place, bool byLand)
        {
            yield return Tap(Keys.mKey);
            yield return Until(() => Shows("World Map"), "the map");
            yield return Click(World.Overland.Settlements.First(s => s.Id.Value == place).Name);
            yield return Click(byLand && Texts("BY LAND INSTEAD").Count > 0 ? "BY LAND INSTEAD" : "TRAVEL ·");
            yield return Until(() => Game.Journey != null, "the road");
        }

        /// <summary>Picks an answer to what waits on the road.</summary>
        protected IEnumerator Answer(string choice)
        {
            string label = Game.ReadRoad().Choices.First(offered => offered.Id == choice).Label;
            yield return Until(() => Shows(label), "the answer " + label);
            yield return Click(label);
        }

        /// <summary>Whatever waits is passed by.</summary>
        protected IEnumerator PassBy()
        {
            yield return Answer(Game.ReadRoad().Choices.Last().Id);
            yield return Until(() => Shows("GO ON"), "what came of it");
            yield return Click("GO ON");
        }

        /// <summary>Stop, with the button or with the key, and the ground one stands on after that.</summary>
        protected IEnumerator Halt(string how)
        {
            var before = Rig;
            if (how == "key") yield return Tap(Keys.escapeKey);
            else yield return Click("STOP HERE");
            yield return Until(() => Rig != before && Rig != null, "the halt", 3000);
            yield return TheWorldStands();
            yield return Until(() => Free, "the first free step");
        }

        // Where a test begins. Nothing else of the world changes, and the place is built as after a load.
        protected static IEnumerator SetDownIn(SettlementId place)
        {
            typeof(DomainSimulationAdapter).GetMethod("EnterSettlement", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Game, new object[] { place });
            yield return BuiltAnew("the place to stand");
            Assert.That(Game.CurrentSettlementKey, Is.EqualTo(place.Value));
        }

        internal static IEnumerator SetDownInFor(SettlementId place) => SetDownIn(place);

        /// <summary>The same between two places.</summary>
        protected static IEnumerator SetDownAt(WorldSpot spot)
        {
            typeof(DomainSimulationAdapter).GetMethod("StandInOpenLand", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(Game, new object[] { spot });
            yield return BuiltAnew("the land to stand on");
        }

        private static IEnumerator BuiltAnew(string what)
        {
            var before = Rig;
            EmberCrpg.Presentation.Ember.Bootstrap.EmberWorldContinuity.Carry(Game);
            UnityEngine.SceneManagement.SceneManager.LoadScene(EmberCrpg.Presentation.Ember.EmberScenes.GeneratedWorld);
            yield return Until(() => Rig != before && Rig != null && Game != null, what);
            yield return Until(() => Free, "it to be free");
            yield return Frames(5); // the stars are hung up with a body each, which is gone a picture later
        }
    }

    /// <summary>FRP-15 and FRP-20 through the map, the road and the F5 and F9 keys.</summary>
    public sealed class JourneyTests : JourneyHands
    {
        private static string Goal()
        {
            var row = Game.ReadQuestGuidance();
            return row.Title + " / " + row.Line;
        }

        private static Button Labelled(string text, int which = 0) =>
            Screen2D.Query<Button>().ToList().Where(b => b.text == text && b.enabledInHierarchy && Drawn(b)).ElementAt(which);

        [UnityTest]
        public IEnumerator TheSavePage_BringsAWorldBack_AndTheLastSaveUndoesADeath()
        {
            yield return NewAdventure();
            yield return Fall();
            yield return Click("LOAD LAST SAVE");
            Assert.That(Shows("No save found.") && Shows("AWAKEN AT THE LAST SETTLEMENT"), Is.True, Everything);
            yield return Click("AWAKEN AT THE LAST SETTLEMENT");
            yield return Until(() => Free, "to wake");
            int gold = World.PlayerGold;

            yield return Tap(Keys.escapeKey);
            yield return Click("Save / Load");
            yield return Click(Labelled("SAVE", 1)); // the first place; before it stands the tab of that name
            Assert.That(Shows("Saved ") && Texts("OCCUPIED").Count == 1, Is.True, Everything);
            World.PlayerGold = gold - 25;
            yield return Click(Labelled("OVERWRITE"));
            Assert.That(Shows("Saved ") && Texts("OCCUPIED").Count == 1, Is.True, Everything);
            World.PlayerGold = gold - 100;
            yield return Click(Labelled("LOAD"));
            yield return Loading(Click(Labelled("LOAD", 1)));
            Assert.That(World.PlayerGold, Is.EqualTo(gold - 25), "the place holds what was saved last");
            Assert.That(Free, Is.True, Everything);

            yield return Fall();
            yield return Loading(Click("LOAD LAST SAVE"));
            yield return Frames(30);
            Assert.That(Hero.IsAlive && Free, Is.True, Everything);
            Assert.That(World.PlayerGold, Is.EqualTo(gold - 25), "and no toll");
        }

        [UnityTest]
        public IEnumerator ThereAndBack_TakesADayEachWay_AndTheArrivalOpensCold()
        {
            yield return NewAdventure();
            ulong home = Game.CurrentSettlementKey, delve = World.MainQuest.FinalDelveId;
            int people = World.Actors.Records.Count();
            string names = string.Join(",", World.Overland.Settlements.Select(s => s.Id.Value + s.Name));

            long left = World.Time.TotalMinutes;
            yield return TravelTo(delve);
            Assert.That(World.Time.TotalMinutes - left, Is.InRange(Day, Day + 20));
            Assert.That(Touching(), Is.EqualTo("nothing"));
            Assert.That(Apart(Rig.position, RuntimeDungeonLayoutInfo.StartRoomWorld), Is.LessThan(3f));
            var saved = Stored("auto");
            Assert.That(Apart(saved.playerPosition, Rig.position), Is.LessThan(0.2f), "the checkpoint is made where the road ended");
            Assert.That(File.Exists(Path.Combine(Saves, "saves", "quick.json")), Is.False);

            var at = Rig.position;
            float yaw = Yaw;
            string goal = Goal();
            yield return QuickLoad();
            Assert.That(Game.CurrentSettlementKey, Is.EqualTo(delve));
            Assert.That(Apart(Rig.position, at), Is.LessThan(0.3f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(yaw, Yaw)), Is.LessThan(1f));
            Assert.That(Goal(), Is.EqualTo(goal));

            left = World.Time.TotalMinutes;
            yield return TravelTo(home); // a journey straight after a load is as long as any other
            Assert.That(World.Time.TotalMinutes - left, Is.InRange(Day, Day + 20));
            Assert.That(Game.CurrentSettlementKey, Is.EqualTo(home));
            Assert.That(World.Actors.Records.Count(), Is.EqualTo(people).Within(12)); // the delve's own dwellers joined
            Assert.That(string.Join(",", World.Overland.Settlements.Select(s => s.Id.Value + s.Name)), Is.EqualTo(names));
            Assert.That(Touching(), Is.EqualTo("nothing"));
        }

        [UnityTest]
        public IEnumerator TheLargeWorldAndTheSmallOne_AreNeverMixed()
        {
            yield return NewAdventure(7u, "crossroads", "mage", shortAdventure: false);
            int places = World.Overland.Settlements.Count();
            Assert.That((World.IsShortAdventure, places > 20), Is.EqualTo((false, true)));
            var here = World.Overland.Settlements.First(s => s.Id.Value == Game.CurrentSettlementKey);
            var next = World.Overland.Settlements.Where(s => s.Id.Value != here.Id.Value && s.Kind != SettlementKind.Dungeon)
                .OrderBy(s => OverlandMap.ChebyshevDistance(s.TilePosition, here.TilePosition)).First();
            int minutes = Game.PlanJourney(next.Id.Value).Minutes;
            long left = World.Time.TotalMinutes;
            yield return TravelTo(next.Id.Value);
            Assert.That(World.Time.TotalMinutes - left, Is.InRange(minutes, minutes + 20));
            yield return Sleep();
            yield return WaitForDaylight();
            var someone = ActorView.Shown.Where(v => v.HasDomainActorId && World.Actors.TryGet(v.DomainActorId, out var a) && a.IsAlive && a.Role != ActorRole.Enemy && a.Role != ActorRole.Player)
                .OrderBy(v => Apart(v.transform.position, Rig.position)).First().DomainActorId;
            yield return TalkTo(someone);
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
            yield return Tap(Keys.f5Key);
            var kept = (Game.CurrentSettlementKey, World.PlayerGold, World.PlayerKnownSpellIds.Count, World.NpcMemory.GetOrCreate(someone).Events.Count);

            yield return NewAdventure(42u);
            Assert.That((World.IsShortAdventure, World.Overland.Settlements.Count()), Is.EqualTo((true, 2)));
            yield return QuickLoad();
            Assert.That((World.IsShortAdventure, World.Overland.Settlements.Count()), Is.EqualTo((false, places)));
            Assert.That((Game.CurrentSettlementKey, World.PlayerGold, World.PlayerKnownSpellIds.Count, World.NpcMemory.GetOrCreate(someone).Events.Count), Is.EqualTo(kept));
            yield return TalkTo(someone);
            Note($"{places} places, {World.Actors.Records.Count()} people, {minutes / Day} days on the road to {next.Name}; the same person after the load: {Game.GetCurrentLine()}");
        }

        /// <summary>
        /// FRP-30E, ROAD-10: a road of about that many days, from the button on the map to the first free step at its end.
        /// The party is set down in the place where such a road begins. Everything after that is the player's hand.
        /// </summary>
        [UnityTest]
        public IEnumerator TheRoad_HoweverLong_IsWalkedInAMinute([Values(1, 7, 15, 55, 105, 122, 999)] int days)
        {
            yield return NewAdventure(days > 122 ? 8u : 7u, "crossroads", "mage", shortAdventure: false);
            var (from, to, byLand, minutes) = World.Overland.Settlements.SelectMany(start => new[] { false, true }.SelectMany(land =>
                    RoadNetwork.Of(World.Overland).Reach(new WorldSpot(start.TilePosition.X, start.TilePosition.Y), World.Time.TotalMinutes, land)
                        .Select(reach => (From: start.Id, To: reach.Key, Land: land, Minutes: reach.Value))))
                .OrderBy(way => Mathf.Abs(way.Minutes - days * Day)).First();
            yield return SetDownIn(from);
            World.PlayerGold += 1000; // the passage is not what is measured
            var goal = World.Overland.Settlements.First(s => s.Id.Value == to);
            yield return Tap(Keys.mKey);
            yield return Until(() => Shows("World Map"), "the map");
            var plan = Game.PlanJourney(to, byLand);
            string kinds = string.Join(", ", plan.Legs.GroupBy(leg => leg.Kind).Select(kind => kind.Count() + " tiles " + kind.Key));
            yield return Click(goal.Name);
            yield return Frames(3);
            PlayerRoutes.Picture($"map-{days}");
            yield return Frames(3);
            long left = World.Time.TotalMinutes;
            int people = World.Actors.Records.Count(a => a.IsAlive);
            var before = Rig;
            float began = Time.realtimeSinceStartup, slowest = 0f, answering = 0f, seen = 0f;
            int swept = 0;
            // By the clock. The engine's own number follows the screen, and a covered window is shown when it pleases. In the
            // Editor a garbage collection goes through the Editor's own memory, eight times the game's, so that one is not ours.
            void Seen(bool measured)
            {
                int sweeps = System.GC.CollectionCount(0);
                if (measured && !(Application.isEditor && sweeps != swept)) slowest = Mathf.Max(slowest, Time.realtimeSinceStartup - seen);
                (seen, swept) = (Time.realtimeSinceStartup, sweeps);
            }
            Journey journey = null;
            int lost = 0;
            yield return Click(byLand && Texts("BY LAND INSTEAD").Count > 0 ? "BY LAND INSTEAD" : "TRAVEL ·");
            Seen(false);
            while (Game?.Journey != null && !Game.Journey.IsAtGoal)
            {
                journey = Game.Journey;
                if (journey.Status == JourneyStatus.Event)
                {
                    float asked = Time.realtimeSinceStartup;
                    int ahead = journey.MinutesLeft;
                    for (float shown = asked; Time.realtimeSinceStartup - shown < 1f;) // the question can be read, and the checkpoint is written
                    {
                        yield return null;
                        Seen(true);
                    }
                    yield return Answer(Game.ReadRoad().Choices.Last().Id);
                    lost += journey.MinutesLeft - ahead;
                    yield return Until(() => Shows("GO ON"), "what came of it");
                    yield return Click("GO ON");
                    answering += Time.realtimeSinceStartup - asked;
                    yield return null; // the hand's own time is not the road's
                    yield return null;
                    Seen(false);
                    continue;
                }
                yield return null;
                Seen(true);
                Assert.That(Time.realtimeSinceStartup - began, Is.LessThan(400f), "still on the road: " + Game.RoadInWords);
            }
            float road = Time.realtimeSinceStartup - began - answering;
            yield return Until(() => Rig != before && Game != null && Game.CurrentSettlementKey == to, "the arrival in " + goal.Name, 3000);
            yield return TheWorldStands();
            yield return Until(() => Free, "the first free step");
            float all = Time.realtimeSinceStartup - began - answering;
            Note($"{plan.Minutes / (float)Day:0.0} days, {kinds}, {plan.Boardings} boardings, {people} living people, clock at {left % Day / 60:00}:{left % 60:00}: road {road:0.0} s, with the arrival {all:0.0} s, the slowest picture {slowest * 1000f:0} ms; on the way {(journey.Events.Count == 0 ? "nothing" : string.Join(", ", journey.Events))}, answered in {answering:0.0} s");
            Assert.That(World.Time.TotalMinutes - left, Is.InRange(journey.Spent, journey.Spent + 20), "every minute was one on the road");
            Assert.That(journey.Spent, Is.EqualTo(journey.Legs.Sum(leg => leg.Wait + leg.Minutes) + lost));
            if (journey.Events.Count == 0) Assert.That(journey.Spent, Is.EqualTo(plan.Minutes), "the map told the time it really took");
            Assert.That(all, Is.LessThan(60f));
            Assert.That(slowest, Is.LessThan(0.2f), "a key is answered within a fifth of a second");
        }

        [UnityTest]
        public IEnumerator QuickSaveAndLoad_BringBackTheSpotTheViewAndTheHour()
        {
            yield return NewAdventure();
            yield return WalkTo(Spot(Plan.Free(new EmberCrpg.Domain.Actors.GridPosition(-3, 6))));
            Nudge(333f, 40f);
            yield return Frames(30);
            var at = Rig.position;
            float yaw = Yaw;
            int gold = World.PlayerGold, tick = Game.TickIndex;
            yield return Tap(Keys.f5Key);
            Assert.That(Shows("Saved."), Is.True, Everything);

            World.PlayerGold -= 25;
            Game.WaitHours(2);
            yield return WalkTo(Spot(Plan.Free(new EmberCrpg.Domain.Actors.GridPosition(6, -3))));
            yield return QuickLoad();
            int opened = Game.TickIndex;
            Assert.That(Shows("Loaded."), Is.True, Everything);
            Assert.That(Apart(Rig.position, at), Is.LessThan(0.1f));
            Assert.That(Mathf.DeltaAngle(yaw, Yaw), Is.EqualTo(0f).Within(0.5f));
            Assert.That(World.PlayerGold, Is.EqualTo(gold));
            Assert.That(opened, Is.InRange(tick, tick + 1));

            float since = Time.time;
            yield return Frames(120);
            Assert.That(Game.TickIndex - opened, Is.InRange(2, Mathf.CeilToInt((Time.time - since) / 0.8f) + 1), "the clock goes on minute by minute");
        }

        [UnityTest]
        public IEnumerator TheMap_AsksBeforeItSendsAnyoneAnywhere()
        {
            yield return NewAdventure();
            ulong delve = World.MainQuest.FinalDelveId;
            string name = World.Overland.Settlements.First(s => s.Id.Value == delve).Name;
            int tick = Game.TickIndex;
            yield return Tap(Keys.mKey);
            Assert.That(Shows("You are here."), Is.True, Everything);
            Assert.That(Texts("TRAVEL ·"), Is.Empty, "nobody travels to where they are");
            yield return Click(name);
            Assert.That(Shows("Direction: ") && Shows("On the road: 1 day"), Is.True, Everything);
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the map to close");
            Assert.That(Game.TickIndex - tick, Is.LessThan(5));
            Assert.That(World.MainQuest.Act, Is.EqualTo(1));
            Assert.That(Game.CurrentSettlementKey, Is.Not.EqualTo(delve));
        }
    }
}
