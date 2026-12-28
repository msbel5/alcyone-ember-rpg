using System.Collections;
using System.Linq;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-02 and FRP-27: the main menu works without a model and without a save, and leads back into the same world.</summary>
    public sealed class MenuTests : SceneDriver
    {
        [UnityTest]
        public IEnumerator CreationKeys_EnterOnce_EscapeAndKeepTheName()
        {
            yield return ToTheMenu();
            yield return Click("New Game  ·  The Missing");
            yield return Until(() => Shows("STEP 1 / 11"), "the first step", 3600);
            yield return Frames(6);
            var field = Screen2D.Q<TextField>();
            field.value = "Ash";
            field.Focus();
            yield return Frames(2);
            var page = Screen2D.Q("CharCreationRedesign");
            void Down(KeyCode code)
            {
                using var key = KeyDownEvent.GetPooled((char)0, code, EventModifiers.None);
                key.target = page;
                page.SendEvent(key);
            }
            Down(KeyCode.Return);
            Down(KeyCode.Return);
            yield return Frames(6);
            Assert.That(Shows("STEP 2 / 11"), Is.True, "one advance");
            Down(KeyCode.Escape);
            yield return Frames(6);
            Assert.That(Shows("STEP 1 / 11"), Is.True);
            Assert.That(Screen2D.Q<TextField>().value, Is.EqualTo("Ash"));
        }

        /// <summary>CHAR-01 the way a player goes: the menu, back to it from the first step, eleven steps with one step back, the
        /// world, C, a save and a load.</summary>
        [UnityTest]
        public IEnumerator FromTheMenu_ThroughElevenSteps_TheSameCharacterArrives()
        {
            yield return ToTheMenu();
            yield return Click("New Game  ·  The Missing");
            yield return Until(() => Shows("STEP 1 / 11"), "the first step", 3600);
            yield return Click(Choice("← main menu"));
            yield return Until(() => InTheMenu && Shows("Resume"), "the main menu again");
            Assert.That(Screen2D.Q("CharCreationRedesign"), Is.Null, "and nothing of the wizard over it");
            yield return Click("New Game  ·  The Missing");
            var picks = new[]
            {
                new string[0], new[] { "grim" }, new[] { "survival" }, new[] { "crossroads" }, new string[0], new[] { "The Kiln" }, new string[0],
                new[] { "Diplomat", "Neutral Good", "History", "Athletics" }, new string[0], new string[0], new string[0],
            };
            for (int step = 1; step <= 11; step++)
            {
                yield return Until(() => Shows($"STEP {step} / 11"), "step " + step, 3600);
                yield return Frames(9);
                PlayerRoutes.Picture($"step-{step:00}");
                yield return Frames(3);
                if (step == 1) Screen2D.Q<TextField>().value = "Cinder Vey";
                foreach (var edge in new[] { new Vector2(Screen.width / 2f, 2f), new Vector2(2f, Screen.height / 2f) })
                {
                    var hit = Screen2D.panel.Pick(edge);
                    Assert.That(hit == Screen2D.Q("CharCreationBackdrop") || Screen2D.Q("CharCreationRedesign").Contains(hit), Is.True, $"at {edge} something else shows beside the wizard: {hit?.name}");
                }
                if (step == 3) // and one step back
                {
                    yield return Click(Choice("← back"));
                    yield return Until(() => Shows("STEP 2 / 11"), "the step before");
                    yield return Click(Choice("→"));
                    yield return Until(() => Shows("STEP 3 / 11"), "the step again");
                }
                if (step == 9 && EmberCrpg.Presentation.Ember.Forge.ForgeLocator.AssetForge?.IsAvailable() == true) // nobody has to wait for it, but here it is looked at
                {
                    yield return Until(() => Shows("painted by") || Shows("The sketch stays"), "the player's own portrait", 7200);
                    PlayerRoutes.Picture("portrait");
                    Note("the player's portrait: " + Texts("painted by").Concat(Texts("The sketch stays")).FirstOrDefault()?.text);
                    yield return Frames(3);
                }
                for (int question = 1; step == 5 && question <= 10; question++)
                {
                    yield return Click(Choice(string.Empty, question % 3)); // the three answers come first
                    yield return Frames(9);
                }
                if (step == 5) continue;
                if (step == 8) Assert.That(Choice("→"), Is.Null, "nobody goes on without a class");
                if (step == 10) Assert.That(Choice("→"), Is.Not.Null, "nobody has to wait for the history of the world");
                foreach (string pick in picks[step - 1])
                {
                    yield return Click(Choice(pick));
                    yield return Frames(3);
                    if (step != 8) continue;
                    bool five = pick != "History"; // the class has it already, so this takes it away
                    Assert.That((Shows(five ? "5 / 5" : "4 / 5"), Choice("→") != null), Is.EqualTo((true, five)), "after " + pick);
                    if (!five) PlayerRoutes.Picture("four-skills");
                }
                string next = step == 11 ? "BEGIN YOUR STORY" : "→"; // KEEP THIS ROLL, ACCEPT PORTRAIT ...
                yield return Until(() => Choice(next) != null, $"step {step} to be done", 3600);
                yield return Click(Choice(next));
            }
            yield return Until(() => Game != null, "the world", 3600);
            yield return TheWorldStands();
            yield return Until(() => EmberCrpg.Presentation.Ember.UI.InGame.InGameUiController.ActiveOpeningDismiss != null, "the opening page");
            yield return Tap(Keys.enterKey);
            yield return Until(() => Free, "the opening page to close");

            var born = Hero.Stats;
            string sheet = null;
            for (int look = 0; look < 2; look++) // now, and after a save and a load
            {
                yield return Tap(Keys.cKey);
                yield return Until(() => Shows("Cinder Vey"), "the character sheet");
                Assert.That(Shows("Diplomat") && Shows("The Kiln"), Is.True, Everything);
                foreach (int stat in new[] { Hero.Stats.Mig, Hero.Stats.Agi, Hero.Stats.End, Hero.Stats.Mnd, Hero.Stats.Ins, Hero.Stats.Pre })
                    Assert.That(Shows(stat.ToString()), Is.True, $"{stat} is not on the sheet: {Everything}");
                PlayerRoutes.Picture("sheet-" + look);
                sheet ??= Everything;
                yield return Tap(Keys.escapeKey);
                yield return Until(() => Free, "the sheet to close");
                if (look == 1) break;
                yield return Tap(Keys.f5Key);
                var before = Rig;
                yield return Tap(Keys.f9Key);
                yield return Until(() => Rig != before && Rig != null, "the load");
                yield return TheWorldStands();
            }
            Assert.That(Hero.Stats, Is.EqualTo(born));
            Note("arrived: " + sheet);
        }

        /// <summary>The owner found SKIP REVEAL grey in every game (27 December). Whoever skips it in a large world and begins at once is
        /// faster than the world: then the game waits for it, and it is the world that was shown.</summary>
        [UnityTest]
        public IEnumerator TheHistoryOfALargeWorld_CanBeSkippedAtOnce()
        {
            yield return ToTheMenu();
            yield return Click("New Game  ·  Open World");
            var picks = new[] { null, "grim", "survival", "crossroads", null, "The Kiln", null, "Rogue", null, null, null };
            float skipped = 0f, longest = 0f;
            for (int step = 1; step <= 11; step++)
            {
                yield return Until(() => Shows($"STEP {step} / 11"), "step " + step, 3600);
                yield return Frames(3);
                if (step == 1) Screen2D.Q<TextField>().value = "Cinder Vey";
                for (int question = 1; step == 5 && question <= 10; question++)
                {
                    yield return Click(Choice(string.Empty, 1));
                    yield return Frames(3);
                }
                if (step == 5) continue;
                if (picks[step - 1] != null) yield return Click(Choice(picks[step - 1]));
                yield return Frames(3);
                if (step == 10)
                {
                    PlayerRoutes.Picture("skip-reveal");
                    yield return Frames(2);
                    Assert.That(Choice("Skip Reveal") ?? Choice("Enter the World"), Is.Not.Null, "it can be pressed from the first moment on");
                    skipped = Time.realtimeSinceStartup;
                }
                yield return Click(Choice(step == 11 ? "BEGIN YOUR STORY" : "→"));
                if (step == 10) yield return Until(() => Shows("STEP 11 / 11"), "the last page, with one click", 5);
            }
            for (float last = Time.realtimeSinceStartup; Game == null || Rig == null; last = Time.realtimeSinceStartup)
            {
                yield return null;
                longest = Mathf.Max(longest, Time.realtimeSinceStartup - last);
                Assert.That(last - skipped, Is.LessThan(120f), "the world");
            }
            yield return TheWorldStands();
            Note($"from the skip to the first step {Time.realtimeSinceStartup - skipped:0.0} s, the longest picture {longest:0.0} s, {World.Overland.Settlements.Count} places, {World.MainQuest.RequiredInscriptions} pieces");
            Assert.That((World.IsShortAdventure, World.MainQuest.RequiredInscriptions, World.PlayerProfile.SkillIds.Count()), Is.EqualTo((false, 3, 5)));
        }

        [UnityTest]
        public IEnumerator TheMenu_SaysWhatIsMissing_AndResumeBringsTheSameWorldBack()
        {
            yield return ToTheMenu();
            yield return Click("Resume");
            Assert.That(Shows("No saved game yet."), Is.True, Everything);

            yield return Click("Options");
            var options = Object.FindFirstObjectByType<OptionsScreen>();
            foreach (var page in new[] { "Settings", "Audio & Display", "Local models", "AI providers", "Keybinds" })
            {
                Assert.That(options.ProofShowSection(page), Is.True, page);
                yield return Frames(9);
                PlayerRoutes.Picture("options-" + page);
                yield return Frames(3);
            }
            yield return Until(() => options.GetComponentsInChildren<UnityEngine.UI.Selectable>().Any(s => s.interactable), "the options to answer");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => !OptionsScreen.IsOpen, "the options to close");

            yield return NewAdventure();
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            yield return WalkTo(Spot(Plan.Doorstep(Plan.Shop)));
            World.PlayerGold = 123;
            yield return Tap(Keys.f5Key);
            var stood = Rig.position;
            float looked = Yaw;
            long minutes = World.Time.TotalMinutes;
            World.PlayerGold = 7; // never saved
            yield return Tap(Keys.escapeKey);
            yield return Click("Main Menu");
            yield return Until(() => InTheMenu && Shows("Resume"), "the main menu again");
            Assert.That(Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(s => s.isPlaying).Select(s => s.name), Is.Empty, "the street is not heard in here");

            yield return Click("Load Game");
            yield return Until(() => Shows("OCCUPIED"), "the list of saves");
            yield return Click("✕");
            yield return Until(() => !Shows("OCCUPIED"), "the list to close");
            yield return Click("Resume");
            yield return TheWorldStands();
            yield return Frames(5);
            Assert.That(World.PlayerGold, Is.EqualTo(123));
            Assert.That(World.Time.TotalMinutes, Is.InRange(minutes, minutes + 2));
            Assert.That(Apart(Rig.position, stood), Is.LessThan(0.5f));
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(Yaw, looked)), Is.LessThan(2f));
            Assert.That(Free, Is.True, Everything);
        }

        /// <summary>FRP-46, SAFE-05: one game of two is deleted, after a question, and nothing that only lies beside it.</summary>
        [UnityTest]
        public IEnumerator ADeletedGame_IsGone_AndNothingElseIs()
        {
            yield return NewAdventure();
            string folder = System.IO.Path.Combine(Saves, "saves"), place = System.IO.Path.Combine(folder, "manual_0.json");
            string Beside() => string.Join(" ", System.IO.Directory.GetFiles(folder).Where(file => !file.EndsWith("manual_0.json") && !file.EndsWith("manual_0.meta.json"))
                .OrderBy(file => file, System.StringComparer.Ordinal).Select(file => System.IO.Path.GetFileName(file) + ":" + System.IO.File.ReadAllText(file).GetHashCode()));
            int gold = World.PlayerGold;
            yield return Tap(Keys.f5Key);
            yield return Tap(Keys.escapeKey);
            yield return Click("Save / Load");
            yield return Click(Screen2D.Query<Button>().ToList().First(b => b.text == "SAVE" && Drawn(b) && b.parent.Query<Label>().ToList().Any(l => l.text == "Manual 1")));
            Assert.That(System.IO.File.Exists(place), Is.True, Everything);
            foreach (string mine in new[] { ".bak", ".keep", ".v5.personal" }) System.IO.File.WriteAllText(place + mine, "a copy of my own");
            string before = Beside();

            Button Last(string text) => Screen2D.Query<Button>().ToList().Last(b => b.text == text && Drawn(b));
            yield return Click(Last("DELETE"));
            Assert.That(Shows("with the older copies"), Is.True, Everything);
            PlayerRoutes.Picture("delete-asks");
            yield return Frames(2);
            yield return Click("KEEP IT");
            Assert.That(System.IO.File.Exists(place) && !Shows("KEEP IT"), Is.True, Everything);
            yield return Click(Last("DELETE"));
            yield return Click("DELETE FOR GOOD");
            Assert.That(Shows("Deleted "), Is.True, Everything);
            Assert.That((System.IO.File.Exists(place), Beside()), Is.EqualTo((false, before)));

            // In the menu it is gone too, and the other one opens.
            yield return Tap(Keys.escapeKey);
            yield return Tap(Keys.escapeKey);
            yield return Tap(Keys.escapeKey);
            yield return Click("Main Menu");
            yield return Until(() => InTheMenu && Shows("Resume"), "the main menu");
            yield return Click("Load Game");
            yield return Until(() => Shows("OCCUPIED"), "the list of saves");
            Assert.That((Texts("DELETE").Count, Beside()), Is.EqualTo((Texts("OCCUPIED").Count, before)));
            yield return Click(Screen2D.Query<Button>().ToList().Where(b => b.text == "LOAD" && b.enabledInHierarchy && Drawn(b)).ElementAt(1)); // before it stands the tab of that name
            yield return TheWorldStands();
            yield return Frames(5);
            Assert.That((World.PlayerGold, Beside()), Is.EqualTo((gold, before)));
        }
    }
}
