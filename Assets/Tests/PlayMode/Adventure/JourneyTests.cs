using System.Collections;
using System.IO;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Presentation.Ember.Save;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-15 and FRP-20 through the map, the road and the F5 and F9 keys.</summary>
    public sealed class JourneyTests : Swordplay
    {
        private const int Day = 1440;

        private SaveData Stored(string slot)
        {
            string file = Path.Combine(Saves, "saves", slot + ".json");
            Assert.That(File.Exists(file), Is.True, slot + " was never written");
            Assert.That(SaveEnvelopeCodec.TryDecode(File.ReadAllText(file), out var data, out _), Is.True);
            return data;
        }

        private static string Goal()
        {
            var row = Game.ReadQuestGuidance();
            return row.Title + " / " + row.Line;
        }

        private IEnumerator QuickLoad() => Loading(Tap(Keys.f9Key));

        private IEnumerator Loading(IEnumerator press)
        {
            var before = Rig;
            yield return press;
            yield return Until(() => Rig != before && Rig != null, "the load");
            yield return TheWorldStands();
        }

        private IEnumerator Fall()
        {
            Hero.ApplyVitals(Hero.Vitals.WithHealth(new VitalStat(0, Hero.Vitals.Health.Max)));
            yield return Until(() => Shows("YOU HAVE FALLEN."), "the page that says so");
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
            int days = OverlandMap.ChebyshevDistance(next.TilePosition, here.TilePosition);
            long left = World.Time.TotalMinutes;
            yield return TravelTo(next.Id.Value);
            Assert.That(World.Time.TotalMinutes - left, Is.InRange(days * Day, days * Day + 20));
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
            Note($"{places} places, {World.Actors.Records.Count()} people, {days} days on the road to {next.Name}; the same person after the load: {Game.GetCurrentLine()}");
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
