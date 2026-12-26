#if UNITY_EDITOR
using System.Linq;
using EmberCrpg.Presentation.Ember.Audio;
using EmberCrpg.Presentation.Ember.WorldDirector;
using NUnit.Framework;
using UnityEngine;

namespace EmberCrpg.Tests.EditMode.Presentation
{
    /// <summary>FRP-44 VOICE-01, as far as numbers can tell: a door sounds like wood and iron and never holds a tone. Whether it
    /// sounds right is for ears to say.</summary>
    public sealed class DoorSoundTests
    {
        // How much the sound repeats itself after the best interval between 60 and 900 Hz: near 1 for a string, low for a knock on wood.
        private static float Tone(float[] data, int from, int length)
        {
            float best = 0f;
            for (int lag = RuntimeAudioSynth.Rate / 900; lag < RuntimeAudioSynth.Rate / 60; lag++)
            {
                double both = 0, one = 1e-9, other = 1e-9;
                for (int i = from; i < Mathf.Min(data.Length - lag, from + length); i++) { both += data[i] * data[i + lag]; one += data[i] * data[i]; other += data[i + lag] * data[i + lag]; }
                best = Mathf.Max(best, (float)(both / System.Math.Sqrt(one * other)));
            }
            return best;
        }

        [Test]
        public void EachThingThatHappensToADoor_HasASoundOfItsOwn([Values] DoorSound sound)
        {
            var data = RuntimeAudioSynth.RenderDoor(sound, 11u);
            float peak = data.Max(Mathf.Abs), tail = data.Skip(data.Length * 9 / 10).Max(Mathf.Abs);
            Assert.That(data.All(sample => !float.IsNaN(sample)), Is.True);
            Assert.That(peak, Is.InRange(0.2f, 0.7f), "loud enough, and not clipped");
            Assert.That(tail, Is.LessThan(peak * 0.25f), "it has died away at its end");
            Assert.That(data.Length / (float)RuntimeAudioSynth.Rate, Is.InRange(0.4f, 1.2f));
            Assert.That(RuntimeAudioSynth.RenderDoor(sound, 11u), Is.EqualTo(data), "the same every time");
            Assert.That(RuntimeAudioSynth.RenderDoor(sound, 12u), Is.Not.EqualTo(data), "and there is more than one of them");
        }

        [Test]
        public void TheHinge_IsNoString()
        {
            foreach (uint seed in new[] { 1u, 2u, 3u, 4u })
            {
                var open = RuntimeAudioSynth.RenderDoor(DoorSound.Open, seed);
                int from = (int)(0.12f * RuntimeAudioSynth.Rate), length = (int)(0.25f * RuntimeAudioSynth.Rate);
                float hinge = Tone(open, from, length);
                var plucked = Enumerable.Range(0, open.Length).Select(i => Mathf.Sin(i * 2f * Mathf.PI * 110f / RuntimeAudioSynth.Rate) * Mathf.Exp(-i / 9000f)).ToArray();
                TestContext.WriteLine($"seed {seed}: the hinge repeats itself to {hinge:0.00}, a string to {Tone(plucked, from, length):0.00}");
                Assert.That(hinge, Is.LessThan(0.6f));
            }
        }

        [Test]
        public void TheThud_ComesWhenTheLeafIsShut()
        {
            var close = RuntimeAudioSynth.RenderDoor(DoorSound.Close, 5u);
            int loudest = System.Array.IndexOf(close, close.OrderByDescending(Mathf.Abs).First());
            Assert.That(loudest / (float)RuntimeAudioSynth.Rate, Is.EqualTo(RuntimeAudioSynth.DoorSwing).Within(0.05f));
        }

        [Test]
        public void WhatTheEarHears_IsCleaned_AndGoesOverAsAWave()
        {
            Assert.That(SpeechRecognizer.Clean("\r\n [BLANK_AUDIO] I pay for\n three nights. (wind) *music*"), Is.EqualTo("I pay for three nights."));
            Assert.That(SpeechRecognizer.Clean(" (birds chirping) "), Is.Empty);
            var wave = SpeechRecognizer.Wave(new[] { 0f, 0.1f, -0.1f });
            Assert.That(wave.Length, Is.EqualTo(44 + 6));
            Assert.That(System.BitConverter.ToInt32(wave, 24), Is.EqualTo(SpeechRecognizer.Rate));
            Assert.That(System.BitConverter.ToInt16(wave, 46), Is.EqualTo(29490).Within(2), "a quiet voice is made as loud as a loud one");
        }
    }
}
#endif
