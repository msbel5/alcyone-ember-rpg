using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// FRP-25 UI-02. Every button of every page is clicked once, each time from the same state of the world. The page has
    /// to answer, and what a save would hold may change only where the button says so.
    /// </summary>
    public sealed class EveryButtonTests : SceneDriver
    {
        private const string Elsewhere = "clicked in another test";
        private const string Chosen = "the only one there is, and already chosen";
        private const string Told = "npcMemories worldEventNextSequence worldEvents";
        private const string Traded = "inventory lastNarrative npcMemories playerGold shops"  // from the shelf of the trader
            + "|inventory lastNarrative npcMemories playerGold shops stockpiles"; // or from the store of the town
        private const string PutDown = "inventory looseItems";
        private const float Still = 0.0001f; // the clock of the world all but stands, so whatever changes was the button

        private readonly List<string> _wrong = new List<string>();

        [UnityTest]
        public IEnumerator InTheMenus()
        {
            yield return NewAdventure();
            _wrong.Clear();
            var pack = World.PlayerInventory;
            foreach (var (template, name, count) in new[] { ("healing_potion", "Healing Potion", 2), ("iron_ore", "Iron Ore", 4), ("fuel", "Fuel", 2) })
                pack.TryAdd(new InventoryItem(World.MintItem(), template, name, count));
            pack.TryAdd(WorldItemCatalog.CreateWornIronSword(World.MintItem()));
            Hero.ApplyVitals(Hero.Vitals.WithHealth(new VitalStat(Hero.Vitals.Health.Max - 9, Hero.Vitals.Health.Max)));

            if (Application.isBatchMode) yield return Sweep("the street", () => Frames(1)); // in a window the mouse turns the head there and points at nothing
            yield return Sweep("the list of screens", OpenTheList);
            yield return Sweep("inventory", () => Open("inventory"), ("UNEQUIP", "playerEquipment"));
            yield return Sweep("inventory, the potion", () => Open("inventory", "Healing Potion"), ("USE", "actors inventory player"), ("PUT", PutDown));
            yield return Sweep("inventory, the sword", () => Open("inventory", "Worn Iron Sword"), ("EQUIP", "playerEquipment"), ("PUT", PutDown));
            yield return Sweep("character", () => Open("character"));
            yield return Sweep("spellbook", () => Open("spellbook"), ("CAST NOW", Elsewhere), ("Flame Bolt", Chosen), ("2 · ", "playerKnownSpellIds"));
            yield return Sweep("journal", () => Open("journal"), ("Grashethyshstead", Chosen));
            yield return Sweep("worldmap", () => Open("worldmap"));
            yield return Sweep("rest", () => Open("rest"), ("WAIT", Elsewhere), ("SLEEP", Elsewhere));
            yield return Sweep("colony", () => Open("colony"));
            yield return Sweep("consul", () => Open("consul"));
            yield return Sweep("crafting", () => Open("crafting"), ("CRAFT", "inventory worldEventNextSequence worldEvents"));
            yield return Sweep("pause", () => Open("pause"), ("Main Menu", Elsewhere));
            yield return Sweep("savegame", () => Open("savegame"), ("SAVE", Elsewhere), ("OVERWRITE", Elsewhere));
            yield return Sweep("trade, from afar", () => Open("trade")); // it says so and nothing changes hands
            var here = new SettlementId(Game.CurrentSettlementKey);
            World.Actors.Get(Residents.BodyOf(World.NpcSeeds.First(n => n.Role == NpcRole.Merchant && n.Home.Equals(here)).Id))
                .MoveTo(Game.BillboardOriginCell().Translate(Mathf.RoundToInt(Rig.position.x) + 1, Mathf.RoundToInt(Rig.position.z)));
            yield return Sweep("trade", () => Open("trade"), ("Buy", Traded), ("Sell", Traded));
            yield return Sweep("trade, one more", () => Open("trade", "+"), ("Buy", Traded), ("Sell", Traded));
            World.PlayerXp = 100;
            yield return Until(() => Shows("LEVEL UP!"), "the level");
            Ui.ProofCloseScreens();
            yield return Frames(3);
            yield return Sweep("character with a level", () => Open("character"));
            yield return Sweep("levelup", () => Open("levelup"));
            yield return Sweep("levelup, a point spent", () => Open("levelup", "+"));
            Verdict();
        }

        [UnityTest]
        public IEnumerator InATalk([Values(NpcRole.Innkeeper, NpcRole.Sage, NpcRole.Guard, NpcRole.Blacksmith, NpcRole.Merchant)] NpcRole role)
        {
            yield return NewAdventure();
            _wrong.Clear();
            var here = new SettlementId(Game.CurrentSettlementKey);
            var who = Residents.BodyOf(World.NpcSeeds.First(n => n.Role == role && n.Home.Equals(here)).Id);
            yield return Sweep("the " + role, () => Talk(who),
                ("Who went missing", "lastNarrative mainQuestHeardWitness mainQuestReason mainQuestStory npcMemories"),
                ("What can you tell me about", Told),
                ("What happened here", Told),
                ("Any news?", "npcMemories"), // every question asked is remembered as asked
                ("Do you have work for me?", "npcMemories worldContracts"),
                ("Do you need a hand at the forge?", "inventory npcMemories quests worldEventNextSequence worldEvents"),
                ("Will you travel with me?", role == NpcRole.Guard || role == NpcRole.Merchant ? "companionIds " + Told : "npcMemories")); // the counters of a town are stocked before anybody looks
            Verdict();
        }

        [UnityTest]
        public IEnumerator AtTheChest()
        {
            yield return NewAdventure();
            _wrong.Clear();
            yield return TravelTo(World.MainQuest.FinalDelveId);
            yield return Near(RuntimeDungeonLayoutInfo.ChestWorld, 2.1f);
            yield return Sweep("loot", () => Open("loot"), ("TAKE ALL", "delveSites inventory lastNarrative mainQuestAct mainQuestClaimedDelveIds mainQuestStory playerEquipment"));
            Verdict();
        }

        [UnityTest]
        public IEnumerator TheBookCasts_AndTheSettingsLeadBackToThePause()
        {
            yield return NewAdventure();
            Hero.ApplyVitals(Hero.Vitals.WithHealth(new VitalStat(Hero.Vitals.Health.Max - 20, Hero.Vitals.Health.Max)));
            int mana = Hero.Vitals.Mana.Current, health = Hero.Vitals.Health.Current;
            for (int i = 0; i < 20 && Hero.Vitals.Mana.Current == mana; i++) // it may fizzle, that costs nothing
            {
                yield return Open("spellbook", "Restoration");
                yield return Click("CAST NOW");
                Assert.That(Free, Is.True, "the book closes before the hands move");
                yield return Frames(60);
            }
            Assert.That((mana - Hero.Vitals.Mana.Current, Hero.Vitals.Health.Current - health), Is.EqualTo((10, 6)), Game.CombatHud.LastEventLine);

            yield return Tap(Keys.escapeKey);
            yield return Click("Settings");
            yield return Until(() => OptionsScreen.IsOpen, "the settings");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => !OptionsScreen.IsOpen, "the settings to close");
            yield return Frames(3);
            Assert.That(Shows("Resume"), Is.True, Everything);
            yield return Click("Resume");
            Assert.That(Free, Is.True, Everything);
        }

        private static InGameUiController Ui => Object.FindFirstObjectByType<InGameUiController>();

        private void Verdict() => Assert.That(_wrong, Is.Empty, string.Join("\n", _wrong));

        private IEnumerator Open(string page, string click = null)
        {
            Ui.ProofOpenScreen(page);
            yield return Frames(4);
            if (click == null) yield break;
            var target = Clickables().FirstOrDefault(b => Name(b).IndexOf(click, StringComparison.Ordinal) >= 0);
            Assert.That(target, Is.Not.Null, $"{page} has no '{click}': {Everything}");
            yield return Click(target);
            yield return Frames(3);
        }

        private IEnumerator OpenTheList()
        {
            Ui.ProofToggleBrowser();
            yield return Frames(4);
        }

        private IEnumerator Talk(ActorId who)
        {
            Time.captureDeltaTime = 1f / 30f;
            yield return TalkTo(who);
            yield return Frames(4);
            Time.captureDeltaTime = Still;
        }

        private IEnumerator Close()
        {
            if (OptionsScreen.IsOpen)
            {
                Time.captureDeltaTime = 1f / 30f;
                yield return Tap(Keys.escapeKey);
                yield return Until(() => !OptionsScreen.IsOpen, "the options to close");
                Time.captureDeltaTime = Still;
            }
            Ui.ProofCloseScreens();
            yield return Frames(3);
        }

        // Each act names a button by how its text begins and the parts of a save it may change; "?" only reports them.
        private IEnumerator Sweep(string page, Func<IEnumerator> open, params (string Button, string Saved)[] acts)
        {
            string start = Game.ExportStateJson();
            Time.captureDeltaTime = Still;
            yield return open();
            var names = Clickables().Select(Name).ToList();
            Assert.That(names, Is.Not.Empty, page + " has no button");
            for (int i = 0; i < names.Count; i++)
            {
                string allowed = Allowed(names[i]);
                if (allowed == Elsewhere) continue;
                string look = null, before = null, saved = null;
                // A tab or a card that is already chosen says so only after another one was.
                for (int first = -1; first < names.Count; first++)
                {
                    if (first >= 0 && (first == i || names[first] == "✕" || Allowed(names[first]) != string.Empty)) continue;
                    yield return Close();
                    yield return open();
                    if (first >= 0)
                    {
                        yield return Click(Clickables()[first]);
                        yield return Frames(3);
                    }
                    int at = first < 0 ? i : Clickables().Select(Name).ToList().IndexOf(names[i]);
                    if (at < 0) continue;
                    before = Look();
                    var kept = Fields(Game.ExportStateJson());
                    yield return Click(Clickables()[at]);
                    yield return Frames(3);
                    Game.AdvanceTick(Game.TickIndex); // brings in what was thought about aside, without a minute passing
                    yield return Frames(3);
                    look = Look();
                    saved = Changed(kept, Fields(Game.ExportStateJson()));
                    if (look != before || saved.Length > 0) break;
                }
                Note($"{page} / {names[i]}: {(look == before ? "looks the same" : Page() == null ? OptionsScreen.IsOpen ? "options" : "closes" : "answers")}{(saved.Length > 0 ? ", changes " + saved : string.Empty)}");
                if (look == before && saved.Length == 0 && allowed != Chosen) _wrong.Add($"{page}: '{names[i]}' does nothing");
                if (allowed != "?" && allowed != Chosen && !allowed.Split('|').Contains(saved)) _wrong.Add($"{page}: '{names[i]}' changes '{saved}' and not '{allowed}'");
                if (saved.Length == 0) continue;
                yield return Close();
                Game.RestoreStateJson(start);
                Game.AdvanceTick(Game.TickIndex);
                yield return Frames(3);
            }
            yield return Close();
            Time.captureDeltaTime = 1f / 30f;
            yield return Frames(3);

            string Allowed(string name) => acts.Where(a => name.TrimStart("0123456789. ".ToCharArray()).StartsWith(a.Button, StringComparison.Ordinal) || name.StartsWith(a.Button, StringComparison.Ordinal)).Select(a => a.Saved).FirstOrDefault() ?? string.Empty;
        }

        private static List<VisualElement> Clickables() => (Page() ?? Screen2D.Q("InGameStage")).Query<VisualElement>().ToList()
            .Where(e => (e is Button || e.name == "PackCard" || e.name == "PromptChip") && e.enabledInHierarchy && Drawn(e)).ToList();

        private static string Name(VisualElement e)
        {
            string name = string.Join(" ", e.Query<TextElement>().ToList().Select(t => t.text).Where(t => !string.IsNullOrWhiteSpace(t)));
            return name.Length > 0 ? name : e.name + " " + e.parent.IndexOf(e);
        }

        // Everything on the page that a player can tell apart.
        private static string Look()
        {
            var look = new StringBuilder().Append(Free).Append(OptionsScreen.IsOpen).Append(InGameUiController.TypingFocused);
            var page = Page();
            if (page == null) return look.ToString();
            foreach (var e in page.Query<VisualElement>().ToList().Where(Drawn))
                look.Append('|').Append((e as TextElement)?.text).Append((e as TextField)?.value).Append(e.enabledInHierarchy)
                    .Append(e.resolvedStyle.backgroundColor).Append(e.resolvedStyle.borderTopColor).Append(e.resolvedStyle.color);
            return look.ToString();
        }

        // The counter of the numbers of things runs on wherever a heap is split. ItemIdentityTests looks after it.
        private static string Changed(Dictionary<string, string> before, Dictionary<string, string> after)
            => string.Join(" ", after.Keys.Union(before.Keys).Where(k => k != "lastItemId").Where(k => !before.TryGetValue(k, out var a) || !after.TryGetValue(k, out var b) || a != b)
                .OrderBy(k => k, StringComparer.Ordinal));

        // The outermost fields of a JSON object.
        private static Dictionary<string, string> Fields(string json)
        {
            var fields = new Dictionary<string, string>();
            string key = null;
            int depth = 0, from = 0;
            bool quoted = false;
            for (int i = 0; i < json.Length; i++)
            {
                char c = json[i];
                if (quoted)
                {
                    if (c == '\\') i++;
                    else if (c == '"') quoted = false;
                    continue;
                }
                if (c == '"') quoted = true;
                if (c == '{' || c == '[') depth++;
                if (c == '{' && depth == 1) from = i + 1;
                if (c == ':' && depth == 1 && key == null)
                {
                    key = json.Substring(from, i - from).Trim().Trim('"');
                    from = i + 1;
                }
                if ((c == ',' && depth == 1) || (c == '}' && depth == 1))
                {
                    if (key != null) fields[key] = json.Substring(from, i - from);
                    key = null;
                    from = i + 1;
                }
                if (c == '}' || c == ']') depth--;
            }
            return fields;
        }
    }
}
