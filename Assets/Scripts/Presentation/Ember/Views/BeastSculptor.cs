using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>
    /// Pictures of animals, made here and taken from nowhere. An animal is a handful of rounded limbs. They are melted
    /// together, lit from the upper left and looked at from eight sides, so it turns like a body and still stands beside
    /// the painted people as a flat figure. Pure arithmetic: it may run on any thread.
    /// </summary>
    public static partial class BeastSculptor
    {
        public const int Sides = 8, Poses = 2;
        private const float LookDown = 0.14f; // the player's eye is higher than any of them

        private readonly struct Limb
        {
            public Limb(float ax, float ay, float az, float bx, float by, float bz, float ra, float rb, int colour, float swing = 0f)
            {
                A = new Vector3(ax, ay, az);
                B = new Vector3(bx, by, bz);
                Ra = ra;
                Rb = rb;
                Colour = colour;
                Swing = swing;
            }

            public readonly Vector3 A, B;
            public readonly float Ra, Rb;
            public readonly int Colour;
            /// <summary>How far the lower end goes forward with each step, in metres.</summary>
            public readonly float Swing;
        }

        private sealed class Beast
        {
            public Limb[] Limbs;
            public Color[] Colours; // back, belly, then whatever the limbs name
            public float Width, Height, Melt, Grain;
            /// <summary>So much of its picture lies below the ground it stands on, for the feet that are nearer than its middle.</summary>
            public float Foot = 0.03f;
            public int PixelsPerMetre;
            /// <summary>What each limb is on the body of triangles: Back, Neck and Leg, with the Shin of a leg that has a knee, melt
            /// into one skin. What is written small is a tube of its own, a tail or something on the head.</summary>
            public string Parts;
            /// <summary>How fine the net of that skin is beside the goat's.</summary>
            public float Fine = 1f;
            /// <summary>The colour of its hooves, or none. And the last of its colours that a coat of its own changes.</summary>
            public int Hoof = -1, Dyed = 1;
            /// <summary>One sees through it a little, and through its hem more.</summary>
            public bool Veil;
        }

        // Metres: x to the front, y up, z to its left. Each pair of legs swings against the other.
        private static readonly Dictionary<string, Beast> Beasts = new Dictionary<string, Beast>
        {
            ["rat"] = new Beast
            {
                Width = 0.5f, Height = 0.16f, Melt = 0.012f, Grain = 90f, PixelsPerMetre = 330, Parts = "BNeeyyttLLLL", Fine = 0.17f,
                Colours = new[] { Rgb(0x5B5048), Rgb(0x9A8A7A), Rgb(0xB88C82), Rgb(0x14100E) },
                Limbs = new[]
                {
                    new Limb(-0.075f, 0.05f, 0f, 0.05f, 0.047f, 0f, 0.042f, 0.03f, 0), new Limb(0.05f, 0.05f, 0f, 0.115f, 0.038f, 0f, 0.028f, 0.011f, 0),
                    new Limb(0.06f, 0.078f, 0.02f, 0.062f, 0.086f, 0.022f, 0.012f, 0.01f, 2), new Limb(0.06f, 0.078f, -0.02f, 0.062f, 0.086f, -0.022f, 0.012f, 0.01f, 2),
                    new Limb(0.088f, 0.055f, 0.016f, 0.09f, 0.055f, 0.017f, 0.005f, 0.005f, 3), new Limb(0.088f, 0.055f, -0.016f, 0.09f, 0.055f, -0.017f, 0.005f, 0.005f, 3),
                    new Limb(-0.11f, 0.035f, 0f, -0.17f, 0.012f, 0.02f, 0.008f, 0.005f, 2), new Limb(-0.17f, 0.012f, 0.02f, -0.225f, 0.014f, -0.01f, 0.005f, 0.003f, 2),
                    new Limb(-0.06f, 0.03f, 0.028f, -0.045f, 0.006f, 0.034f, 0.014f, 0.007f, 2, 0.02f), new Limb(-0.06f, 0.03f, -0.028f, -0.045f, 0.006f, -0.034f, 0.014f, 0.007f, 2, -0.02f),
                    new Limb(0.03f, 0.03f, 0.02f, 0.04f, 0.006f, 0.024f, 0.01f, 0.006f, 2, -0.02f), new Limb(0.03f, 0.03f, -0.02f, 0.04f, 0.006f, -0.024f, 0.01f, 0.006f, 2, 0.02f),
                },
            },
            ["cat"] = new Beast
            {
                Width = 0.84f, Height = 0.52f, Melt = 0.03f, Grain = 46f, PixelsPerMetre = 220, Fine = 0.42f, Dyed = 2, Parts = "BBBNNNeeyymttLLLL",
                Colours = new[] { Rgb(0x8C6A42), Rgb(0xD9C6A4), Rgb(0x5A4028), Rgb(0xA9B84C), Rgb(0xC98C80) },
                Limbs = new[]
                {
                    new Limb(-0.17f, 0.215f, 0f, 0.13f, 0.225f, 0f, 0.072f, 0.066f, 0),
                    new Limb(-0.155f, 0.2f, 0.03f, -0.125f, 0.135f, 0.045f, 0.056f, 0.034f, 0), new Limb(-0.155f, 0.2f, -0.03f, -0.125f, 0.135f, -0.045f, 0.056f, 0.034f, 0),
                    new Limb(0.13f, 0.24f, 0f, 0.2f, 0.3f, 0f, 0.055f, 0.05f, 0), new Limb(0.225f, 0.325f, 0f, 0.245f, 0.32f, 0f, 0.062f, 0.055f, 0), new Limb(0.283f, 0.303f, 0f, 0.3f, 0.299f, 0f, 0.028f, 0.021f, 1),
                    new Limb(0.205f, 0.37f, 0.036f, 0.199f, 0.418f, 0.047f, 0.024f, 0.006f, 2), new Limb(0.205f, 0.37f, -0.036f, 0.199f, 0.418f, -0.047f, 0.024f, 0.006f, 2),
                    new Limb(0.286f, 0.337f, 0.029f, 0.288f, 0.337f, 0.03f, 0.0105f, 0.0105f, 3), new Limb(0.286f, 0.337f, -0.029f, 0.288f, 0.337f, -0.03f, 0.0105f, 0.0105f, 3),
                    new Limb(0.322f, 0.305f, 0f, 0.324f, 0.305f, 0f, 0.008f, 0.008f, 4),
                    new Limb(-0.225f, 0.24f, 0f, -0.32f, 0.3f, 0.01f, 0.026f, 0.022f, 0), new Limb(-0.32f, 0.3f, 0.01f, -0.36f, 0.42f, 0.02f, 0.022f, 0.014f, 2),
                    new Limb(-0.15f, 0.19f, 0.045f, -0.16f, 0.015f, 0.05f, 0.032f, 0.019f, 0, 0.055f), new Limb(-0.15f, 0.19f, -0.045f, -0.16f, 0.015f, -0.05f, 0.032f, 0.019f, 0, -0.055f),
                    new Limb(0.11f, 0.19f, 0.04f, 0.115f, 0.015f, 0.042f, 0.027f, 0.018f, 0, -0.055f), new Limb(0.11f, 0.19f, -0.04f, 0.115f, 0.015f, -0.042f, 0.027f, 0.018f, 0, 0.055f),
                },
            },
            ["goat"] = new Beast
            {
                Width = 1.6f, Height = 1.42f, Melt = 0.07f, Grain = 24f, PixelsPerMetre = 120, Parts = "BBNNeehhhhyybtLLLL", Hoof = 4,
                Colours = new[] { Rgb(0xCFC3AC), Rgb(0xEDE5D4), Rgb(0x6B5136), Rgb(0x1A1512), Rgb(0x8C7A5E) },
                Limbs = new[]
                {
                    new Limb(-0.34f, 0.66f, 0f, 0.27f, 0.68f, 0f, 0.2f, 0.19f, 0), new Limb(-0.05f, 0.56f, 0f, 0.1f, 0.56f, 0f, 0.17f, 0.16f, 0),
                    new Limb(0.3f, 0.76f, 0f, 0.47f, 1.0f, 0f, 0.115f, 0.08f, 0), new Limb(0.49f, 1.03f, 0f, 0.67f, 0.95f, 0f, 0.088f, 0.05f, 0),
                    new Limb(0.46f, 1.06f, 0.08f, 0.4f, 1.02f, 0.19f, 0.03f, 0.018f, 2), new Limb(0.46f, 1.06f, -0.08f, 0.4f, 1.02f, -0.19f, 0.03f, 0.018f, 2),
                    new Limb(0.48f, 1.1f, 0.035f, 0.42f, 1.24f, 0.05f, 0.026f, 0.018f, 4), new Limb(0.42f, 1.24f, 0.05f, 0.3f, 1.28f, 0.07f, 0.018f, 0.007f, 4),
                    new Limb(0.48f, 1.1f, -0.035f, 0.42f, 1.24f, -0.05f, 0.026f, 0.018f, 4), new Limb(0.42f, 1.24f, -0.05f, 0.3f, 1.28f, -0.07f, 0.018f, 0.007f, 4),
                    new Limb(0.57f, 1.03f, 0.066f, 0.573f, 1.03f, 0.068f, 0.016f, 0.016f, 3), new Limb(0.57f, 1.03f, -0.066f, 0.573f, 1.03f, -0.068f, 0.016f, 0.016f, 3),
                    new Limb(0.62f, 0.88f, 0f, 0.6f, 0.76f, 0f, 0.03f, 0.008f, 1), new Limb(-0.5f, 0.76f, 0f, -0.58f, 0.88f, 0f, 0.04f, 0.02f, 1),
                    new Limb(-0.33f, 0.56f, 0.1f, -0.35f, 0.03f, 0.11f, 0.075f, 0.032f, 0, 0.12f), new Limb(-0.33f, 0.56f, -0.1f, -0.35f, 0.03f, -0.11f, 0.075f, 0.032f, 0, -0.12f),
                    new Limb(0.25f, 0.56f, 0.09f, 0.26f, 0.03f, 0.1f, 0.062f, 0.03f, 0, -0.12f), new Limb(0.25f, 0.56f, -0.09f, 0.26f, 0.03f, -0.1f, 0.062f, 0.03f, 0, 0.12f),
                },
            },
            ["deer"] = new Beast
            {
                Width = 2.1f, Height = 2.12f, Melt = 0.08f, Grain = 20f, PixelsPerMetre = 100, Parts = "BBNNeehhhhhhyymtLLLLBB", Fine = 1.05f, Hoof = 3,
                Colours = new[] { Rgb(0x8A5E38), Rgb(0xD8C3A0), Rgb(0x5C3E26), Rgb(0x15100D), Rgb(0xA08A66) },
                Limbs = new[]
                {
                    new Limb(-0.45f, 0.95f, 0f, 0.38f, 0.98f, 0f, 0.21f, 0.2f, 0), new Limb(-0.1f, 0.86f, 0f, 0.15f, 0.87f, 0f, 0.17f, 0.17f, 1),
                    new Limb(0.42f, 1.06f, 0f, 0.62f, 1.42f, 0f, 0.13f, 0.08f, 0), new Limb(0.64f, 1.46f, 0f, 0.86f, 1.38f, 0f, 0.09f, 0.045f, 0),
                    new Limb(0.6f, 1.5f, 0.08f, 0.53f, 1.57f, 0.2f, 0.035f, 0.015f, 2), new Limb(0.6f, 1.5f, -0.08f, 0.53f, 1.57f, -0.2f, 0.035f, 0.015f, 2),
                    new Limb(0.62f, 1.54f, 0.04f, 0.55f, 1.74f, 0.13f, 0.02f, 0.016f, 4), new Limb(0.55f, 1.74f, 0.13f, 0.62f, 1.92f, 0.17f, 0.016f, 0.006f, 4), new Limb(0.56f, 1.72f, 0.13f, 0.72f, 1.76f, 0.16f, 0.013f, 0.005f, 4),
                    new Limb(0.62f, 1.54f, -0.04f, 0.55f, 1.74f, -0.13f, 0.02f, 0.016f, 4), new Limb(0.55f, 1.74f, -0.13f, 0.62f, 1.92f, -0.17f, 0.016f, 0.006f, 4), new Limb(0.56f, 1.72f, -0.13f, 0.72f, 1.76f, -0.16f, 0.013f, 0.005f, 4),
                    new Limb(0.72f, 1.46f, 0.07f, 0.723f, 1.46f, 0.072f, 0.018f, 0.018f, 3), new Limb(0.72f, 1.46f, -0.07f, 0.723f, 1.46f, -0.072f, 0.018f, 0.018f, 3), new Limb(0.9f, 1.37f, 0f, 0.905f, 1.37f, 0f, 0.02f, 0.02f, 3),
                    new Limb(-0.64f, 1.02f, 0f, -0.7f, 0.92f, 0f, 0.05f, 0.03f, 1),
                    new Limb(-0.43f, 0.82f, 0.1f, -0.46f, 0.03f, 0.11f, 0.09f, 0.028f, 0, 0.17f), new Limb(-0.43f, 0.82f, -0.1f, -0.46f, 0.03f, -0.11f, 0.09f, 0.028f, 0, -0.17f),
                    new Limb(0.35f, 0.82f, 0.09f, 0.36f, 0.03f, 0.1f, 0.07f, 0.026f, 0, -0.17f), new Limb(0.35f, 0.82f, -0.09f, 0.36f, 0.03f, -0.1f, 0.07f, 0.026f, 0, 0.17f),
                    new Limb(-0.44f, 0.92f, 0.07f, -0.41f, 0.68f, 0.1f, 0.14f, 0.07f, 0), new Limb(-0.44f, 0.92f, -0.07f, -0.41f, 0.68f, -0.1f, 0.14f, 0.07f, 0),
                },
            },
            ["wolf"] = new Beast
            {
                Width = 2.06f, Height = 1.26f, Melt = 0.07f, Grain = 22f, PixelsPerMetre = 120, Fine = 0.95f, Parts = "BBBBBBBNNNNiiiiiiimyyeettLLLL",
                Colours = new[] { Rgb(0x565A60), Rgb(0x9C9A94), Rgb(0x2C2E33), Rgb(0xE0A028), Rgb(0xE8E2D4), Rgb(0x8C3A34) },
                Limbs = new[]
                {
                    new Limb(-0.42f, 0.62f, 0f, 0.32f, 0.66f, 0f, 0.15f, 0.19f, 0), new Limb(-0.1f, 0.55f, 0f, 0.3f, 0.55f, 0f, 0.12f, 0.15f, 1), new Limb(-0.25f, 0.76f, 0f, 0.4f, 0.87f, 0f, 0.06f, 0.095f, 2),
                    new Limb(-0.41f, 0.6f, 0.07f, -0.35f, 0.42f, 0.1f, 0.12f, 0.075f, 0), new Limb(-0.41f, 0.6f, -0.07f, -0.35f, 0.42f, -0.1f, 0.12f, 0.075f, 0),
                    new Limb(0.3f, 0.62f, 0.08f, 0.31f, 0.42f, 0.1f, 0.115f, 0.07f, 0), new Limb(0.3f, 0.62f, -0.08f, 0.31f, 0.42f, -0.1f, 0.115f, 0.07f, 0),
                    new Limb(0.36f, 0.7f, 0f, 0.54f, 0.85f, 0f, 0.165f, 0.13f, 0), new Limb(0.58f, 0.88f, 0f, 0.66f, 0.875f, 0f, 0.112f, 0.096f, 0), new Limb(0.7f, 0.855f, 0f, 0.885f, 0.815f, 0f, 0.06f, 0.042f, 0), new Limb(0.67f, 0.775f, 0f, 0.83f, 0.722f, 0f, 0.036f, 0.026f, 1),
                    new Limb(0.855f, 0.785f, 0.03f, 0.85f, 0.735f, 0.03f, 0.011f, 0.004f, 4), new Limb(0.855f, 0.785f, -0.03f, 0.85f, 0.735f, -0.03f, 0.011f, 0.004f, 4),
                    new Limb(0.8f, 0.79f, 0.036f, 0.8f, 0.762f, 0.037f, 0.008f, 0.004f, 4), new Limb(0.8f, 0.79f, -0.036f, 0.8f, 0.762f, -0.037f, 0.008f, 0.004f, 4),
                    new Limb(0.815f, 0.74f, 0.018f, 0.817f, 0.778f, 0.02f, 0.009f, 0.003f, 4), new Limb(0.815f, 0.74f, -0.018f, 0.817f, 0.778f, -0.02f, 0.009f, 0.003f, 4),
                    new Limb(0.7f, 0.785f, 0f, 0.8f, 0.757f, 0f, 0.02f, 0.016f, 5), new Limb(0.922f, 0.828f, 0f, 0.927f, 0.828f, 0f, 0.022f, 0.022f, 2),
                    new Limb(0.735f, 0.915f, 0.068f, 0.738f, 0.915f, 0.07f, 0.017f, 0.017f, 3), new Limb(0.735f, 0.915f, -0.068f, 0.738f, 0.915f, -0.07f, 0.017f, 0.017f, 3),
                    new Limb(0.57f, 0.97f, 0.07f, 0.535f, 1.12f, 0.09f, 0.047f, 0.011f, 2), new Limb(0.57f, 0.97f, -0.07f, 0.535f, 1.12f, -0.09f, 0.047f, 0.011f, 2),
                    new Limb(-0.55f, 0.64f, 0f, -0.8f, 0.46f, 0.01f, 0.055f, 0.072f, 0), new Limb(-0.8f, 0.46f, 0.01f, -0.96f, 0.33f, 0.02f, 0.07f, 0.018f, 2),
                    new Limb(-0.4f, 0.5f, 0.1f, -0.44f, 0.035f, 0.11f, 0.072f, 0.038f, 0, 0.17f), new Limb(-0.4f, 0.5f, -0.1f, -0.44f, 0.035f, -0.11f, 0.072f, 0.038f, 0, -0.17f),
                    new Limb(0.3f, 0.5f, 0.1f, 0.31f, 0.035f, 0.11f, 0.062f, 0.038f, 0, -0.17f), new Limb(0.3f, 0.5f, -0.1f, 0.31f, 0.035f, -0.11f, 0.062f, 0.038f, 0, 0.17f),
                },
            },
            ["spider"] = new Beast
            {
                Width = 2f, Height = 0.98f, Foot = 0.16f, Melt = 0.05f, Grain = 34f, PixelsPerMetre = 130, Fine = 0.78f, Parts = "BBBBNNNNiippppyyyyyyyytLLLLLLLLSSSSSSSS",
                Colours = new[] { Rgb(0x3B2E27), Rgb(0x55443A), Rgb(0x1E1714), Rgb(0xD8481E), Rgb(0x7A1F12), Rgb(0x8A4A24) },
                Limbs = new[]
                {
                    new Limb(-0.5f, 0.43f, 0f, -0.42f, 0.44f, 0f, 0.1f, 0.16f, 0), new Limb(-0.4f, 0.45f, 0f, -0.24f, 0.42f, 0f, 0.2f, 0.17f, 0), new Limb(-0.42f, 0.62f, 0f, -0.3f, 0.6f, 0f, 0.05f, 0.05f, 5), new Limb(-0.12f, 0.35f, 0f, -0.06f, 0.35f, 0f, 0.05f, 0.06f, 2),
                    new Limb(0f, 0.36f, 0f, 0.12f, 0.35f, 0f, 0.12f, 0.1f, 0), new Limb(0.18f, 0.36f, 0f, 0.22f, 0.345f, 0f, 0.072f, 0.055f, 0),
                    new Limb(0.21f, 0.31f, 0.034f, 0.25f, 0.23f, 0.04f, 0.038f, 0.028f, 2), new Limb(0.21f, 0.31f, -0.034f, 0.25f, 0.23f, -0.04f, 0.038f, 0.028f, 2),
                    new Limb(0.25f, 0.215f, 0.04f, 0.225f, 0.13f, 0.024f, 0.014f, 0.003f, 4), new Limb(0.25f, 0.215f, -0.04f, 0.225f, 0.13f, -0.024f, 0.014f, 0.003f, 4),
                    new Limb(0.17f, 0.31f, 0.075f, 0.3f, 0.35f, 0.12f, 0.022f, 0.018f, 5), new Limb(0.17f, 0.31f, -0.075f, 0.3f, 0.35f, -0.12f, 0.022f, 0.018f, 5),
                    new Limb(0.3f, 0.35f, 0.12f, 0.36f, 0.21f, 0.1f, 0.018f, 0.009f, 2), new Limb(0.3f, 0.35f, -0.12f, 0.36f, 0.21f, -0.1f, 0.018f, 0.009f, 2),
                    new Limb(0.272f, 0.375f, 0.022f, 0.273f, 0.375f, 0.023f, 0.017f, 0.017f, 3), new Limb(0.272f, 0.375f, -0.022f, 0.273f, 0.375f, -0.023f, 0.017f, 0.017f, 3),
                    new Limb(0.255f, 0.398f, 0.05f, 0.256f, 0.398f, 0.051f, 0.012f, 0.012f, 3), new Limb(0.255f, 0.398f, -0.05f, 0.256f, 0.398f, -0.051f, 0.012f, 0.012f, 3),
                    new Limb(0.232f, 0.412f, 0.026f, 0.233f, 0.412f, 0.026f, 0.01f, 0.01f, 3), new Limb(0.232f, 0.412f, -0.026f, 0.233f, 0.412f, -0.026f, 0.01f, 0.01f, 3),
                    new Limb(0.215f, 0.4f, 0.07f, 0.216f, 0.4f, 0.071f, 0.009f, 0.009f, 3), new Limb(0.215f, 0.4f, -0.07f, 0.216f, 0.4f, -0.071f, 0.009f, 0.009f, 3),
                    new Limb(-0.6f, 0.42f, 0f, -0.64f, 0.4f, 0f, 0.03f, 0.012f, 2),
                    new Limb(-0.018f, 0.33f, 0.047f, -0.335f, 0.56f, 0.216f, 0.042f, 0.03f, 0), new Limb(-0.018f, 0.33f, -0.047f, -0.335f, 0.56f, -0.216f, 0.042f, 0.03f, 0),
                    new Limb(0.033f, 0.33f, 0.093f, -0.062f, 0.6f, 0.327f, 0.042f, 0.03f, 0), new Limb(0.033f, 0.33f, -0.093f, -0.062f, 0.6f, -0.327f, 0.042f, 0.03f, 0),
                    new Limb(0.104f, 0.33f, 0.094f, 0.196f, 0.62f, 0.347f, 0.042f, 0.03f, 0), new Limb(0.104f, 0.33f, -0.094f, 0.196f, 0.62f, -0.347f, 0.042f, 0.03f, 0),
                    new Limb(0.154f, 0.33f, 0.054f, 0.441f, 0.6f, 0.241f, 0.042f, 0.03f, 0), new Limb(0.154f, 0.33f, -0.054f, 0.441f, 0.6f, -0.241f, 0.042f, 0.03f, 0),
                    new Limb(-0.335f, 0.56f, 0.216f, -0.721f, 0.015f, 0.421f, 0.033f, 0.017f, 2, 0.05f), new Limb(-0.335f, 0.56f, -0.216f, -0.721f, 0.015f, -0.421f, 0.033f, 0.017f, 2, -0.05f),
                    new Limb(-0.062f, 0.6f, 0.327f, -0.188f, 0.015f, 0.638f, 0.033f, 0.017f, 2, -0.05f), new Limb(-0.062f, 0.6f, -0.327f, -0.188f, 0.015f, -0.638f, 0.033f, 0.017f, 2, 0.05f),
                    new Limb(0.196f, 0.62f, 0.347f, 0.316f, 0.015f, 0.677f, 0.033f, 0.017f, 2, 0.05f), new Limb(0.196f, 0.62f, -0.347f, 0.316f, 0.015f, -0.677f, 0.033f, 0.017f, 2, -0.05f),
                    new Limb(0.441f, 0.6f, 0.241f, 0.795f, 0.015f, 0.471f, 0.033f, 0.017f, 2, -0.05f), new Limb(0.441f, 0.6f, -0.241f, 0.795f, 0.015f, -0.471f, 0.033f, 0.017f, 2, 0.05f),
                },
            },
            ["ghost"] = new Beast
            {
                Width = 1.7f, Height = 2.1f, Melt = 0.1f, Grain = 9f, PixelsPerMetre = 90, Fine = 1.25f, Veil = true, Parts = "BBBBBBBBBBNNNvyyaaaaaaaatLLLLLL",
                Colours = new[] { Rgb(0xB9C6CC), Rgb(0x7F929C), Rgb(0x6E818C), Rgb(0x9FF2FF), Rgb(0x07090C), Rgb(0xD6D9CF) },
                Limbs = new[]
                {
                    new Limb(0f, 1.46f, 0.15f, 0f, 1.46f, -0.15f, 0.13f, 0.13f, 0), new Limb(0f, 1.42f, 0f, -0.03f, 1.05f, 0f, 0.19f, 0.19f, 0), new Limb(-0.03f, 1.05f, 0f, -0.1f, 0.62f, 0f, 0.2f, 0.25f, 0), new Limb(-0.1f, 0.62f, 0f, -0.16f, 0.42f, 0f, 0.26f, 0.24f, 1),
                    new Limb(0.03f, 1.44f, 0.22f, 0.17f, 1.2f, 0.3f, 0.09f, 0.08f, 0), new Limb(0.03f, 1.44f, -0.22f, 0.17f, 1.2f, -0.3f, 0.09f, 0.08f, 0),
                    new Limb(0.17f, 1.2f, 0.3f, 0.4f, 1.24f, 0.22f, 0.08f, 0.095f, 0), new Limb(0.17f, 1.2f, -0.3f, 0.4f, 1.24f, -0.22f, 0.08f, 0.095f, 0),
                    new Limb(0.38f, 1.2f, 0.23f, 0.36f, 1f, 0.25f, 0.085f, 0.025f, 2), new Limb(0.38f, 1.2f, -0.23f, 0.36f, 1f, -0.25f, 0.085f, 0.025f, 2),
                    new Limb(-0.03f, 1.72f, 0f, 0.02f, 1.79f, 0f, 0.165f, 0.15f, 0), new Limb(-0.09f, 1.82f, 0f, -0.24f, 1.76f, 0f, 0.1f, 0.03f, 0), new Limb(0.02f, 1.6f, 0f, 0.03f, 1.55f, 0f, 0.14f, 0.13f, 2),
                    new Limb(0.105f, 1.715f, 0f, 0.11f, 1.69f, 0f, 0.1f, 0.085f, 4),
                    new Limb(0.2f, 1.735f, 0.042f, 0.201f, 1.735f, 0.043f, 0.017f, 0.017f, 3), new Limb(0.2f, 1.735f, -0.042f, 0.201f, 1.735f, -0.043f, 0.017f, 0.017f, 3),
                    new Limb(0.42f, 1.24f, 0.215f, 0.52f, 1.255f, 0.19f, 0.036f, 0.03f, 5), new Limb(0.42f, 1.24f, -0.215f, 0.52f, 1.255f, -0.19f, 0.036f, 0.03f, 5),
                    new Limb(0.52f, 1.27f, 0.2f, 0.65f, 1.24f, 0.185f, 0.012f, 0.005f, 5), new Limb(0.52f, 1.27f, -0.2f, 0.65f, 1.24f, -0.185f, 0.012f, 0.005f, 5),
                    new Limb(0.52f, 1.255f, 0.185f, 0.66f, 1.22f, 0.16f, 0.012f, 0.005f, 5), new Limb(0.52f, 1.255f, -0.185f, 0.66f, 1.22f, -0.16f, 0.012f, 0.005f, 5),
                    new Limb(0.51f, 1.24f, 0.165f, 0.62f, 1.195f, 0.14f, 0.011f, 0.005f, 5), new Limb(0.51f, 1.24f, -0.165f, 0.62f, 1.195f, -0.14f, 0.011f, 0.005f, 5),
                    new Limb(-0.04f, 1.2f, 0f, -0.05f, 1.15f, 0f, 0.02f, 0.02f, 2), // within the shroud, where a tail would turn
                    new Limb(-0.22f, 0.5f, 0.14f, -0.36f, 0.06f, 0.2f, 0.13f, 0.012f, 1), new Limb(-0.22f, 0.5f, -0.14f, -0.36f, 0.06f, -0.2f, 0.13f, 0.012f, 1),
                    new Limb(0.04f, 0.5f, 0.13f, 0.1f, 0.08f, 0.18f, 0.125f, 0.012f, 1), new Limb(0.04f, 0.5f, -0.13f, 0.1f, 0.08f, -0.18f, 0.125f, 0.012f, 1),
                    new Limb(-0.32f, 0.5f, 0f, -0.52f, 0.1f, 0.03f, 0.12f, 0.01f, 1), new Limb(0.1f, 0.52f, 0f, 0.16f, 0.14f, -0.02f, 0.12f, 0.012f, 1),
                },
            },
        };

        public static bool Knows(string kind) => kind != null && Beasts.ContainsKey(kind);
        public static int PixelsPerMetre(string kind) => Beasts[kind].PixelsPerMetre;
        /// <summary>How high its highest limb reaches, in metres.</summary>
        public static float TallOf(string kind) => Beasts[kind].Limbs.Max(limb => Mathf.Max(limb.A.y + limb.Ra, limb.B.y + limb.Rb));
        public static float FootOf(string kind) => Beasts[kind].Foot;
        public static Color EyesOf(string kind) => Beasts[kind].Colours[3];

        /// <param name="side">Where one stands: 0 before its nose, 2 at its left flank, 4 behind it.</param>
        /// <param name="pose">0 and 1 are the two halves of a stride.</param>
        /// <param name="coat">0 as all of its kind, anything else a coat of its own.</param>
        public static Color32[] Look(string kind, int side, int pose, out int width, out int height, int coat = 0)
        {
            var beast = Beasts[kind];
            width = Mathf.CeilToInt(beast.Width * beast.PixelsPerMetre);
            height = Mathf.CeilToInt(beast.Height * beast.PixelsPerMetre);
            var limbs = new Limb[beast.Limbs.Length];
            for (int i = 0; i < limbs.Length; i++)
            {
                var limb = beast.Limbs[i];
                float step = limb.Swing * (pose == 0 ? 1f : -1f);
                limbs[i] = new Limb(limb.A.x, limb.A.y, limb.A.z, limb.B.x + step, limb.B.y + Mathf.Abs(limb.Swing) * 0.12f * (step > 0f ? 1f : 0f), limb.B.z, limb.Ra, limb.Rb, limb.Colour);
            }

            float angle = side * Mathf.PI * 2f / Sides;
            var forward = new Vector3(-Mathf.Cos(angle), -LookDown, -Mathf.Sin(angle)).normalized;
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var up = Vector3.Cross(forward, right);
            var light = (up * 0.8f - right * 0.45f - forward * 0.55f).normalized;
            var picture = new Color32[width * height];
            float pixel = 1f / beast.PixelsPerMetre, foot = beast.Height * beast.Foot;
            const float eyeOff = 3f;
            var near = new Limb[limbs.Length];
            var all = Color.clear;
            int solid = 0;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    float acrossAt = (x + 0.5f - width / 2f) * pixel, upAt = (y + 0.5f) * pixel - foot;
                    // Only the limbs this very ray comes near to are asked, and only from where the first of them begins.
                    int count = 0;
                    float along = float.MaxValue, end = 0f;
                    foreach (var limb in limbs)
                    {
                        float ax = Vector3.Dot(limb.A, right) - acrossAt, ay = Vector3.Dot(limb.A, up) - upAt, bx = Vector3.Dot(limb.B, right) - acrossAt, by = Vector3.Dot(limb.B, up) - upAt;
                        float dx = bx - ax, dy = by - ay, share = Mathf.Clamp01(-(ax * dx + ay * dy) / (dx * dx + dy * dy + 1e-9f));
                        float reach = Mathf.Max(limb.Ra, limb.Rb) + beast.Melt + pixel;
                        if ((ax + dx * share) * (ax + dx * share) + (ay + dy * share) * (ay + dy * share) > reach * reach) continue;
                        near[count++] = limb;
                        float depthA = Vector3.Dot(limb.A, forward) + eyeOff, depthB = Vector3.Dot(limb.B, forward) + eyeOff;
                        along = Mathf.Min(along, Mathf.Min(depthA, depthB) - reach);
                        end = Mathf.Max(end, Mathf.Max(depthA, depthB) + reach);
                    }
                    if (count == 0) continue;
                    var eye = right * acrossAt + up * upAt - forward * eyeOff;
                    float closest = 1f, closestAt = along;
                    bool hit = false;
                    for (int i = 0; i < 96 && along < end && !hit; i++)
                    {
                        float gap = Distance(near, count, beast.Melt, eye + forward * along, out _);
                        if (gap < closest) (closest, closestAt) = (gap, along);
                        hit = gap < pixel * 0.2f;
                        along += gap * 0.92f;
                    }
                    float cover = hit ? 1f : Mathf.Clamp01(1f - closest / pixel); // a body is solid, and a pixel half beside it is half of it
                    if (cover <= 0f) continue;
                    var spot = eye + forward * closestAt;
                    var colour = Shade(beast, near, count, spot, light, forward, coat);
                    picture[y * width + x] = new Color(colour.r, colour.g, colour.b, cover);
                    (all, solid) = (all + colour, solid + 1);
                }
            // Nothing is there, but a smaller or smoothed picture mixes it in at the edge: then it had better be fur than black.
            Color32 around = all / Mathf.Max(1, solid);
            around.a = 0;
            for (int i = 0; i < picture.Length; i++)
                if (picture[i].a == 0) picture[i] = around;
                else if (picture[i].a < 255 && !IsAtTheEdge(picture, width, height, i % width, i / width)) picture[i].a = 255; // a crack no wider than a dot
            if (beast.Veil) for (int i = 0; i < picture.Length; i++) picture[i].a = (byte)(picture[i].a * 0.85f);
            return picture;
        }

        private static bool IsAtTheEdge(Color32[] picture, int width, int height, int x, int y)
        {
            for (int v = y - 2; v <= y + 2; v++)
                for (int u = x - 2; u <= x + 2; u++)
                    if (u < 0 || v < 0 || u >= width || v >= height || picture[v * width + u].a == 0) return true;
            return false;
        }

        private static Color Shade(Beast beast, Limb[] limbs, int count, Vector3 spot, Vector3 light, Vector3 forward, int coat)
        {
            var normal = Slope(limbs, count, beast.Melt, spot, out int nearest);
            float lit = 0.42f + 0.62f * Mathf.Clamp01(Vector3.Dot(normal, light)) + 0.1f * Mathf.Clamp01(normal.y);
            lit *= 1f - 0.35f * Mathf.Pow(1f - Mathf.Clamp01(-Vector3.Dot(normal, forward)), 3f); // the edge turns away
            var colour = Paint(beast, limbs[nearest].Colour, spot, normal, coat) * lit;
            return new Color(Mathf.Clamp01(colour.r), Mathf.Clamp01(colour.g), Mathf.Clamp01(colour.b), 1f);
        }

        // The colour of that spot without any light on it.
        private static Color Paint(Beast beast, int which, Vector3 spot, Vector3 normal, int coat)
        {
            if (which == 3) return beast.Colours[3] * 1.15f;
            // Fur runs along the body, so its grain is long there and short across.
            float fur = Noise(spot.x * beast.Grain * 0.45f, spot.y * beast.Grain * 1.5f, spot.z * beast.Grain * 1.5f) * 0.6f + Noise(spot.x * beast.Grain * 1.1f, spot.y * beast.Grain * 3.4f, spot.z * beast.Grain * 3.4f) * 0.4f;
            var colour = which > (coat != 0 ? beast.Dyed : 1) ? beast.Colours[which] : coat != 0 ? Dye(which, spot, normal, coat)
                : which == 0 ? Color.Lerp(beast.Colours[0], beast.Colours[1], Mathf.Clamp01(-normal.y * 1.4f)) : beast.Colours[1];
            return colour * (0.84f + 0.32f * fur);
        }

        private static Vector3 Slope(Limb[] limbs, int count, float melt, Vector3 spot, out int nearest)
        {
            const float e = 0.004f;
            float here = Distance(limbs, count, melt, spot, out nearest);
            return new Vector3(Distance(limbs, count, melt, spot + new Vector3(e, 0f, 0f), out _) - here,
                Distance(limbs, count, melt, spot + new Vector3(0f, e, 0f), out _) - here, Distance(limbs, count, melt, spot + new Vector3(0f, 0f, e), out _) - here).normalized;
        }

        // To the melted skin of all limbs. The nearest single one gives the colour.
        private static float Distance(Limb[] limbs, int count, float melt, Vector3 spot, out int nearest)
        {
            float skin = 10f, best = 10f;
            nearest = 0;
            for (int i = 0; i < count; i++)
            {
                var limb = limbs[i];
                float bx = limb.B.x - limb.A.x, by = limb.B.y - limb.A.y, bz = limb.B.z - limb.A.z;
                float px = spot.x - limb.A.x, py = spot.y - limb.A.y, pz = spot.z - limb.A.z;
                float share = Mathf.Clamp01((px * bx + py * by + pz * bz) / (bx * bx + by * by + bz * bz));
                px -= bx * share;
                py -= by * share;
                pz -= bz * share;
                float far = (float)Math.Sqrt(px * px + py * py + pz * pz) - (limb.Ra + (limb.Rb - limb.Ra) * share);
                if (far < best) (best, nearest) = (far, i);
                float soft = Mathf.Min(melt, limb.Ra * 1.2f), overlap = Mathf.Max(soft - Mathf.Abs(skin - far), 0f) / soft;
                skin = Mathf.Min(skin, far) - overlap * overlap * soft * 0.25f;
            }
            return skin;
        }

        private static float Noise(float x, float y, float z)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y), iz = Mathf.FloorToInt(z);
            float fx = x - ix, fy = y - iy, fz = z - iz;
            float Corner(int dx, int dy, int dz)
            {
                uint mixed = unchecked((uint)(ix + dx) * 374761393u + (uint)(iy + dy) * 668265263u + (uint)(iz + dz) * 2147483647u);
                mixed = unchecked((mixed ^ mixed >> 13) * 1274126177u);
                return ((mixed ^ mixed >> 16) & 0xFFFF) / 65535f;
            }
            float Along(int dy, int dz) => Mathf.Lerp(Corner(0, dy, dz), Corner(1, dy, dz), fx);
            return Mathf.Lerp(Mathf.Lerp(Along(0, 0), Along(1, 0), fy), Mathf.Lerp(Along(0, 1), Along(1, 1), fy), fz);
        }

        private static Color Rgb(int rgb) => new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
    }
}
