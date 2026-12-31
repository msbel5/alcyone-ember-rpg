using System;
using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Audio;
using EmberCrpg.Presentation.Ember.Save;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// FRP-24 AUDIO-02 and AUDIO-03: what one hears belongs to what happens now, and nothing is told by sound alone.
    /// The voices of the pack are really made here, but the listener is off, so nobody hears the test.
    /// </summary>
    public sealed class SoundTests : Swordplay
    {
        private float _music, _effects, _ambience;
        private bool _windows;

        public override void Setup()
        {
            base.Setup();
            (_music, _effects, _ambience, _windows) = (RuntimePlayerSettings.MusicVolume, RuntimePlayerSettings.SfxVolume,
                RuntimePlayerSettings.AmbienceVolume, RuntimePlayerSettings.WindowsVoice);
            RuntimePlayerSettings.WindowsVoice = false; // those speak past the game's own listener
            Levels(1f);
        }

        public override void TearDown()
        {
            SpeechDirector.StopConversationSpeech();
            (RuntimePlayerSettings.MusicVolume, RuntimePlayerSettings.SfxVolume, RuntimePlayerSettings.AmbienceVolume,
                RuntimePlayerSettings.WindowsVoice) = (_music, _effects, _ambience, _windows);
            base.TearDown();
        }

        private static void Levels(float all) => RuntimePlayerSettings.MusicVolume = RuntimePlayerSettings.SfxVolume
            = RuntimePlayerSettings.AmbienceVolume = RuntimePlayerSettings.VoiceVolume = all;

        private static ActorId Somebody(NpcRole trade)
            => Residents.BodyOf(World.NpcSeeds.First(n => n.Role == trade && n.Home.Value == Game.CurrentSettlementKey).Id);

        private static AudioSource Voice => GameObject.Find("SpeechPlaybackHost").GetComponent<AudioSource>();

        // A sentence that is still being made when the talk ends must not be heard a moment later.
        private static IEnumerator Silence(string after)
        {
            for (float since = Time.realtimeSinceStartup; Time.realtimeSinceStartup - since < 1.5f;)
            {
                Assert.That(SpeechPlaybackHost.Speaking, Is.False, () => $"somebody speaks on after {after}: {(Voice.isPlaying ? "one hears " + Voice.clip.name : "a line waits")}, "
                    + $"{Time.realtimeSinceStartup - since:0.00} s later in {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}. On screen: {Everything}");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AVoice_EndsWithTheTalk_WithTheDanger_AndWithTheScene()
        {
            if (!PiperSpeechSynth.Available) Assert.Ignore("the voice pack is not installed");
            yield return NewAdventure();
            yield return Silence("the opening page");

            var merchant = Somebody(NpcRole.Merchant);
            yield return TalkTo(merchant);
            yield return Until(() => SpeechPlaybackHost.Speaking, "a greeting");
            yield return Until(() => Voice.isPlaying, "the greeting's first sentence");
            Assert.That(Voice.spatialBlend, Is.EqualTo(1f), "one hears where they stand");
            Assert.That(Apart(Voice.transform.position, ViewOf(World.Actors.Get(merchant)).transform.position), Is.LessThan(1f));
            Assert.That(Voice.transform.position.y - ViewOf(World.Actors.Get(merchant)).transform.position.y, Is.InRange(1.4f, 1.8f), "from their mouth and not from their boots");
            yield return Tap(Keys.escapeKey);
            yield return Silence("Esc");

            // Whoever is gone says nothing more, and least of all from where they stood.
            yield return TalkTo(merchant);
            yield return Until(() => Voice.isPlaying, "the merchant's greeting");
            // They have to leave the world: a figure that is only switched off by hand is switched on again as soon as the next
            // minute is drawn, now and then before the voice has looked for it (Codex, 28 December, once in three runs).
            var gone = World.Actors.Get(merchant);
            void Draw() => Object.FindFirstObjectByType<EmberCrpg.Presentation.Ember.Bootstrap.EmberWorldHost>().ProjectWorldViewsNow();
            void LeaveTheWorld()
            {
                World.Actors.Remove(merchant);
                Draw();
            }
            LeaveTheWorld();
            yield return Frames(3);
            yield return Silence("they were gone");
            World.Actors.Add(gone);
            Draw(); // or nobody is there to talk to before the next minute
            if (!Free) yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");

            // The same while their voice is still being made.
            yield return TalkTo(merchant);
            yield return Until(() => SpeechPlaybackHost.Speaking, "the merchant's greeting to be on its way");
            Assert.That(Voice.isPlaying, Is.False, "it is not made yet");
            LeaveTheWorld();
            yield return Frames(3);
            yield return Silence("they were gone before their voice was there");
            World.Actors.Add(gone);
            Draw(); // or nobody is there to talk to before the next minute
            if (!Free) yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");

            // Somebody else, and a second question before the first is answered to the end.
            var smith = World.Actors.Get(Somebody(NpcRole.Blacksmith));
            yield return TalkTo(smith.Id);
            yield return Until(() => SpeechPlaybackHost.Speaking, "the smith's greeting");
            yield return Tap(Keys.digit1Key);
            yield return Tap(Keys.digit1Key);
            Assert.That(SpeechPlaybackHost.Speaking, Is.True, "the new question");
            smith.ApplyVitals(smith.Vitals.WithHealth(new VitalStat(smith.Vitals.Health.Current - 1, smith.Vitals.Health.Max)));
            yield return Until(() => Free, "the talk to break off");
            yield return Silence("the danger");

            // The one at the table is nowhere in particular.
            yield return Tap(Keys.rKey);
            yield return Until(() => Shows("AT THE TABLE"), "the Dungeon Master");
            Object.FindFirstObjectByType<InGameUiController>().SendMessage("AskOracle", "What do I know?");
            yield return Until(() => SpeechPlaybackHost.Speaking && Voice.isPlaying, "the Dungeon Master's voice");
            Assert.That(Voice.spatialBlend, Is.EqualTo(0f));
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the table to be left");
            yield return Silence("leaving the table");

            // A load in the middle of a word.
            yield return Tap(Keys.f5Key);
            yield return TalkTo(merchant);
            yield return Until(() => Voice.isPlaying, "the merchant again");
            var before = Rig;
            Object.FindFirstObjectByType<EmberSaveService>().Load();
            yield return Until(() => Rig != null && Rig != before, "the loaded world");
            yield return TheWorldStands();
            yield return Silence("the load");
            yield return TalkTo(merchant); // the one who spoke last is gone with their world, and that silences nobody else
            yield return Until(() => Voice.isPlaying, "the first words after the load");
        }

        // The first outlaw is also the town's bounty, and both together are a level.
        private IEnumerator Fell(ActorRecord foe)
        {
            foe.ApplyVitals(foe.Vitals.WithHealth(new VitalStat(0, foe.Vitals.Health.Max)));
            yield return Until(() => Shows("LEVEL UP!"), "the level for it");
            yield return SpendTheLevel();
        }

        private static AudioSource[] Themes => Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Where(s => s.clip != null && s.clip.name.StartsWith("music_")).ToArray();

        private static IEnumerator Theme(string name)
        {
            // The six themes are composed once per run of the game, on a thread of their own.
            for (float since = Time.realtimeSinceStartup; !Themes.Any(s => s.clip.name.StartsWith(name) && s.volume > 0.05f);)
            {
                Assert.That(Time.realtimeSinceStartup - since, Is.LessThan(90f), $"waited in vain for {name}: {string.Join(", ", Themes.Select(s => s.clip.name + " " + s.volume))}");
                Assert.That(Themes.Length, Is.LessThan(2), "two themes at once");
                yield return null;
            }
            Assert.That(Themes.Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length, Is.EqualTo(1), "one ear");
            Assert.That(Object.FindObjectsByType<RuntimeAudioDirector>(FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Object.FindObjectsByType<EmberAmbientAudio>(FindObjectsSortMode.None).Count(a => a.enabled), Is.EqualTo(0), "one bed of wind");
        }

        private static float Side => Rig.GetComponents<AudioSource>().Where(s => s.clip == null).Select(s => s.panStereo).OrderByDescending(Mathf.Abs).First();

        [UnityTest]
        public IEnumerator OneTheme_FollowsThePlace_AndDangerHasASide()
        {
            yield return NewAdventure();
            yield return Theme("music_day");
            var inn = GameObject.Find("InnSound").GetComponent<AudioSource>();
            Assert.That(Apart(inn.transform.position, RuntimeInteriorInfo.TavernWorld), Is.LessThan(0.1f));
            Assert.That((inn.spatialBlend, inn.rolloffMode, inn.loop), Is.EqualTo((1f, AudioRolloffMode.Linear, true)), "it gets louder on the way there");
            Assert.That(inn.volume, Is.GreaterThan(0.1f));

            yield return TravelTo(World.MainQuest.FinalDelveId);
            RestTheCursor();
            var foe = OneFoe(AtAWall().Outside); // the others are gone, this one waits behind a wall
            yield return Theme("music_night"); // no sun down here
            Assert.That(GameObject.Find("InnSound"), Is.Null);

            // It comes from the left, then from the right.
            yield return WalkTo(Corner(1), 0.4f);
            foreach (int side in new[] { -1, 1 })
            {
                var middle = InRoom(0f, 0f);
                var ahead = middle - Rig.position;
                yield return Face(Rig.position + Quaternion.Euler(0f, side * 90f, 0f) * -ahead);
                Assert.That(Vector3.Dot(Rig.right, (middle - Rig.position).normalized) * side, Is.GreaterThan(0.9f));
                Put(foe, Corner(-1));
                yield return Until(() => Side * side > 0.4f, "a sound from side " + side);
            }
            yield return Theme("music_battle");
            yield return Fell(foe);
            yield return Theme("music_night");
            yield return TravelTo(World.Overland.Settlements.First(s => s.Id.Value != World.MainQuest.FinalDelveId).Id.Value);
            yield return Theme("music_day");
        }

        [UnityTest]
        public IEnumerator WithoutAnySound_TheTalk_TheBlow_AndTheTrapAreStillTold()
        {
            Levels(0f);
            yield return NewAdventure();
            yield return TalkTo(Somebody(NpcRole.Merchant));
            Assert.That(Everything.Length, Is.GreaterThan(80), "the talk is written");
            yield return Silence("nothing at all: a voice nobody hears is not made");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");

            yield return TravelTo(World.MainQuest.FinalDelveId);
            RestTheCursor();
            var foe = OneFoe(AtAWall().Outside);
            yield return WalkTo(Corner(1), 0.4f);
            Put(foe, Corner(-1));
            yield return Until(() => Shows("IT DRAWS BACK"), "the warning before the blow");
            int blows = WorldCombatFeedbackFeed.FoeBlowStamp;
            yield return Until(() => WorldCombatFeedbackFeed.FoeBlowStamp != blows, "the blow");
            yield return null;
            Assert.That(new[] { "YOU ARE HIT", "IT MISSES YOU", "YOU STEPPED CLEAR", "BLOCKED" }.Any(Shows), Is.True, Everything);
            yield return Fell(foe);

            var ground = DelveGround.For(Plan.Seed);
            var corridor = GameObject.Find("C" + ground.Trapped.Id).transform;
            Vector3 Along(float z) => corridor.TransformPoint(0f, 0f, z);
            float near = Apart(Rig.position, Along(-2.2f)) < Apart(Rig.position, Along(2.2f)) ? -2.2f : 2.2f;
            yield return WalkTo(Along(near), 0.4f);
            Assert.That(Game.CombatHud.LastEventLine, Does.Contain("pressure plate"));
            Assert.That(Shows("pressure plate"), Is.True, Everything);
            int health = Hero.Vitals.Health.Current;
            yield return Follow(new[] { Along(-near) }, 0.3f);
            Assert.That(Hero.Vitals.Health.Current, Is.LessThan(health));
            Assert.That(Shows($"{health - Hero.Vitals.Health.Current} damage"), Is.True, Everything);
        }
    }
}
