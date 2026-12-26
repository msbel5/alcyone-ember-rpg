using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    public enum DoorSound { Knock, Open, Close, Pick, Hold, Break }

    /// <summary>
    /// A wooden door, worked out here and taken from nowhere. Three things make its sounds: a panel that is struck and dies
    /// away within a tenth of a second, the iron of the latch, and a hinge that sticks and slips. The slips come at uneven
    /// intervals and ring through nothing that keeps a tone, so it never sounds like a string.
    /// </summary>
    public static partial class RuntimeAudioSynth
    {
        /// <summary>The leaf takes that long from shut to open. The sounds are made to go with it.</summary>
        public const float DoorSwing = 0.38f;

        // How a panel of planks and a piece of iron sound when they are struck: each of these dies away on its own.
        private static readonly float[] Panel = { 1f, 1.57f, 2.31f, 3.04f, 4.4f, 6.1f, 8.3f }, Latch = { 1f, 1.62f, 2.41f, 3.37f };

        /// <param name="force">1 as a hand does it, more for somebody who throws it.</param>
        public static float[] RenderDoor(DoorSound sound, uint seed, float force = 1f)
        {
            var rng = Rng(seed);
            float seconds = sound == DoorSound.Break ? 1.15f : sound == DoorSound.Knock ? 0.75f : sound == DoorSound.Hold ? 0.7f : sound == DoorSound.Pick ? 0.45f : 0.8f;
            var data = new float[(int)(seconds * Rate)];
            switch (sound)
            {
                case DoorSound.Knock: // knuckles: small and quick, three of them and never quite alike
                    float at = 0.01f;
                    for (int i = 0; i < 3; i++, at += 0.17f + rng() * 0.05f) Strike(data, at, 175f, 0.75f + rng() * 0.25f, Panel, 0.03f, 1500f, rng);
                    break;
                case DoorSound.Open:
                    Strike(data, 0.005f, 1240f, 0.34f, Latch, 0.011f, 5200f, rng);
                    Strike(data, 0.045f, 990f, 0.24f, Latch, 0.013f, 4200f, rng);
                    Rub(data, 0.06f, 0.06f + DoorSwing, 0.5f * force, rng);
                    Strike(data, 0.07f + DoorSwing, 120f, 0.16f * force, Panel, 0.05f, 700f, rng);
                    break;
                case DoorSound.Close:
                    Rub(data, 0f, DoorSwing - 0.03f, 0.32f * force, rng);
                    Strike(data, DoorSwing - 0.01f, 96f, 1f * force, Panel, 0.075f, 900f, rng);
                    Strike(data, DoorSwing + 0.012f, 1130f, 0.42f, Latch, 0.014f, 4600f, rng);
                    Strike(data, DoorSwing + 0.11f, 104f, 0.14f * force, Panel, 0.05f, 700f, rng);
                    break;
                case DoorSound.Pick:
                    for (int i = 0; i < 6; i++) Strike(data, 0.01f + i * 0.055f + rng() * 0.03f, 1900f + rng() * 900f, 0.2f + rng() * 0.3f, Latch, 0.006f, 6500f, rng);
                    break;
                case DoorSound.Hold: // a shoulder against it, and the bolt jumps in its staple
                    Strike(data, 0.01f, 84f, 1f, Panel, 0.09f, 800f, rng);
                    for (int i = 0; i < 4; i++) Strike(data, 0.035f + i * 0.045f + rng() * 0.012f, 920f + rng() * 240f, 0.38f - i * 0.07f, Latch, 0.016f, 4200f, rng);
                    Strike(data, 0.2f, 92f, 0.3f, Panel, 0.07f, 700f, rng);
                    break;
                case DoorSound.Break:
                    Strike(data, 0.01f, 78f, 1f, Panel, 0.1f, 1000f, rng);
                    for (int i = 0; i < 26; i++) // it splinters, first much and then less
                    {
                        float when = 0.015f + rng() * rng() * 0.42f;
                        Strike(data, when, 520f + rng() * 1100f, (0.25f + rng() * 0.45f) * (1f - when), Panel, 0.007f + rng() * 0.008f, 7000f, rng);
                    }
                    Rub(data, 0.12f, 0.12f + DoorSwing, 0.5f, rng);
                    Strike(data, 0.12f + DoorSwing, 88f, 0.7f, Panel, 0.09f, 900f, rng);
                    for (int i = 0; i < 4; i++) Strike(data, 0.6f + i * 0.09f + rng() * 0.05f, 1500f + rng() * 1400f, 0.22f - i * 0.04f, Latch, 0.018f, 5200f, rng); // what is left of the lock on the floor
                    break;
            }
            Normalize(data, sound == DoorSound.Open ? 0.3f : sound == DoorSound.Pick ? 0.22f : sound == DoorSound.Break ? 0.62f : 0.5f);
            return data;
        }

        // Something is struck: a bang of noise that lasts as long as the blow, and what it sets going.
        private static void Strike(float[] data, float at, float lowest, float loud, float[] body, float dies, float bright, System.Func<float> rng)
        {
            int first = (int)(at * Rate);
            var tones = new (float Turn, float Loud, float Dies)[body.Length];
            for (int i = 0; i < body.Length; i++)
                tones[i] = (2f * Mathf.PI * lowest * body[i] * (0.94f + rng() * 0.12f) / Rate, loud * (0.55f + rng() * 0.45f) / (1f + i * 0.55f), dies / Mathf.Sqrt(body[i]) * (0.8f + rng() * 0.4f));
            var hiss = new Svf();
            hiss.Set(bright, 0.7f);
            int length = Mathf.Min(data.Length - first, (int)(dies * 7f * Rate));
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate, sum = 0f;
                foreach (var tone in tones) sum += tone.Loud * Mathf.Exp(-t / tone.Dies) * Mathf.Sin(tone.Turn * i);
                hiss.Tick((rng() * 2f - 1f) * Mathf.Exp(-t / 0.0035f));
                data[first + i] += (sum * 0.45f + hiss.Lp * loud * 0.9f) * Mathf.Min(1f, i / 12f);
            }
        }

        // Wood on iron while it turns, quickest in the middle of the way.
        private static void Rub(float[] data, float from, float to, float loud, System.Func<float> rng)
        {
            int first = (int)(from * Rate), last = Mathf.Min(data.Length, (int)(to * Rate)), next = first;
            Svf low = new Svf(), high = new Svf();
            low.Set(430f + rng() * 90f, 1.6f);
            high.Set(1050f + rng() * 260f, 1.9f);
            float slip = 0f;
            for (int i = first; i < last; i++)
            {
                float way = (i - first) / (float)(last - first), quick = Mathf.Sin(way * Mathf.PI);
                if (i >= next)
                {
                    slip = 0.35f + rng() * 0.65f;
                    next = i + (int)(Rate / (28f + 66f * quick) * (0.45f + rng() * 1.1f)); // never twice after the same time
                }
                float noise = rng() * 2f - 1f;
                low.Tick(noise * slip);
                high.Tick(noise * slip);
                slip *= 0.9955f;
                data[i] += (low.Bp * 0.8f + high.Bp * 0.55f + noise * 0.05f) * loud * (0.25f + 0.75f * quick) * Mathf.Min(1f, Mathf.Min(way, 1f - way) * 14f);
            }
        }
    }
}
