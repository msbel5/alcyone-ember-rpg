using System;
using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.Views;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-06 and MAGIC-02: what the hand does is what the body does, once.</summary>
    public sealed class LiveInputTests : SceneDriver
    {
        /// <summary>The wheel turns what lies under the cursor, also when nothing on the page has been clicked yet.</summary>
        [UnityTest]
        public IEnumerator TheWheel_TurnsTheListUnderTheCursor_WithoutAClickBefore()
        {
            yield return NewAdventure(shortAdventure: false);
            yield return Tap(Keys.mKey);
            yield return Until(() => Shows("World Map"), "the map");
            yield return Frames(15);
            var list = Page().Query<ScrollView>().ToList().OrderByDescending(view => view.verticalScroller.highValue).First();
            var middle = list.contentViewport.worldBound.center;
            PointAt(middle);
            yield return Frames(9);
            Nudge(9f);
            yield return Frames(9);
            var seen = Pointer.position.ReadValue();
            string first = $"the list is at {middle}, the game has the cursor at {seen.x},{Screen.height - seen.y}{(Real ? ", Windows at " + WindowsHands.Where() : string.Empty)}";
            for (int notch = 0; notch < 5; notch++)
            {
                Wheel(-1);
                yield return Frames(3);
            }
            Note($"{first}; five notches turned it by {list.scrollOffset.y}");
            Assert.That(list.scrollOffset.y, Is.GreaterThan(50f), first);
        }

        [UnityTest]
        public IEnumerator EveryPixelTurnsTheSame_AndADiagonalIsNoShortcut()
        {
            yield return NewAdventure();

            // One flick, a hundred small moves and a faster screen: 100 pixels are 20 degrees each time.
            foreach (var (frames, rate) in new[] { (1, 30f), (100, 30f), (100, 144f) })
            {
                FrameTime = 1f / rate;
                yield return Frames(3);
                float before = Yaw;
                for (int i = 0; i < frames; i++)
                {
                    Nudge(100f / frames);
                    yield return null;
                }
                yield return Frames(60);
                Assert.That(Mathf.DeltaAngle(before, Yaw), Is.EqualTo(20f).Within(0.3f), $"{frames} frames at {rate} per second");
            }
            FrameTime = 1f / 30f;

            yield return Face(Rig.position + OpenGround(11f));
            float straight = 0f, slanted = 0f, running = 0f;
            yield return Pace(speed => straight = speed, Keys.wKey);
            yield return Face(Rig.position + OpenGround(11f));
            yield return Pace(speed => slanted = speed, Keys.wKey, Keys.dKey);
            yield return Face(Rig.position + OpenGround(16f));
            yield return Pace(speed => running = speed, Keys.wKey, Keys.leftShiftKey);
            Note($"metres a second: forward {straight:0.00}, forward and sideways {slanted:0.00}, running {running:0.00}");
            Assert.That(straight, Is.EqualTo(4.5f).Within(0.1f));
            Assert.That(slanted, Is.EqualTo(straight).Within(0.1f), "two keys are not faster than one");
            Assert.That(running, Is.EqualTo(7.2f).Within(0.15f));

            var at = Rig.position;
            yield return Frames(30);
            Assert.That(Apart(at, Rig.position), Is.LessThan(0.01f), "nobody walks on without a key");
        }

        [UnityTest]
        public IEnumerator EachKeyGoesItsOwnWay_AndWithoutAKeyNothingMoves()
        {
            yield return NewAdventure();
            var at = Rig.position;
            float yaw = Yaw, pitch = Pitch;
            yield return Frames(60);
            Assert.That((Apart(at, Rig.position), Mathf.DeltaAngle(yaw, Yaw), pitch - Pitch), Is.EqualTo((0f, 0f, 0f)), "two seconds with the hands off");

            foreach (var (keys, side) in new[] { (new[] { Keys.wKey }, 0f), (new[] { Keys.dKey }, 90f), (new[] { Keys.sKey }, 180f), (new[] { Keys.aKey }, -90f),
                         (new[] { Keys.wKey, Keys.aKey }, -45f), (new[] { Keys.sKey, Keys.dKey }, 135f) })
            {
                string name = string.Join("+", keys.Select(k => k.name));
                yield return Face(Rig.position + Quaternion.Euler(0f, -side, 0f) * OpenGround(7f));
                at = Rig.position;
                foreach (var key in keys) Press(key);
                yield return Frames(30);
                foreach (var key in keys) Release(key);
                var went = Rig.position - at;
                went.y = 0f;
                Assert.That(went.magnitude, Is.GreaterThan(2f), name + " walks");
                Assert.That(Mathf.DeltaAngle(side, Vector3.SignedAngle(Rig.forward, went, Vector3.up)), Is.EqualTo(0f).Within(3f), name);
                yield return Frames(15);
                at = Rig.position;
                yield return Frames(30);
                Assert.That(Apart(at, Rig.position), Is.LessThan(0.01f), name + " was let go");
            }

            at = Rig.position;
            Press(Keys.wKey);
            Press(Keys.sKey);
            yield return Frames(30);
            Release(Keys.wKey);
            Release(Keys.sKey);
            Assert.That(Apart(at, Rig.position), Is.LessThan(0.05f), "forward and back at once is nowhere");
        }

        [UnityTest]
        public IEnumerator TheHeadTurnsAllFourWays_AlsoAfterThreePages()
        {
            yield return NewAdventure();
            for (int page = 0; page <= 3; page++)
            {
                foreach (var (right, up) in new[] { (100f, 0f), (-100f, 0f), (0f, 100f), (0f, -100f) })
                {
                    float yaw = Yaw, pitch = Pitch;
                    Nudge(right, up);
                    yield return Frames(30);
                    Assert.That(Mathf.DeltaAngle(yaw, Yaw), Is.EqualTo(right * 0.2f).Within(0.2f), $"after {page} pages");
                    Assert.That(Mathf.DeltaAngle(pitch, Pitch), Is.EqualTo(-up * 0.2f).Within(0.2f), $"after {page} pages");
                }
                if (page == 3) break;
                yield return Tap(new[] { Keys.iKey, Keys.mKey, Keys.jKey }[page]);
                Assert.That(Free, Is.False);
                float held = Yaw;
                Nudge(200f, 100f);
                yield return Frames(5);
                Assert.That(Mathf.DeltaAngle(held, Yaw), Is.EqualTo(0f).Within(0.01f), "a page has the mouse");
                yield return Tap(Keys.escapeKey);
                yield return Until(() => Free, "the page to close");
                yield return Frames(3);
            }
            Nudge(0f, 5000f);
            yield return Frames(30);
            Assert.That(Mathf.Abs(Mathf.DeltaAngle(0f, Pitch)), Is.LessThan(90f), "nobody looks over backwards");
        }

        [UnityTest]
        public IEnumerator TypingToTheDungeonMaster_IsNoShortcut_AndTheGameTakesOverAgain()
        {
            yield return NewAdventure();
            yield return Tap(Keys.rKey);
            Assert.That(Shows("AT THE TABLE"), Is.True, Everything);
            var field = Page().Q<TextField>();
            yield return Click(field);
            var at = Rig.position;
            float yaw = Yaw;
            foreach (var key in new[] { Keys.wKey, Keys.aKey, Keys.sKey, Keys.dKey, Keys.spaceKey, Keys.cKey, Keys.rKey, Keys.iKey, Keys.mKey, Keys.eKey,
                         Keys.jKey, Keys.kKey, Keys.gKey, Keys.tKey, Keys.hKey, Keys.digit1Key, Keys.f5Key })
                yield return Tap(key);
            if (Real) Assert.That(field.value, Does.StartWith("wasd"), "the keys write into the field");
            field.value = "wasd crime";
            yield return Click("SEND");
            yield return Until(() => Texts("wasd crime").Count > 0, "the words at the table");
            Assert.That(Shows("AT THE TABLE"), Is.True, Everything);
            Assert.That((Apart(at, Rig.position), Mathf.DeltaAngle(yaw, Yaw)), Is.EqualTo((0f, 0f)));
            yield return TheGameTakesOverAgain();
        }

        [UnityTest]
        public IEnumerator ALongTalk_ByNumberByMouseAndTyped_KeepsTheLastAnswerInView()
        {
            yield return NewAdventure();
            yield return TalkTo(Nearest().DomainActorId);
            int asked = 0;
            for (int i = 0; i < 12; i++)
            {
                var topics = Page().Query<Button>().ToList().Where(b => Drawn(b) && b.text.StartsWith("1. ", StringComparison.Ordinal)).ToList();
                if (topics.Count == 0 || i % 3 == 2)
                {
                    Page().Q<TextField>().value = $"What did you see on day {i}, and who else was there with you when it happened? I ask because the three who are missing "
                        + "must have come past here, and somebody has to remember what they carried, whom they spoke to and which way they went.";
                    yield return Click("ASK");
                }
                else if (i % 3 == 0) yield return Tap(Keys.digit1Key);
                else yield return Click(topics[0]);
                asked++;
                yield return Frames(40); // for the answer, and for the page to follow it
                Assert.That(Shows("FAREWELL"), Is.True, $"after {asked} lines: {Everything}");
                var thread = Page().Q<ScrollView>();
                var window = thread.contentViewport.worldBound;
                var lines = thread.contentContainer.Query<TextElement>().ToList().Where(t => !string.IsNullOrWhiteSpace(t.text)).ToList();
                Assert.That(lines.Where(t => t.worldBound.xMin < window.xMin - 1f || t.worldBound.xMax > window.xMax + 1f).Select(t => t.text), Is.Empty, "cut at the side");
                var last = lines.Last().worldBound;
                float seen = Mathf.Min(last.yMax, window.yMax) - Mathf.Max(last.yMin, window.yMin);
                Assert.That(seen, Is.GreaterThan(Mathf.Min(last.height, window.height) - 3f), $"the answer to line {asked} is out of sight: {last} in {window}");
            }
            Note($"{asked} lines, by number, by mouse and typed");
            yield return TheGameTakesOverAgain();
        }

        // One step back ends it, and keys and mouse belong to the body again.
        private IEnumerator TheGameTakesOverAgain()
        {
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "one step back to end it", 60);
            Assert.That(InGameUiController.TypingFocused, Is.False);
            yield return Face(Rig.position + OpenGround(4f));
            var at = Rig.position;
            Press(Keys.wKey);
            yield return Frames(20);
            Release(Keys.wKey);
            Assert.That(Apart(at, Rig.position), Is.GreaterThan(1.5f), "W walks again");
            float yaw = Yaw;
            Nudge(100f);
            yield return Frames(30);
            Assert.That(Mathf.DeltaAngle(yaw, Yaw), Is.EqualTo(20f).Within(0.3f), "and the mouse turns the head");
        }

        [UnityTest]
        [UnityPlatform(exclude = new[] { RuntimePlatform.WindowsEditor })] // only a real window can lose the front
        public IEnumerator AnotherWindowInFront_StopsTheWalk_AndTheGameComesBackAsItWas()
        {
            if (!Real) yield break;
            yield return NewAdventure();
            yield return Face(Rig.position + OpenGround(11f));
            Press(Keys.wKey);
            yield return Frames(15);
            WindowsHands.LeaveTheGame();
            yield return Frames(15);
            var at = Rig.position;
            float yaw = Yaw, pitch = Pitch;
            yield return Frames(45);
            Assert.That(Application.isFocused, Is.False);
            Assert.That(Apart(at, Rig.position), Is.LessThan(0.05f), "nobody walks behind another window");
            WindowsHands.ComeBack();
            yield return Until(() => Application.isFocused, "the game in front again");
            Release(Keys.wKey);
            yield return Frames(30);
            Assert.That(Mathf.DeltaAngle(yaw, Yaw), Is.EqualTo(0f).Within(0.5f), "the head was not turned");
            Assert.That(Mathf.DeltaAngle(pitch, Pitch), Is.EqualTo(0f).Within(0.5f), "nor tilted");
            yield return Tap(Keys.iKey);
            Assert.That(Free, Is.False);
            yield return TheGameTakesOverAgain();
        }

        private static float Pitch => Rig.Find("EyeCamera").localEulerAngles.x;

        [UnityTest]
        public IEnumerator TheMouseMoveThatClosesAScreen_DoesNotTurnTheHead()
        {
            yield return NewAdventure();
            yield return Tap(Keys.mKey);
            Assert.That(Shows("World Map"), Is.True);
            float yaw = Yaw;
            Press(Keys.escapeKey);
            Nudge(900f, 300f); // the cursor jumps back to the middle
            yield return null;
            Release(Keys.escapeKey);
            yield return Until(() => Free, "the map to close");
            yield return Frames(20);
            Assert.That(Mathf.DeltaAngle(yaw, Yaw), Is.EqualTo(0f).Within(0.01f));
            Nudge(50f);
            yield return Frames(30);
            Assert.That(Mathf.DeltaAngle(yaw, Yaw), Is.EqualTo(10f).Within(0.2f), "the next move counts again");
        }

        [UnityTest]
        public IEnumerator TypingToSomeone_MovesNothing_AndOneQuestionHasOneAnswer()
        {
            yield return NewAdventure();
            yield return TalkTo(Nearest().DomainActorId);
            var field = Screen2D.Q<TextField>();
            yield return Click(field);
            Assert.That(InGameUiController.TypingFocused, Is.True);

            var at = Rig.position;
            float yaw = Yaw;
            int gold = World.PlayerGold;
            foreach (var key in new[] { Keys.wKey, Keys.aKey, Keys.sKey, Keys.dKey, Keys.spaceKey, Keys.cKey, Keys.rKey, Keys.iKey, Keys.mKey,
                         Keys.eKey, Keys.fKey, Keys.tKey, Keys.hKey, Keys.digit1Key, Keys.digit2Key, Keys.f5Key, Keys.f9Key })
                yield return Tap(key);
            Nudge(400f);
            yield return Frames(20);
            Assert.That(Apart(at, Rig.position), Is.LessThan(0.02f));
            Assert.That(Yaw, Is.EqualTo(yaw).Within(0.01f));
            Assert.That(Shows("FAREWELL"), Is.True, "still the same talk: " + Everything);
            Assert.That(System.IO.Directory.Exists(System.IO.Path.Combine(Saves, "saves"))
                && System.IO.Directory.GetFiles(System.IO.Path.Combine(Saves, "saves")).Length > 0, Is.False, "F5 while typing saves nothing");

            int crimes = World.Events.Events.Count(e => e.Kind == WorldEventKind.WitnessRecorded);
            field.value = "wasd crime";
            yield return Click("ASK");
            yield return Until(() => Texts("wasd crime").Count > 0, "the question on screen");
            yield return Frames(30);
            Assert.That(Texts("wasd crime").Count, Is.EqualTo(1), Everything);
            Assert.That(World.PlayerGold, Is.EqualTo(gold));
            Assert.That(World.Events.Events.Count(e => e.Kind == WorldEventKind.WitnessRecorded), Is.EqualTo(crimes));

            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
            Assert.That(World.TalkingTo.IsEmpty, Is.True);
        }

        [UnityTest]
        public IEnumerator TwoPeopleAndAProp_AreOneTarget_AndOneTalk()
        {
            yield return NewAdventure();
            var first = Nearest();
            var here = World.Actors.Get(first.DomainActorId);
            var second = ActorView.Shown.First(v => v != first && v.HasDomainActorId && World.Actors.Get(v.DomainActorId).Role != ActorRole.Enemy);
            World.Actors.Get(second.DomainActorId).MoveTo(here.Position.Translate(1, 0));
            yield return Until(() => Apart(first.transform.position, second.transform.position) < 2.6f, "two people side by side", 400);

            int talks = World.Events.Events.Count(e => e.Kind == WorldEventKind.ActorTalked);
            yield return TalkTo(first.DomainActorId);
            Assert.That(World.Events.Events.Count(e => e.Kind == WorldEventKind.ActorTalked), Is.LessThanOrEqualTo(talks + 1));
            Assert.That(World.TalkingTo.IsEmpty, Is.False);
            var with = World.TalkingTo;
            yield return Tap(Keys.eKey);
            yield return Tap(Keys.eKey);
            Assert.That(World.TalkingTo, Is.EqualTo(with), "more presses start no second talk");
            Assert.That(Texts("FAREWELL").Count, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ASecondPressWhileTheHandsGather_AndAKeyHeldThroughTheCooldown_PayForOneSpell()
        {
            yield return NewAdventure();
            Hero.ApplyVitals(Hero.Vitals.WithHealth(new VitalStat(Hero.Vitals.Health.Max - 20, Hero.Vitals.Health.Max)));
            int spells = 0;
            for (int i = 0; i < 20 && Hero.Vitals.Mana.Current >= 10; i++) // it may fizzle, that costs nothing
            {
                int mana = Hero.Vitals.Mana.Current, health = Hero.Vitals.Health.Current;
                yield return Tap(Keys.digit2Key); // Mending Touch
                yield return Frames(4);
                Press(Keys.digit2Key); // once more while the hands gather
                yield return Frames(150); // and it stays down through the cooldown
                Release(Keys.digit2Key);
                yield return Frames(3);
                var change = (mana - Hero.Vitals.Mana.Current, Hero.Vitals.Health.Current - health);
                Note($"mana {mana} -> {Hero.Vitals.Mana.Current}, health {health} -> {Hero.Vitals.Health.Current}: {Game.CombatHud.LastEventLine}");
                Assert.That(change, Is.EqualTo((0, 0)).Or.EqualTo((10, 6)));
                if (change != (0, 0)) spells++;
            }
            Assert.That(spells, Is.GreaterThan(0), "no cast ever succeeded");
        }

        private static ActorView Nearest() => ActorView.Shown
            .Where(v => v.HasDomainActorId && World.Actors.TryGet(v.DomainActorId, out var a) && a.Role != ActorRole.Enemy && a.Role != ActorRole.Player && a.IsAlive)
            .OrderBy(v => Apart(v.transform.position, Rig.position)).First();

        // A way with nothing on it for that many metres.
        private static Vector3 OpenGround(float metres)
        {
            var feet = Rig.position;
            for (int turn = 0; turn < 48; turn++)
            {
                var way = Quaternion.Euler(0f, turn * 7.5f, 0f) * Vector3.forward;
                if (Physics.CapsuleCastAll(feet + Vector3.up * 0.75f, feet + Vector3.up * 1.6f, 0.45f, way, metres, ~(1 << 2), QueryTriggerInteraction.Ignore)
                    .All(h => (h.collider.excludeLayers & (1 << 2)) != 0)) // the living let one pass
                    return way * 5f;
            }
            Assert.Fail($"no {metres} m of open ground around {feet}");
            return default;
        }

        private IEnumerator Pace(Action<float> tell, params ButtonControl[] keys)
        {
            foreach (var key in keys) Press(key);
            yield return Frames(30);
            var from = Rig.position;
            float since = Time.time;
            yield return Frames(30);
            tell(Apart(from, Rig.position) / (Time.time - since));
            if (Apart(from, Rig.position) < 1f) Note($"stood still: ahead {Ahead(Rig.forward)}");
            foreach (var key in keys) Release(key);
            yield return Frames(30);
        }
    }
}
