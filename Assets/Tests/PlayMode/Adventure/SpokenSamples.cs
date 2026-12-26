using System;
using System.Collections;
using System.IO;
using EmberCrpg.Presentation.Ember.Audio;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>Sentences spoken by the game's own voices, as a microphone would hand them over. No person's voice is in any test,
    /// and none of these is kept.</summary>
    internal static class SpokenSamples
    {
        /// <param name="noise">How loud it hisses round the voice, 0 to 1.</param>
        public static IEnumerator Make(string words, int voice, float noise, Action<float[]> done)
        {
            Assert.That(PiperSpeechSynth.TrySpeak(words, voice, out string path), Is.True, "somebody to say it");
            byte[] wave = null;
            for (float since = Time.realtimeSinceStartup; wave == null && Time.realtimeSinceStartup - since < 20f;)
            {
                yield return null;
                try
                {
                    using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
                    if (file.Length <= 44) continue;
                    wave = new byte[file.Length];
                    file.Read(wave, 0, wave.Length);
                }
                catch (IOException) { } // it is still being written
            }
            Assert.That(wave, Is.Not.Null, "the voice never came");
            File.Delete(path);
            int rate = BitConverter.ToInt32(wave, 24), length = (wave.Length - 44) / 2, pause = SpeechRecognizer.Rate / 4;
            var dice = new System.Random(voice * 31 + words.Length);
            var sound = new float[(int)((long)length * SpeechRecognizer.Rate / rate) + 2 * pause];
            for (int i = 0; i < sound.Length; i++)
            {
                float at = (i - pause) * (float)rate / SpeechRecognizer.Rate;
                int one = (int)at;
                float Sample(int k) => k < 0 || k >= length ? 0f : BitConverter.ToInt16(wave, 44 + k * 2) / 32768f;
                float hiss = noise == 0f ? 0f : noise * (float)(Math.Sqrt(-2d * Math.Log(1d - dice.NextDouble())) * Math.Cos(2d * Math.PI * dice.NextDouble()));
                sound[i] = Mathf.Clamp((at < 0f ? 0f : Mathf.Lerp(Sample(one), Sample(one + 1), at - one)) + hiss, -1f, 1f);
            }
            done(sound);
        }
    }
}
