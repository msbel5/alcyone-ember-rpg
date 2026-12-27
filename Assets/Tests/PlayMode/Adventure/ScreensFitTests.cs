using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// FRP-25 UI-01 on the 1920 by 1080 canvas that carries every screen: no text is cut, covered or off the page, and
    /// every button can be hit. The stage only scales that canvas, so what fits here fits at every size.
    /// </summary>
    public sealed class ScreensFitTests : Swordplay
    {
        private float _textScale;
        private int _checked;
        private readonly List<string> _flaws = new List<string>();

        public override void Setup()
        {
            _textScale = RuntimePlayerSettings.TextScale;
            _flaws.Clear();
            base.Setup();
        }

        public override void TearDown()
        {
            RuntimePlayerSettings.TextScale = _textScale;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator NoTextIsCut_AndNoButtonIsOutOfReach([Values(1f, 1.3f)] float textScale)
        {
            RuntimePlayerSettings.TextScale = textScale; // the smallest and the largest choice in the options
            yield return NewAdventure();
            yield return Check("the street");
            foreach (string screen in new[] { "inventory", "character", "spellbook", "journal", "worldmap", "rest", "colony", "consul", "crafting", "pause", "savegame", "trade" })
                yield return Look(screen);
            Ui.ProofToggleBrowser();
            yield return Settled();
            yield return Check("the list of screens");
            Ui.ProofToggleBrowser();
            yield return Settled();

            // Whoever has the most to say, before and after two answers.
            var here = new SettlementId(Game.CurrentSettlementKey);
            foreach (var role in new[] { NpcRole.Blacksmith, NpcRole.Sage, NpcRole.Innkeeper, NpcRole.Merchant })
            {
                yield return TalkTo(Residents.BodyOf(World.NpcSeeds.First(n => n.Role == role && n.Home.Equals(here)).Id));
                yield return Settled();
                yield return Check("the " + role);
                foreach (string pick in new[] { "1. ", "2. " })
                {
                    if (!Shows(pick)) break;
                    yield return Click(pick);
                    yield return Settled();
                    yield return Check($"the {role}'s answer");
                }
                yield return Tap(Keys.escapeKey);
                yield return Until(() => Free, "the talk to end");
            }
            Assert.That(CompanionService.TryRecruit(World, Residents.BodyOf(World.NpcSeeds.First(n => n.Role == NpcRole.Guard && n.Home.Equals(here)).Id),
                null, out var why, 1000), Is.True, why);

            yield return TravelTo(World.MainQuest.FinalDelveId);
            yield return Near(RuntimeDungeonLayoutInfo.ChestWorld, 2.1f);
            yield return Look("loot");
            yield return Look("journal");
            World.PlayerXp = 100;
            yield return Until(() => Shows("LEVEL UP!"), "the level");
            yield return Settled();
            yield return Check("level up");
            yield return Tap(Keys.escapeKey);
            yield return Frames(3);
            Hero.ApplyVitals(Hero.Vitals.WithHealth(new VitalStat(0, Hero.Vitals.Health.Max)));
            yield return Until(() => Shows("YOU HAVE FALLEN."), "the page of the fallen");
            yield return Settled();
            yield return Check("death");

            Assert.That(_flaws, Is.Empty, $"text at {textScale:0.0}:\n" + string.Join("\n", _flaws));
        }

        private static InGameUiController Ui => Object.FindFirstObjectByType<InGameUiController>();

        private static IEnumerator Settled() => Frames(4); // the page is laid out a frame after it is built

        private IEnumerator Look(string screen)
        {
            Ui.ProofOpenScreen(screen);
            yield return Settled();
            yield return Check(screen);
            Ui.ProofCloseScreens();
            yield return Settled();
        }

        // A line that has just changed gets its box a frame later, so only what is wrong twice is wrong.
        private IEnumerator Check(string screen)
        {
            var first = FlawsOf(screen);
            yield return Frames(3);
            _flaws.AddRange(first.Intersect(FlawsOf(screen)));
            PlayerRoutes.Picture($"{RuntimePlayerSettings.TextScale:0.0}-{++_checked:00}-{screen}");
            yield return null;
        }

        private static List<string> FlawsOf(string screen)
        {
            var flaws = new List<string>();
            var stage = Screen2D.Q("InGameStage");
            float scale = stage.worldBound.width / stage.layout.width;
            void Flaw(string what, VisualElement e) => flaws.Add($"{screen}: {what}: {Label(e)}");
            foreach (var layer in stage.Children())
            {
                var seen = new List<(TextElement Text, Rect Ink)>();
                foreach (var text in layer.Query<TextElement>().ToList().Where(t => !string.IsNullOrWhiteSpace(t.text) && Drawn(t)))
                {
                    var box = text.contentRect;
                    var need = Need(text);
                    if (need.x > box.width + 2f || need.y > box.height + 2f) Flaw($"needs {need.x:0}x{need.y:0} and has {box.width:0}x{box.height:0}", text);
                    var ink = Ink(text, need, scale);
                    if (!Clip(text, stage, ref ink, out var cutBy)) Flaw("cut off by " + cutBy, text);
                    if (ink.width > 0f && ink.height > 0f) seen.Add((text, ink));
                }
                for (int i = 0; i < seen.Count; i++)
                    for (int j = i + 1; j < seen.Count; j++)
                    {
                        float wide = Mathf.Min(seen[i].Ink.xMax, seen[j].Ink.xMax) - Mathf.Max(seen[i].Ink.xMin, seen[j].Ink.xMin);
                        float high = Mathf.Min(seen[i].Ink.yMax, seen[j].Ink.yMax) - Mathf.Max(seen[i].Ink.yMin, seen[j].Ink.yMin);
                        if (wide > 2f * scale && high > 4f * scale) Flaw($"lies {wide / scale:0}x{high / scale:0} over '{Label(seen[j].Text)}'", seen[i].Text);
                    }
            }
            if (Free) return flaws;
            foreach (var button in (Page() ?? stage).Query<Button>().ToList().Where(b => b.enabledInHierarchy && Drawn(b)))
            {
                var at = button.worldBound.center;
                var window = button.GetFirstAncestorOfType<ScrollView>()?.contentViewport.worldBound;
                if (window.HasValue && !window.Value.Contains(at)) continue; // the wheel brings it up
                var hit = button.panel.Pick(at);
                if (hit != button && !button.Contains(hit)) Flaw("cannot be clicked, over it lies " + Label(hit), button);
            }
            return flaws;
        }

        private static string Label(VisualElement e)
        {
            string text = (e as TextElement)?.text ?? e?.Q<TextElement>()?.text ?? e?.name + " " + e?.GetType().Name;
            return text.Length > 60 ? text.Substring(0, 60) + "..." : text;
        }

        private static Vector2 Need(TextElement text) => text.resolvedStyle.whiteSpace == WhiteSpace.Normal
            ? text.MeasureTextSize(text.text, text.contentRect.width, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined)
            : text.MeasureTextSize(text.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined);

        // Where the letters are, which is less than the box they are in.
        private static Rect Ink(TextElement text, Vector2 need, float scale)
        {
            var inner = text.contentRect;
            var box = text.LocalToWorld(new Rect(inner.x, inner.y, inner.width, inner.height));
            float wide = need.x * scale, high = need.y * scale;
            string align = text.resolvedStyle.unityTextAlign.ToString();
            float x = align.EndsWith("Left", StringComparison.Ordinal) ? box.xMin : align.EndsWith("Right", StringComparison.Ordinal) ? box.xMax - wide : box.center.x - wide / 2f;
            float y = align.StartsWith("Upper", StringComparison.Ordinal) ? box.yMin : align.StartsWith("Lower", StringComparison.Ordinal) ? box.yMax - high : box.center.y - high / 2f;
            return new Rect(x, y, wide, high);
        }

        // False when some of the letters can never be seen. What a page has scrolled away can be scrolled back.
        private static bool Clip(VisualElement e, VisualElement stage, ref Rect ink, out string by)
        {
            by = null;
            const float slack = 1f;
            for (var box = e.hierarchy.parent; box != null; box = box.hierarchy.parent) // parent alone skips the window of a scroll view
            {
                var edge = box.worldBound;
                bool window = box.GetFirstAncestorOfType<ScrollView>()?.contentViewport == box;
                if (!window && box != stage && box.style.overflow != Overflow.Hidden) continue;
                bool sideways = ink.xMin < edge.xMin - slack || ink.xMax > edge.xMax + slack;
                bool upright = ink.yMin < edge.yMin - slack || ink.yMax > edge.yMax + slack;
                if (sideways || (upright && !window))
                {
                    by = box == stage ? "the edge of the screen" : Label(box);
                    return false;
                }
                ink = Rect.MinMaxRect(Mathf.Max(ink.xMin, edge.xMin), Mathf.Max(ink.yMin, edge.yMin), Mathf.Min(ink.xMax, edge.xMax), Mathf.Min(ink.yMax, edge.yMax));
                if (box == stage || ink.height <= 0f) return true;
            }
            return true;
        }
    }
}
