using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.CharacterCreation;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>END-04: a new large world from the main menu to its last page and home again, with keys and mouse. Nobody is moved, hurt,
    /// healed or given anything by the test. It does what the tracker says and knows nothing else.</summary>
    public sealed class LargeStoryTests : Swordplay
    {
        private static bool HasKey => World.PlayerInventory.Items.Any(i => i.TemplateId == WorldItemCatalog.TarnishedKeyTemplateId);

        private static string Shape() => $"day {World.Time.TotalMinutes / 1440 + 1}, level {World.PlayerLevel}, health {Hero.Vitals.Health.Current}/{Hero.Vitals.Health.Max}, {World.PlayerGold} gold, "
            + $"{World.MainQuest.InscriptionsFound} pieces, act {World.MainQuest.Act}";

        private IEnumerator Begin(string classId, string seed)
        {
            yield return ToTheMenu();
            yield return Click("New Game  ·  Open World");
            var picks = new[] { null, "grim", "survival", "crossroads", null, "The Kiln", null, classId, null, null, null };
            for (int step = 1; step <= 11; step++)
            {
                yield return Until(() => Shows($"STEP {step} / 11"), "step " + step, 3600);
                yield return Frames(3);
                if (step == 1)
                {
                    if (seed != null) Object.FindFirstObjectByType<CharacterCreationController>().SetCommanderIdentity("Cinder Vey", seed);
                    Screen2D.Q<TextField>().value = "Cinder Vey";
                }
                for (int question = 1; step == 5 && question <= 10; question++)
                {
                    yield return Click(Choice(string.Empty, 1));
                    yield return Frames(3);
                }
                if (step == 5) continue;
                if (picks[step - 1] != null) yield return Click(Choice(picks[step - 1]));
                yield return Frames(3);
                string next = step == 11 ? "BEGIN YOUR STORY" : "→";
                yield return Until(() => Choice(next) != null, $"step {step} to be done", 3600);
                yield return Click(Choice(next));
            }
            yield return Until(() => Game != null && Rig != null, "the world", 7200);
            yield return TheWorldStands();
            yield return Until(() => InGameUiController.ActiveOpeningDismiss != null, "the opening page");
            Note("first page: " + Everything);
            yield return Tap(Keys.enterKey);
            yield return Until(() => Free, "the opening page to close");
        }

        // The long roads ask something now and then. One goes on past it.
        private IEnumerator TakeTheRoadTo(ulong place)
        {
            if (Game.CurrentSettlementKey == place && World.OpenLand == null) yield break;
            string name = World.Overland.Settlements.First(s => s.Id.Value == place).Name;
            for (int leg = 0; leg < 12 && !(Game.CurrentSettlementKey == place && World.OpenLand == null); leg++)
            {
                yield return Tap(Keys.mKey);
                yield return Until(() => Shows("World Map"), "the map");
                if (Shows("CONTINUE ·")) yield return Click("CONTINUE ·");
                else
                {
                    yield return Click(name);
                    yield return Click("TRAVEL ·");
                }
                var before = Rig;
                float since = Time.realtimeSinceStartup;
                while (Rig == before || Rig == null || Game == null)
                {
                    Assert.That(Time.realtimeSinceStartup - since, Is.LessThan(150f), "the road to " + name + ": " + Everything);
                    // The map hint can also say "go on" before the road choices are drawn.
                    string answer = Game?.ReadRoad() is { } scene
                        ? $"{scene.Choices.Count} · {scene.Choices[scene.Choices.Count - 1].Label}"
                        : Shows("1 · TO ARMS") ? "1 · TO ARMS" : "1 · GO ON";
                    if (Shows(answer)) yield return Click(answer);
                    yield return Frames(3);
                }
                yield return TheWorldStands();
                yield return Until(() => Free, "the road to end");
                if (World.OpenLand != null) yield return Fight(new Tally());
            }
            Assert.That(Game.CurrentSettlementKey, Is.EqualTo(place), "never came to " + name);
        }

        // The key, the seal, whoever stands behind it, and the chest.
        private IEnumerator ClearTheDelve(Tally tally)
        {
            yield return Brave(Beside(RuntimeDungeonLayoutInfo.KeyWorld, 1.3f), 0.3f, tally);
            yield return Until(() => HasKey || Game.DelveDoorOpen, "the key");
            yield return Brave(Beside(RuntimeDungeonLayoutInfo.BossDoorWorld, 3.6f), 0.3f, tally);
            if (Hero.Vitals.Health.Current * 4 < Hero.Vitals.Health.Max * 3) yield return Sleep();
            yield return WalkTo(Beside(RuntimeDungeonLayoutInfo.BossDoorWorld, 1.8f), 0.3f, () => Threat() != null);
            yield return Until(() => Game.DelveDoorOpen, "the seal to open");
            yield return Brave(Beside(RuntimeDungeonLayoutInfo.ChestWorld, 2.1f), 0.3f, tally);
            yield return Face(RuntimeDungeonLayoutInfo.ChestWorld);
            yield return Frames(4);
            yield return Tap(Keys.eKey);
            yield return Until(() => Shows("TAKE ALL"), "the chest");
            yield return Click("TAKE ALL");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the chest to close");
        }

        [UnityTest]
        public IEnumerator FromTheMenu_ToTheWarden_AndHome([Values("Warrior")] string classId)
            => CompleteWorld(classId, null);

        [UnityTest]
        public IEnumerator ReadersInLargeTowns([Values("2360783818", "1800134721")] string seed)
            => CompleteWorld("Warrior", seed);

        // Only the nearest people are rendered. Follow the public direction to the next street, then
        // reacquire the real figure. No teleport, visibility override or access to the actor's hidden position.
        private IEnumerator FollowTheReader(ActorId id)
        {
            bool Visible() => ActorView.Shown.Any(v => v.HasDomainActorId && v.DomainActorId.Equals(id));
            var origin = Game.BillboardOriginCell();
            for (int step = 0; step < 24 && !Visible(); step++)
            {
                var row = Game.ReadQuestGuidance();
                Assert.That(row.Place, Is.EqualTo(0UL), row.Line);
                Note("Heading to the reader · " + row.Line);
                int x = row.Direction.Contains("east") ? 1 : row.Direction.Contains("west") ? -1 : 0;
                int z = row.Direction.Contains("north") ? 1 : row.Direction.Contains("south") ? -1 : 0;
                var point = Rig.position + new Vector3(x, 0, z).normalized * Mathf.Min(13f, row.DistanceTiles);
                var goal = origin.Translate(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.z));
                var near = Enumerable.Range(0, 81).Select(i => goal.Translate(i % 9 - 4, i / 9 - 4))
                    .Where(cell => ((IWorldNavigability)World).IsWalkable(cell) && Game.Town.HouseOf(cell) < 0)
                    .Select(cell => new Vector3(cell.X - origin.X, 0f, cell.Y - origin.Y))
                    .OrderBy(at => Apart(point, at)).ToArray();
                Assert.That(near.Length, Is.GreaterThan(0), row.Line);
                yield return WalkTo(near[0], 1f, Visible);
                yield return Frames(32);
            }
            Assert.That(Visible(), Is.True, Game.ReadQuestGuidance().Line);
        }

        private IEnumerator CompleteWorld(string classId, string seed)
        {
            yield return Begin(classId, seed);
            ulong home = Game.CurrentSettlementKey;
            var tally = new Tally();
            while (World.MainQuest.Act == 1)
            {
                var row = Game.ReadQuestGuidance();
                Note($"{Shape()} · {row.Step} · {row.Line}");
                Assert.That(row.Step, Does.StartWith("Recover inscription"));
                int pieces = World.MainQuest.InscriptionsFound;
                yield return TakeTheRoadTo(row.Place == 0UL ? Game.CurrentSettlementKey : row.Place);
                yield return ClearTheDelve(tally);
                Assert.That(World.MainQuest.InscriptionsFound, Is.EqualTo(pieces + 1), "one piece in each ruin");
                yield return Recover(tally);
            }
            Note($"{Shape()} · {Game.ReadQuestGuidance().Line}. So far {tally}");
            var way = Game.ReadQuestGuidance();
            if (way.Place != 0UL) yield return TakeTheRoadTo(way.Place);
            yield return WaitForDaylight();
            string name = Game.ReadQuestGuidance().TargetName;
            var reader = World.NpcSeeds.First(npc => npc.Name == name && npc.Home.Value == Game.CurrentSettlementKey);
            yield return FollowTheReader(Residents.BodyOf(reader.Id));
            yield return Ask(Residents.BodyOf(reader.Id), "Will you read this copper inscription?");
            Assert.That(World.MainQuest.Act, Is.EqualTo(3));
            yield return Ask(Residents.BodyOf(reader.Id), "What did the scratched line on the copper say?");
            Note($"{Shape()} · the line: {(World.MainQuest.HeardWitness ? "told" : "not told to a stranger")}");
            yield return Sleep();

            yield return TakeTheRoadTo(World.MainQuest.FinalDelveId);
            yield return Brave(Beside(RuntimeDungeonLayoutInfo.KeyWorld, 1.3f), 0.3f, tally);
            yield return Until(() => HasKey, "the key, where it lay before");
            yield return Brave(Beside(RuntimeDungeonLayoutInfo.BossDoorWorld, 1.9f), 0.3f, tally);
            yield return Sleep();
            yield return LookAt(RuntimeDungeonLayoutInfo.BossDoorWorld + Vector3.up * 1.3f);
            yield return Tap(Keys.eKey);
            yield return Until(() => Shows("Unlock the sealed door with a key"), "the page of the door");
            yield return Click("Unlock the sealed door with a key");
            yield return Click("DO IT");
            yield return Until(() => Game.DelveDoorOpen && Free, "the seal to open");
            var duel = new Tally();
            yield return FaceTheLast(duel);
            Note($"{classId}, the last Warden: {duel}. {Shape()}");
            yield return Until(() => Shows("THE WARDEN FALLS"), "the last page");
            Note("last page: " + Everything);
            yield return Click("CONTINUE");
            // The last blow can earn a level. Its page opens as soon as the ending is dismissed.
            yield return Until(() => InGameUiController.ActiveOpeningDismiss == null, "the ending to close");
            yield return Frames(4);
            if (Shows("LEVEL UP!")) yield return SpendTheLevel();
            yield return Until(() => Free, "the page to close");
            int story = World.MainQuest.Story.Count;
            yield return TakeTheRoadTo(home);
            Assert.That((Game.CurrentSettlementKey, World.MainQuest.Act, World.MainQuest.Story.Count >= story), Is.EqualTo((home, 4, true)));
            Note("home again: " + Shape());
        }
    }
}
