using System;
using System.Collections.Generic;
using EmberCrpg.Simulation.AiDm;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Audio
{
    /// <summary>
    /// Everything said to the player aloud: the person they talk to, the question they picked and the Dungeon Master.
    /// Each speaker keeps one voice. An answer is read once it is settled, never while it is still being written.
    /// The game's own voices come first, the voice of Windows when those are missing or the player prefers it. With
    /// neither, or at level zero, the text on the screen is all there is.
    /// </summary>
    public static class SpeechDirector
    {
        /// <summary>The voice key of the Dungeon Master. The narrator speaks from everywhere, people from where they stand.</summary>
        public const ulong Narrator = 7UL;

        private static readonly SpokenAnswer Answer = new SpokenAnswer();
        private static ulong _speaker;
        private static ulong _anchorKey;
        private static bool? _anchorWoman;
        private static Transform _anchorTransform;
        private static readonly List<Action> Held = new List<Action>(); // what is to be said once the player has finished
        private static bool _givesWay;

        /// <summary>The person of this conversation: their voice comes FROM their figure.</summary>
        public static void SetSpeaker(ulong voiceKey, bool? woman, Transform anchor)
        {
            if (_anchorKey != 0 && _anchorKey != voiceKey) VoiceInput.Cancel();
            _anchorKey = voiceKey;
            _anchorWoman = woman;
            _anchorTransform = anchor;
        }

        /// <summary>LIVE BUG ('konusmadan cikinca tts durmuyor'): the conversation is OVER - nobody says another word.</summary>
        public static void StopConversationSpeech()
        {
            VoiceInput.Cancel();
            _speaker = _anchorKey = 0;
            _anchorTransform = null;
            Hush();
        }

        /// <summary>The player asks something new, so whoever was still answering falls silent. A question picked from
        /// the list is read out. What the player typed is private: leave the words out.</summary>
        public static void Ask(ulong playerKey = 0UL, bool? woman = null, string pickedQuestion = null)
        {
            Hush();
            if (pickedQuestion != null) SpeakRouted(pickedQuestion, playerKey, woman, null);
        }

        /// <summary>The player speaks into the microphone, so nobody else does. Whoever was speaking breaks off and does not begin
        /// again, and what is answered meanwhile is said when the player has finished.</summary>
        public static void GiveWay(bool toThePlayer, bool discard = false)
        {
            _givesWay = toThePlayer;
            if (toThePlayer || discard) { Silence(); return; }
            foreach (var words in Held) words();
            Held.Clear();
        }

        /// <summary>The same line may be handed over in every frame. It is said once.</summary>
        public static void FeedFinal(ulong voiceKey, string finalLine)
        {
            if (string.IsNullOrWhiteSpace(finalLine)) return;
            if (voiceKey != _speaker) Answer.Begin();
            _speaker = voiceKey;
            var sentences = Answer.Next(finalLine, true, out bool replaced);
            if (replaced) Silence();
            bool here = voiceKey == _anchorKey;
            foreach (var sentence in sentences)
                SpeakRouted(sentence, voiceKey, here ? _anchorWoman : null, here ? _anchorTransform : null);
        }

        private static void Hush()
        {
            Answer.Begin();
            Silence();
        }

        private static void Silence()
        {
            Held.Clear();
            SpeechPlaybackHost.Flush();
            WindowsSpeechService.StopSpeaking();
        }

        private static void SpeakRouted(string text, ulong voiceKey, bool? woman, Transform anchor)
        {
            if (!Application.isPlaying) return; // an editor test has no listener and must not start a voice process
            if (UI.Options.RuntimePlayerSettings.VoiceVolume <= 0f) return; // nobody would hear it, so nobody reads it
            if (_givesWay) { Held.Add(() => SpeakRouted(text, voiceKey, woman, anchor)); return; }
            if (!UI.Options.RuntimePlayerSettings.WindowsVoice && PiperSpeechSynth.Available)
            {
                var (voice, pitch) = PiperSpeechSynth.CastFor(voiceKey, woman);
                if (PiperSpeechSynth.TrySpeak(text, voice, out var wavPath))
                {
                    SpeechPlaybackHost.Enqueue(wavPath, pitch, anchor);
                    return;
                }
            }
            WindowsSpeechService.SpeakChunk(text, voiceKey, woman);
        }

    }
}
