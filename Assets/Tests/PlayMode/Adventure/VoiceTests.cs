using System;
using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Audio;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// FRP-44 VOICE-03 with an ear that needs no microphone: it is only opened while a key or a button is held, whatever breaks
    /// off leaves nothing, and only the player's own yes makes words of it that somebody hears. Writing does the same without it.
    /// </summary>
    public sealed class VoiceTests : Swordplay
    {
        private sealed class Ear : IEar
        {
            public static int Opened, Closed;
            public string Refuses;
            public float[] Sound = new float[SpeechRecognizer.Rate], Given;

            public string Open(string device, int seconds)
            {
                if (Refuses == null) Opened++;
                return Refuses;
            }

            public bool Alive { get; set; } = true;

            public float[] Close()
            {
                Closed++;
                return Given = (float[])Sound.Clone();
            }
        }

        private Func<IEar> _real;
        private Func<bool> _focus;
        private Ear _ear;

        public override void Setup()
        {
            base.Setup();
            (_real, _focus) = (VoiceInput.NewEar, VoiceInput.HasFocus);
            VoiceInput.HasFocus = () => true;
            VoiceInput.NewEar = () => _ear;
            _ear = new Ear();
            Ear.Opened = Ear.Closed = 0;
            RuntimePlayerSettings.Microphone = false;
        }

        public override void TearDown()
        {
            VoiceInput.Cancel();
            SpeechDirector.StopConversationSpeech();
            (VoiceInput.NewEar, VoiceInput.HasFocus) = (_real, _focus);
            RuntimePlayerSettings.Microphone = false;
            base.TearDown();
        }

        private static TextField Line => Screen2D.Q<TextField>("SayField");
        private static bool IsOpen => Line != null && Drawn(Line);

        // The hands of a test reach the game and not the pages. Of Windows both get the key.
        private static void Enter()
        {
            using var key = KeyDownEvent.GetPooled('\n', KeyCode.Return, EventModifiers.None);
            key.target = Line;
            Line.SendEvent(key);
        }

        // What Windows sends while a letter is held: first the key, then the letter, over and over.
        private static IEnumerator Types(TextField field, char letter, int times)
        {
            for (int i = 0; i < times; i++)
            {
                using var key = KeyDownEvent.GetPooled(letter, KeyCode.None, EventModifiers.None);
                key.target = field.Q<TextElement>();
                field.SendEvent(key);
                yield return null;
            }
        }

        private IEnumerator SomebodyInFront(NpcRole trade, Action<ActorRecord> who)
        {
            var person = World.Actors.Get(Residents.BodyOf(World.NpcSeeds.First(n => n.Role == trade && n.Home.Value == Game.CurrentSettlementKey).Id));
            Put(person, Rig.position + new Vector3(0f, 0f, 2f));
            yield return Until(() => Apart(ViewOf(person).transform.position, Rig.position) < 3f, "them to stand there");
            yield return Face(ViewOf(person).transform.position);
            yield return Frames(4);
            who(person);
        }

        [UnityTest]
        public IEnumerator HoldingX_PreservesAFullOrSelectedDraft()
        {
            if (!SpeechRecognizer.Available) Assert.Ignore("No recognizer installed");
            yield return NewAdventure();
            RuntimePlayerSettings.Microphone = true;
            yield return Tap(Keys.yKey);
            yield return Until(() => IsOpen, "say");
            var field = Line;
            const string words = "Çığ 🐾";
            field.maxLength = words.Length;
            foreach (int end in new[] { words.Length, 1 })
            {
                field.value = words;
                field.Focus();
                field.SelectRange(words.Length, end);
                yield return Frames(4);
                Press(Keys.xKey);
                yield return Types(field, 'x', 2);
                yield return Until(() => VoiceInput.State == EarState.Listening, "fake microphone");
                Assert.That(field.value, Is.EqualTo(words));
                VoiceInput.Cancel();
                Release(Keys.xKey);
                yield return Frames(6);
                Assert.That(field.value, Is.EqualTo(words));
            }
        }

        [UnityTest]
        public IEnumerator SwitchedOff_NothingListens_AndWritingDoesTheSame()
        {
            yield return NewAdventure();
            Press(Keys.xKey);
            yield return Frames(20);
            Release(Keys.xKey);
            yield return Frames(5);
            Assert.That((Ear.Opened, Free), Is.EqualTo((0, true)), "the key does nothing while the switch is off");

            ActorRecord guard = null;
            yield return SomebodyInFront(NpcRole.Guard, person => guard = person);
            long minute = World.Time.TotalMinutes;
            yield return Tap(Keys.yKey);
            yield return Until(() => IsOpen, "the line");
            Assert.That(Shows("HOLD TO SPEAK"), Is.False);
            yield return Frames(120);
            Assert.That(World.Time.TotalMinutes, Is.InRange(minute, minute + 1), "the world waits while one writes");
            Line.value = "Is the watch still taking volunteers?";
            PlayerRoutes.Picture("say-line");
            yield return Frames(2);
            Enter();
            yield return Until(() => Shows("FAREWELL"), "the talk");
            Assert.That(World.SpokenAloud, Is.EqualTo(1L));
            Assert.That(Texts("Is the watch still taking volunteers?").Count, Is.EqualTo(1), "it is what they were asked, once");
            Assert.That(guard.Name, Is.Not.Null.And.Matches<string>(name => Shows(name.Split(' ')[0])), "and the one in front answers");
            PlayerRoutes.Picture("say-talk");
            yield return Frames(2);
            Assert.That(Ear.Opened, Is.Zero);
        }

        [UnityTest]
        public IEnumerator HeldDown_ItListens_AndOnlyTheirOwnYesSaysIt()
        {
            if (!SpeechRecognizer.Available || !PiperSpeechSynth.Available) Assert.Ignore("nothing here speaks or understands speech");
            yield return NewAdventure();
            yield return SpokenSamples.Make("Is the watch still taking volunteers?", 7, 0f, sound => _ear.Sound = sound);
            yield return SomebodyInFront(NpcRole.Guard, _ => { });
            RuntimePlayerSettings.Microphone = true;
            AudioListener.volume = 0.01f;
            Press(Keys.xKey);
            yield return Until(() => Shows("LISTENING"), "the sign that it listens");
            Assert.That(AudioListener.volume, Is.LessThan(0.002f), "what the game says does not come back into it");
            PlayerRoutes.Picture("say-listening");
            yield return Types(Line, 'x', 12);
            Assert.That(Line.value, Is.Empty, "the held key writes nothing (the owner's xxxx, 27 December)");
            yield return Frames(8);
            Release(Keys.xKey);
            yield return Types(Line, 'x', 1);
            yield return Until(() => IsOpen && Line.value.Length > 0, "the words");
            Note($"understood: {Line.value}");
            Assert.That(AudioListener.volume, Is.EqualTo(0.01f).Within(0.0001f));
            Assert.That(Line.value.ToLowerInvariant(), Does.Contain("watch").And.Contain("volunteers"));
            Assert.That(_ear.Given.All(sample => sample == 0f), Is.True, "the sound is wiped as soon as the words are out of it");
            Assert.That((Ear.Opened, Ear.Closed, World.SpokenAloud), Is.EqualTo((1, 1, 0L)), "nobody has heard anything yet");
            yield return Frames(30);
            Assert.That(World.SpokenAloud, Is.Zero, "and it says nothing by itself");
            yield return Click("SAY IT");
            yield return Until(() => Shows("FAREWELL"), "the talk");
            Assert.That((World.SpokenAloud, Shows("volunteers")), Is.EqualTo((1L, true)));

            // In a talk the button does it, and what is written there already stays.
            var field = Page().Q<TextField>();
            field.value = "Tell me,";
            var button = Page().Q<MicButton>();
            Assert.That(Drawn(button), Is.True);
            PointAt(button.worldBound.center);
            yield return Frames(2);
            Press(Pointer.leftButton);
            yield return Until(() => Shows("LISTENING"), "the button to listen");
            Release(Pointer.leftButton);
            yield return Until(() => field.value.Length > 12, "the words in the talk");
            Assert.That(field.value, Does.StartWith("Tell me, "));
            Assert.That(World.SpokenAloud, Is.EqualTo(1L));

            // The key does it too. Tapped it is a letter, held it speaks and takes its letter back.
            yield return Until(() => VoiceInput.State == EarState.Quiet, "it to be done");
            yield return Frames(4);
            field.value = "Is the e";
            field.Focus();
            field.SelectRange(8, 8);
            Press(Keys.xKey);
            yield return Types(field, 'x', 1);
            yield return null;
            Release(Keys.xKey);
            yield return Frames(4);
            Assert.That((field.value, VoiceInput.State), Is.EqualTo(("Is the ex", EarState.Quiet)), "a tap writes");
            Press(Keys.xKey);
            yield return Types(field, 'x', 1);
            yield return Until(() => Shows("LISTENING"), "the held key to listen");
            yield return Types(field, 'x', 6);
            Assert.That(field.value, Is.EqualTo("Is the ex"), "and its letters are gone");
            Release(Keys.xKey);
            yield return Until(() => field.value.Length > 12, "the words of the key");
            Assert.That(field.value, Does.StartWith("Is the ex ").And.Not.Contain("xx"));
        }

        /// <summary>The owner held X in a talk, and the one opposite began to talk as well (27 December): the line on the page was read out
        /// once more. Whoever was speaking does not begin again, and what is answered meanwhile waits until the key is up.</summary>
        [UnityTest]
        public IEnumerator WhileThePlayerSpeaks_NobodyElseDoes()
        {
            if (!SpeechRecognizer.Available || !PiperSpeechSynth.Available) Assert.Ignore("nothing here speaks or understands speech");
            yield return NewAdventure();
            yield return SpokenSamples.Make("Is the watch still taking volunteers?", 7, 0f, sound => _ear.Sound = sound);
            (RuntimePlayerSettings.Microphone, RuntimePlayerSettings.VoiceVolume) = (true, 1f);
            ActorRecord guard = null;
            yield return SomebodyInFront(NpcRole.Guard, person => guard = person);
            yield return TalkTo(guard.Id);
            yield return Until(() => SpeechPlaybackHost.Speaking, "the greeting");
            yield return Until(() => !SpeechPlaybackHost.Speaking, "the end of the greeting");
            var field = Page().Q<TextField>();
            IDialogSource talk = Game;
            IEnumerator Silence(string when)
            {
                for (float since = Time.realtimeSinceStartup; Time.realtimeSinceStartup - since < 1f;)
                {
                    Assert.That(SpeechPlaybackHost.Speaking, Is.False, "somebody speaks " + when);
                    yield return null;
                }
            }
            IEnumerator HoldTheKey(string when, Action meanwhile = null)
            {
                field.value = string.Empty;
                Press(Keys.xKey);
                yield return Until(() => VoiceInput.State == EarState.Listening, "the microphone " + when);
                meanwhile?.Invoke();
                yield return Silence("into the microphone " + when);
                Release(Keys.xKey);
                if (meanwhile != null) yield return Until(() => SpeechPlaybackHost.Speaking, "what was answered meanwhile, now that the key is up");
                yield return Until(() => field.value.Length > 0, "the words " + when);
            }

            yield return HoldTheKey("after the greeting");
            yield return Silence("before the player has sent it");
            talk.SelectTopic(talk.GetTopics()[0]);
            yield return Until(() => SpeechPlaybackHost.Speaking, "an answer");
            yield return HoldTheKey("in the middle of an answer");
            yield return Silence("though they were interrupted");
            yield return HoldTheKey("as an answer comes", () => talk.SelectTopic(talk.GetTopics()[1]));
            yield return Click("ASK");
            yield return Until(() => SpeechPlaybackHost.Speaking, "the answer to what was sent");
        }

        public enum Trouble { ThoughtBetter, LeftTheWindow, DeviceGone, NoDevice, OnlyTouched, Muted }

        [UnityTest]
        public IEnumerator WhateverBreaksOff_LeavesNothing([Values] Trouble what)
        {
            if (!SpeechRecognizer.Available) Assert.Ignore("nothing here understands speech");
            yield return NewAdventure();
            RuntimePlayerSettings.Microphone = true;
            AudioListener.volume = 0.01f;
            for (int i = 0; i < _ear.Sound.Length; i++) _ear.Sound[i] = what == Trouble.Muted ? 0f : 0.3f * Mathf.Sin(i * 0.2f);
            if (what == Trouble.OnlyTouched) _ear.Sound = _ear.Sound.Take(SpeechRecognizer.Rate / 10).ToArray();
            if (what == Trouble.NoDevice) _ear.Refuses = "No microphone is connected.";
            Press(Keys.xKey);
            yield return Until(() => IsOpen, "the line");
            yield return Frames(10);
            if (what != Trouble.NoDevice) Assert.That(VoiceInput.State, Is.EqualTo(EarState.Listening));
            if (what == Trouble.ThoughtBetter) yield return Tap(Keys.escapeKey);
            if (what == Trouble.LeftTheWindow) VoiceInput.HasFocus = () => false;
            if (what == Trouble.DeviceGone) _ear.Alive = false;
            yield return Frames(3);
            Release(Keys.xKey);
            yield return Frames(20);
            Assert.That((VoiceInput.State, World.SpokenAloud), Is.EqualTo((EarState.Quiet, 0L)));
            Assert.That(Ear.Opened, Is.EqualTo(Ear.Closed), "it is shut");
            Assert.That(_ear.Given == null || _ear.Given.All(sample => sample == 0f), Is.True, "and wiped");
            Assert.That(AudioListener.volume, Is.EqualTo(0.01f).Within(0.0001f), "the game is as loud as before");
            if (what == Trouble.ThoughtBetter)
            {
                Assert.That(Free, Is.True);
                yield break;
            }
            Assert.That(Line.value, Is.Empty);
            string told = VoiceInput.Problem;
            Note($"{what}: {told}");
            Assert.That(told, Is.Not.Null);
            yield return Until(() => Shows(told), "the reason, in words");
            Line.value = "Hello there!"; // writing goes on as ever
            Enter();
            yield return Until(() => World.SpokenAloud == 1L, "it to be said");
        }
    }
}
