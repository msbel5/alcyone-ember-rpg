using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// CITY-06: the one big thing on the square of a town, in thirteen kinds of two cuts each. Below the height of a head none of
    /// them is wider than the spot the plan keeps for it, and each is as high as a house, so that one sees it from the far side.
    /// </summary>
    public static class RuntimeLandmarks
    {
        private static readonly Color Grey = new Color(0.50f, 0.49f, 0.46f), Pale = new Color(0.78f, 0.74f, 0.64f), Sand = new Color(0.72f, 0.58f, 0.38f), Black = new Color(0.13f, 0.12f, 0.15f),
            Oak = new Color(0.30f, 0.21f, 0.13f), Iron = new Color(0.17f, 0.17f, 0.19f), Bronze = new Color(0.55f, 0.36f, 0.16f), Verdigris = new Color(0.27f, 0.50f, 0.42f), Gold = new Color(0.85f, 0.64f, 0.20f), Bone = new Color(0.83f, 0.79f, 0.68f), Spray = new Color(0.66f, 0.80f, 0.88f);

        public static GameObject Build(Transform root, Landmark kind, int cut, BiomeKind biome, Vector3 at, int turn)
        {
            var stand = new GameObject("Landmark");
            stand.transform.SetParent(root, worldPositionStays: false);
            stand.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, -90f * turn, 0f));
            var work = new Work(stand);
            bool other = cut != 0;
            switch (kind)
            {
                case Landmark.Tree: work.Tree(other, biome); break;
                case Landmark.Cross: work.Cross(other); break;
                case Landmark.Obelisk: work.Obelisk(other); break;
                case Landmark.Brazier: work.Beacon(other); break;
                case Landmark.Anchor: work.Harbour(other); break;
                case Landmark.Statue: work.Statue(other); break;
                case Landmark.Bell: work.Bell(other); break;
                case Landmark.Fountain: work.Fountain(other); break;
                case Landmark.Stones: work.Stones(other); break;
                case Landmark.Maypole: work.Maypole(other); break;
                case Landmark.Arch: work.Arch(other); break;
                case Landmark.Ribs: work.Ribs(other); break;
                case Landmark.Spheres: work.Spheres(other); break;
            }
            work.Done();
            return stand;
        }

        private sealed class Work
        {
            private readonly RuntimeBoxBatch _batch = new RuntimeBoxBatch();
            private readonly GameObject _stand;

            public Work(GameObject stand) => _stand = stand;
            public void Done() => _batch.Build(_stand.transform);

            private static Material Of(Color colour) => RuntimeMaterialPalette.Solid(colour);
            private void Box(string name, float x, float y, float z, float wide, float high, float deep, Color of, bool solid = true) => _batch.Add(name, new Vector3(x, y, z), new Vector3(wide, high, deep), Of(of), solid);
            private void Beam(string name, Vector3 from, Vector3 to, float thick, float thin, Color of, bool solid = false) => _batch.AddBeam(name, from, to, thick, thin, Of(of), solid);
            private void Round(string name, float x, float y, float z, Color of, bool solid, params (float Out, float Up)[] steps) => _batch.AddRound(name, new Vector3(x, y, z), Of(of), 10, solid, steps);
            private void Ball(string name, float x, float y, float z, float wide, float high, Color of) => Round(name, x, y, z, of, false, (0f, -high), (wide * 0.72f, -high * 0.68f), (wide, 0f), (wide * 0.74f, high * 0.66f), (0f, high));
            private void Glow(float x, float y, float z, float wide, float high, Color of) => _batch.AddRound("Flame", new Vector3(x, y, z), RuntimeMaterialPalette.Glow(of), 6, false, (0f, 0f), (wide, high * 0.3f), (wide * 0.6f, high * 0.65f), (0f, high));

            // A bow of so many pieces from one angle to another, counted from the side it leans to, in the plane that looks at the reader.
            private void Bow(string name, Vector3 middle, float wide, float high, float from, float to, int pieces, float thick, float thin, Color of, Vector3 across, Vector3 up)
            {
                Vector3 At(int i)
                {
                    float angle = Mathf.Lerp(from, to, i / (float)pieces) * Mathf.Deg2Rad;
                    return middle + across * (Mathf.Cos(angle) * wide) + up * (Mathf.Sin(angle) * high);
                }
                for (int i = 0; i < pieces; i++) Beam(name, At(i), At(i + 1), Mathf.Lerp(thick, thin, i / (float)pieces), Mathf.Lerp(thick, thin, (i + 1) / (float)pieces), of);
            }

            private void Light(float y, Color of)
            {
                var fire = _stand.AddComponent<Light>();
                fire.type = LightType.Point;
                fire.color = of;
                fire.range = 12f;
                fire.intensity = 2.2f;
                fire.shadows = LightShadows.None;
            }

            public void Tree(bool birch, BiomeKind biome)
            {
                if (!birch)
                {
                    var leaves = biome == BiomeKind.Forest ? new Color(0.20f, 0.33f, 0.16f) : new Color(0.31f, 0.42f, 0.17f);
                    Round("Trunk", 0f, 0f, 0f, Oak, true, (0.62f, 0f), (0.40f, 0.7f), (0.34f, 2.6f), (0.42f, 3.6f), (0f, 3.7f));
                    foreach (var (x, y, z, wide) in new[] { (0f, 5f, 0f, 2.2f), (1.4f, 4.3f, 0.5f, 1.5f), (-1.3f, 4.4f, -0.7f, 1.6f), (-0.5f, 4.2f, 1.4f, 1.3f), (0.6f, 4.5f, -1.4f, 1.4f), (0.2f, 6.3f, 0.2f, 1.5f) }) Ball("Leaves", x, y, z, wide, wide * 0.72f, leaves);
                    Round("RoundBench", 0f, 0f, 0f, Oak, true, (1.1f, 0.36f), (1.1f, 0.46f), (0.6f, 0.46f), (0.6f, 0.36f), (1.1f, 0.36f));
                    return;
                }
                Round("Trunk", 0f, 0f, 0f, Bone, true, (0.24f, 0f), (0.19f, 0.5f), (0.13f, 5f), (0f, 7f));
                for (int i = 0; i < 6; i++) Box("Bark", 0f, 0.7f + i * 0.62f, 0f, 0.36f - i * 0.02f, 0.07f, 0.2f, Black, false);
                foreach (var (x, y, z, wide, high) in new[] { (0f, 4.4f, 0f, 1.25f, 1.5f), (0.45f, 5.7f, 0.2f, 1f, 1.3f), (-0.5f, 5.3f, -0.3f, 0.9f, 1.1f), (0f, 7f, 0f, 0.7f, 1.2f) }) Ball("Leaves", x, y, z, wide, high, new Color(0.80f, 0.62f, 0.16f));
                for (int i = 0; i < 6; i++) Box("RingOfStones", Mathf.Cos(i * 1.047f) * 0.95f, 0.14f, Mathf.Sin(i * 1.047f) * 0.95f, 0.36f, 0.32f, 0.36f, Pale);
            }

            public void Cross(bool shrine)
            {
                if (!shrine)
                {
                    Box("Steps", 0f, 0.15f, 0f, 2.2f, 0.3f, 2.2f, Grey);
                    Box("Steps", 0f, 0.42f, 0f, 1.5f, 0.26f, 1.5f, Grey);
                    Beam("Shaft", new Vector3(0f, 0.5f, 0f), new Vector3(0f, 5.4f, 0f), 0.62f, 0.4f, Grey, true);
                    Box("Arms", 0f, 4.2f, 0f, 2.3f, 0.42f, 0.36f, Grey, false);
                    Bow("Ring", new Vector3(0f, 4.2f, 0f), 0.82f, 0.82f, 0f, 360f, 12, 0.24f, 0.24f, Grey, Vector3.right, Vector3.up);
                    return;
                }
                Box("Post", 0f, 1.6f, 0f, 0.34f, 3.2f, 0.34f, Oak);
                Box("Shrine", 0f, 3.5f, 0.1f, 1.3f, 1.4f, 0.8f, new Color(0.60f, 0.16f, 0.13f), false);
                Box("Niche", 0f, 3.45f, 0.45f, 0.86f, 1f, 0.16f, new Color(0.95f, 0.80f, 0.42f), false);
                Round("Saint", 0f, 3f, 0.56f, new Color(0.20f, 0.30f, 0.62f), false, (0.2f, 0f), (0.13f, 0.5f), (0f, 0.62f));
                _batch.AddRoof("ShrineSlope", new Vector3(0f, 4.2f, 0.1f), 1.8f, 1.4f, 1.3f, 0f, false, Of(new Color(0.20f, 0.17f, 0.15f)));
                Glow(0f, 2.98f, 0.78f, 0.06f, 0.2f, new Color(1f, 0.75f, 0.35f));
                foreach (int hand in new[] { -1, 1 }) Round("Pot", hand * 0.6f, 0f, 0.5f, new Color(0.62f, 0.30f, 0.18f), true, (0.18f, 0f), (0.28f, 0.4f), (0.22f, 0.46f), (0f, 0.46f));
            }

            public void Obelisk(bool black)
            {
                if (!black)
                {
                    Box("Foot", 0f, 0.35f, 0f, 1.9f, 0.7f, 1.9f, Sand);
                    Beam("Needle", new Vector3(0f, 0.7f, 0f), new Vector3(0f, 6.4f, 0f), 1.25f, 0.7f, Sand, true);
                    _batch.AddRoof("PointSlope", new Vector3(0f, 6.4f, 0f), 0.72f, 0.72f, 0.9f, 0.36f, true, Of(Gold));
                    for (int i = 0; i < 4; i++) Box("Band", 0f, 1.6f + i * 1.1f, 0f, 1.24f - i * 0.1f, 0.1f, 1.24f - i * 0.1f, Bronze, false);
                    return;
                }
                Vector3 foot = new Vector3(-0.3f, -0.2f, 0f), top = new Vector3(0.75f, 5.6f, 0.2f);
                Beam("Needle", foot, Vector3.Lerp(foot, top, 0.86f), 1.3f, 0.95f, Black, true);
                Beam("Point", Vector3.Lerp(foot, top, 0.86f), top, 0.95f, 0.05f, Black);
                for (int i = 1; i < 7; i++)
                {
                    var rune = Vector3.Lerp(foot, top, 0.1f + i * 0.11f);
                    _batch.Add("Rune", rune + new Vector3(i % 2 * 0.2f - 0.1f, 0f, 0f), new Vector3(0.3f - i % 3 * 0.08f, 0.07f, 1.34f - i * 0.045f), RuntimeMaterialPalette.Glow(new Color(0.85f, 0.16f, 0.12f)), solid: false);
                    _batch.Add("Rune", rune + new Vector3(0.1f - i % 2 * 0.2f, 0.12f, 0f), new Vector3(0.07f, 0.3f, 1.34f - i * 0.045f), RuntimeMaterialPalette.Glow(new Color(0.85f, 0.16f, 0.12f)), solid: false);
                }
            }

            public void Beacon(bool cauldron)
            {
                if (!cauldron)
                {
                    Round("Pillar", 0f, 0f, 0f, Grey, true, (1.1f, 0f), (1.1f, 0.3f), (0.55f, 0.5f), (0.45f, 3f), (0.7f, 3.3f), (0f, 3.3f));
                    Round("Bowl", 0f, 3.3f, 0f, Iron, false, (0.3f, 0f), (1.15f, 0.55f), (1.15f, 0.65f), (0.95f, 0.65f), (0f, 0.45f));
                    Glow(0f, 3.8f, 0f, 0.8f, 1.9f, new Color(1f, 0.50f, 0.14f));
                    Glow(0.1f, 3.8f, 0.1f, 0.45f, 1.3f, new Color(1f, 0.80f, 0.35f));
                    Light(4f, new Color(1f, 0.6f, 0.3f));
                    return;
                }
                for (int i = 0; i < 3; i++) Beam("Leg", new Vector3(Mathf.Cos(i * 2.094f) * 1.1f, 0f, Mathf.Sin(i * 2.094f) * 1.1f), new Vector3(Mathf.Cos(i * 2.094f) * -0.15f, 4.3f, Mathf.Sin(i * 2.094f) * -0.15f), 0.16f, 0.12f, Iron, i == 0);
                Beam("Chain", new Vector3(0f, 4f, 0f), new Vector3(0f, 2.4f, 0f), 0.06f, 0.06f, Iron);
                Round("Cauldron", 0f, 1.3f, 0f, Iron, true, (0f, 0f), (0.55f, 0.15f), (0.72f, 0.6f), (0.6f, 0.95f), (0.72f, 1.05f), (0.55f, 1.05f), (0f, 0.8f));
                Glow(0f, 2.1f, 0f, 0.55f, 1.3f, new Color(0.25f, 0.70f, 1f));
                Light(2.6f, new Color(0.45f, 0.75f, 1f));
            }

            public void Harbour(bool mast)
            {
                if (!mast)
                {
                    Box("Foot", 0f, 0.35f, 0f, 2.1f, 0.7f, 1.6f, Grey);
                    Beam("AnchorShank", new Vector3(0f, 0.9f, 0f), new Vector3(0f, 4.6f, 0f), 0.42f, 0.3f, Iron, true);
                    Box("AnchorStock", 0f, 4.1f, 0f, 0.26f, 0.26f, 2.3f, Oak, false);
                    Bow("AnchorArms", new Vector3(0f, 2.4f, 0f), 1.3f, 1.5f, 205f, 335f, 8, 0.34f, 0.34f, Iron, Vector3.right, Vector3.up);
                    foreach (int hand in new[] { -1, 1 }) _batch.AddRoof("AnchorFluke", new Vector3(hand * 1.18f, 1.72f, 0f), 0.6f, 0.7f, 0.7f, 0.3f, true, Of(Iron));
                    Bow("AnchorRing", new Vector3(0f, 4.95f, 0f), 0.36f, 0.36f, 0f, 360f, 8, 0.09f, 0.09f, Iron, Vector3.right, Vector3.up);
                    return;
                }
                Round("MastFoot", 0f, 0f, 0f, Oak, true, (1f, 0f), (0.9f, 0.5f), (0f, 0.5f));
                Round("Mast", 0f, 0f, 0f, Oak, true, (0.24f, 0.4f), (0.12f, 8.2f), (0f, 8.3f));
                Round("CrowsNest", 0f, 5.9f, 0f, new Color(0.42f, 0.30f, 0.18f), false, (0.3f, 0f), (0.75f, 0.2f), (0.75f, 0.9f), (0.66f, 0.9f), (0.6f, 0.25f), (0f, 0.25f));
                Beam("Yard", new Vector3(-2f, 5f, 0f), new Vector3(2f, 5f, 0f), 0.16f, 0.16f, Oak);
                for (int i = 0; i < 5; i++) Box("Sail", -1.5f + i * 0.75f, 4.35f - (i == 0 || i == 4 ? 0f : 0.25f), 0.16f, 0.76f, i == 0 || i == 4 ? 1.1f : 1.6f, 0.1f, i % 2 == 0 ? new Color(0.72f, 0.22f, 0.16f) : Pale, false);
                foreach (var (x, z) in new[] { (-1.1f, -1.1f), (1.1f, -1.1f), (-1.1f, 1.1f), (1.1f, 1.1f) }) Beam("Shroud", new Vector3(x, 0f, z), new Vector3(0f, 5.9f, 0f), 0.05f, 0.05f, Pale);
            }

            public void Statue(bool lampBearer)
            {
                Box("Plinth", 0f, 0.2f, 0f, 2.2f, 0.4f, 2.2f, Grey);
                Box("Plinth", 0f, 0.95f, 0f, 1.5f, 1.1f, 1.5f, lampBearer ? Black : Grey);
                if (!lampBearer) // somebody with a sword held up and a shield
                {
                    foreach (int hand in new[] { -1, 1 }) Beam("Knight", new Vector3(hand * 0.26f, 1.5f, 0f), new Vector3(hand * 0.17f, 2.7f, 0f), 0.36f, 0.4f, Pale);
                    Round("Knight", 0f, 2.6f, 0f, Pale, false, (0.42f, 0f), (0.36f, 0.3f), (0.52f, 0.95f), (0.4f, 1.2f), (0.14f, 1.25f), (0.14f, 1.35f));
                    Ball("Knight", 0f, 4.1f, 0f, 0.24f, 0.3f, Pale);
                    Beam("Knight", new Vector3(0.45f, 3.65f, 0f), new Vector3(0.95f, 4.3f, 0.1f), 0.24f, 0.2f, Pale);
                    Beam("Sword", new Vector3(0.95f, 4.2f, 0.1f), new Vector3(1.05f, 6.5f, 0.15f), 0.17f, 0.03f, Iron);
                    Beam("Sword", new Vector3(0.68f, 4.6f, 0.1f), new Vector3(1.26f, 4.57f, 0.1f), 0.1f, 0.1f, Iron);
                    Beam("Knight", new Vector3(-0.45f, 3.6f, 0f), new Vector3(-0.72f, 2.9f, 0.2f), 0.24f, 0.2f, Pale);
                    _batch.AddBeam("Shield", new Vector3(-0.78f, 2.8f, 0.2f), new Vector3(-0.92f, 2.8f, 0.32f), 1.05f, 0.9f, Of(Bronze));
                    return;
                }
                Round("Robe", 0f, 1.5f, 0f, Verdigris, false, (0.66f, 0f), (0.46f, 1f), (0.36f, 1.7f), (0.5f, 2.2f), (0.2f, 2.6f), (0f, 2.65f));
                Ball("Hood", 0f, 4.25f, 0f, 0.32f, 0.4f, Verdigris);
                foreach (int hand in new[] { -1, 1 }) Beam("Sleeve", new Vector3(hand * 0.42f, 3.6f, 0f), new Vector3(hand * 0.14f, 3.15f, 0.85f), 0.3f, 0.2f, Verdigris);
                Round("Lamp", 0f, 2.95f, 0.95f, Iron, false, (0.1f, 0f), (0.32f, 0.2f), (0.26f, 0.24f), (0f, 0.16f));
                Glow(0f, 3.1f, 0.95f, 0.2f, 0.6f, new Color(1f, 0.78f, 0.38f));
            }

            public void Bell(bool ofStone)
            {
                Color frame = ofStone ? Sand : Oak;
                float wide = ofStone ? 0.6f : 0.3f;
                Box("BellStep", 0f, 0.12f, 0f, 2.4f, 0.24f, 1.6f, Grey);
                foreach (int hand in new[] { -1, 1 })
                {
                    Box("BellPost", hand * 0.95f, 2.1f, 0f, wide, 4f, wide, frame);
                    if (!ofStone) Beam("BellBrace", new Vector3(hand * 0.95f, 2.6f, 0f), new Vector3(hand * 0.35f, 3.9f, 0f), 0.16f, 0.16f, frame);
                }
                Box("BellBeam", 0f, 4.1f, 0f, 2.7f, ofStone ? 0.5f : 0.3f, ofStone ? 0.7f : 0.36f, frame, false);
                _batch.AddRoof("BellSlope", new Vector3(0f, 4.3f, 0f), 3.2f, 1.9f, 1.2f, ofStone ? 0f : 0.7f, true, Of(ofStone ? new Color(0.62f, 0.26f, 0.15f) : new Color(0.22f, 0.24f, 0.29f)));
                Round("Bell", 0f, 2.5f, 0f, ofStone ? Verdigris : Bronze, false, (0.62f, 0f), (0.5f, 0.25f), (0.38f, 0.9f), (0.24f, 1.2f), (0f, 1.3f));
                Round("Clapper", 0f, 2.25f, 0f, Iron, false, (0f, 0f), (0.1f, 0.15f), (0.03f, 0.4f));
            }

            public void Fountain(bool tiers)
            {
                var stone = tiers ? Pale : Grey;
                Round("Basin", 0f, 0f, 0f, stone, true, (1.15f, 0f), (1.18f, 0.6f), (0.98f, 0.6f), (0.98f, 0.3f), (0f, 0.3f));
                _batch.AddRound("Water", Vector3.zero, RuntimeMaterialPalette.Water(), 10, false, (0.98f, 0.48f), (0f, 0.48f));
                if (!tiers)
                {
                    Box("Post", 0f, 1.6f, 0f, 0.6f, 2.6f, 0.6f, stone);
                    _batch.AddRoof("PostSlope", new Vector3(0f, 2.9f, 0f), 0.9f, 0.9f, 0.9f, 0.45f, true, Of(new Color(0.24f, 0.42f, 0.55f)));
                    Ball("Knob", 0f, 3.95f, 0f, 0.26f, 0.26f, Gold);
                    foreach (var way in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                    {
                        Ball("Mouth", way.x * 0.36f, 2.1f, way.z * 0.36f, 0.2f, 0.22f, Bronze);
                        _batch.AddBeam("Water", way * 0.5f + Vector3.up * 2.05f, way * 0.8f + Vector3.up * 0.48f, 0.08f, 0.14f, Of(Spray));
                    }
                    return;
                }
                Round("Column", 0f, 0f, 0f, stone, true, (0.34f, 0.3f), (0.2f, 1f), (0.26f, 1.9f), (0.9f, 2.2f), (0.9f, 2.35f), (0f, 2.25f));
                Round("Column", 0f, 0f, 0f, stone, false, (0.16f, 2.2f), (0.13f, 3.2f), (0.55f, 3.45f), (0.55f, 3.58f), (0f, 3.5f));
                Round("Column", 0f, 0f, 0f, stone, false, (0.1f, 3.5f), (0.07f, 4.2f), (0.2f, 4.4f), (0f, 4.8f));
                for (int i = 0; i < 8; i++)
                {
                    Vector3 way = new Vector3(Mathf.Cos(i * 0.785f), 0f, Mathf.Sin(i * 0.785f));
                    _batch.AddBeam("Water", way * 0.88f + Vector3.up * 2.3f, way * 0.94f + Vector3.up * 0.48f, 0.05f, 0.11f, Of(Spray));
                    if (i % 2 == 0) _batch.AddBeam("Water", way * 0.53f + Vector3.up * 3.5f, way * 0.6f + Vector3.up * 2.3f, 0.04f, 0.08f, Of(Spray));
                }
            }

            public void Stones(bool circle)
            {
                if (!circle)
                {
                    foreach (int hand in new[] { -1, 1 }) Beam("StandingStone", new Vector3(hand * 0.8f, -0.1f, 0f), new Vector3(hand * 0.7f, 3.5f, 0f), 0.78f, 0.62f, Grey, true);
                    Beam("LintelStone", new Vector3(-1.5f, 3.8f, 0f), new Vector3(1.5f, 3.9f, 0.05f), 0.78f, 0.7f, Grey);
                    return;
                }
                var high = new[] { 3.4f, 2.1f, 2.8f, 1.7f, 2.4f };
                for (int i = 0; i < high.Length; i++)
                {
                    var foot = new Vector3(Mathf.Cos(i * 1.257f) * 0.85f, -0.1f, Mathf.Sin(i * 1.257f) * 0.85f);
                    Beam("StandingStone", foot, new Vector3(foot.x * 1.15f, high[i], foot.z * 1.15f), 0.6f, 0.3f, new Color(0.34f, 0.38f, 0.40f), true);
                }
                Box("Hearthstone", 0f, 0.15f, 0f, 0.8f, 0.34f, 0.8f, new Color(0.56f, 0.20f, 0.14f));
            }

            public void Maypole(bool wheel)
            {
                Color[] gay = { new Color(0.78f, 0.20f, 0.16f), new Color(0.92f, 0.78f, 0.24f), new Color(0.20f, 0.44f, 0.72f), new Color(0.90f, 0.88f, 0.82f) };
                Round("Mound", 0f, 0f, 0f, Grey, true, (0.9f, 0f), (0.7f, 0.4f), (0f, 0.45f));
                if (!wheel)
                {
                    Round("Pole", 0f, 0f, 0f, Bone, true, (0.14f, 0.3f), (0.08f, 7.4f), (0f, 7.6f));
                    foreach (var (y, wide) in new[] { (6.9f, 0.5f), (6f, 0.9f) }) Bow("Wreath", new Vector3(0f, y, 0f), wide, wide, 0f, 360f, 10, 0.2f, 0.2f, new Color(0.24f, 0.42f, 0.16f), Vector3.right, Vector3.forward);
                    for (int i = 0; i < 8; i++) Beam("Ribbon", new Vector3(Mathf.Cos(i * 0.785f) * 0.9f, 6f, Mathf.Sin(i * 0.785f) * 0.9f), new Vector3(Mathf.Cos(i * 0.785f + 0.5f) * 1.9f, 2.3f, Mathf.Sin(i * 0.785f + 0.5f) * 1.9f), 0.13f, 0.13f, gay[i % 4]);
                    return;
                }
                for (int i = 0; i < 9; i++) Round("Pole", 0f, 0.4f + i * 0.62f, 0f, i % 2 == 0 ? gay[0] : gay[3], i == 0, (0.17f, 0f), (0.17f, 0.62f));
                Bow("Wheel", new Vector3(0f, 6f, 0f), 1.5f, 1.5f, 0f, 360f, 14, 0.18f, 0.18f, Oak, Vector3.right, Vector3.forward);
                for (int i = 0; i < 6; i++)
                {
                    var rim = new Vector3(Mathf.Cos(i * 1.047f) * 1.5f, 6f, Mathf.Sin(i * 1.047f) * 1.5f);
                    Beam("Spoke", new Vector3(0f, 6f, 0f), rim, 0.12f, 0.1f, Oak);
                    Beam("Garland", rim, rim + Vector3.down * 1.5f, 0.24f, 0.14f, gay[i % 3]);
                }
                Ball("Knob", 0f, 6.4f, 0f, 0.3f, 0.34f, Gold);
            }

            public void Arch(bool columns)
            {
                if (!columns)
                {
                    Box("Pier", -0.95f, 1.6f, 0f, 0.5f, 3.2f, 0.9f, Sand);
                    Box("Pier", 0.95f, 0.8f, 0f, 0.5f, 1.6f, 0.9f, Sand);
                    Bow("Vault", new Vector3(0f, 3.1f, 0f), 0.98f, 1.5f, 180f, 62f, 6, 0.62f, 0.5f, Sand, Vector3.right, Vector3.up);
                    Box("Fallen", 0.5f, 0.2f, 0.75f, 0.6f, 0.42f, 0.5f, Sand);
                    Box("Ivy", -1.22f, 1.9f, 0.1f, 0.08f, 2f, 0.7f, new Color(0.22f, 0.36f, 0.16f), false);
                    return;
                }
                Round("Column", -0.6f, 0f, 0.2f, Pale, true, (0.52f, 0f), (0.52f, 0.3f), (0.34f, 0.4f), (0.29f, 4.6f), (0.52f, 4.9f), (0.52f, 5.15f), (0f, 5.15f));
                Round("Column", 0.7f, 0f, -0.3f, Pale, true, (0.46f, 0f), (0.46f, 0.3f), (0.34f, 0.4f), (0.32f, 2.3f), (0.1f, 2.6f), (0f, 2.45f));
                Beam("FallenDrum", new Vector3(0.1f, 0.3f, 0.85f), new Vector3(1.05f, 0.3f, 0.6f), 0.55f, 0.55f, Pale, true);
            }

            public void Ribs(bool skull)
            {
                if (!skull)
                {
                    for (int i = -1; i <= 1; i++)
                        foreach (int hand in new[] { -1, 1 })
                            Bow("Rib", new Vector3(0f, 0f, i * 0.8f), 1.15f, 4.3f - Mathf.Abs(i) * 0.5f, -3f, 84f, 7, 0.34f, 0.12f, Bone, Vector3.right * hand, Vector3.up);
                    foreach (int hand in new[] { -1, 1 }) Box("RibFoot", hand * 1.08f, 0.16f, 0f, 0.5f, 0.32f, 2.1f, Grey);
                    return;
                }
                Box("Post", 0f, 1.2f, 0f, 0.5f, 2.4f, 0.5f, Oak);
                Round("Foot", 0f, 0f, 0f, Grey, true, (1f, 0f), (0.6f, 0.5f), (0f, 0.55f));
                Ball("Skull", 0f, 3f, 0f, 0.72f, 0.66f, Bone);
                Beam("Skull", new Vector3(0f, 2.85f, 0.4f), new Vector3(0f, 2.45f, 1.5f), 0.8f, 0.42f, Bone);
                foreach (int hand in new[] { -1, 1 })
                {
                    Box("Socket", hand * 0.33f, 3.05f, 0.56f, 0.26f, 0.26f, 0.16f, Black, false);
                    Bow("Horn", new Vector3(hand * 0.6f, 4.3f, -0.1f), 1.1f, 1.1f, -100f, 40f, 7, 0.34f, 0.05f, new Color(0.35f, 0.29f, 0.22f), Vector3.right * hand, Vector3.up);
                }
            }

            public void Spheres(bool dial)
            {
                if (!dial)
                {
                    Round("Pedestal", 0f, 0f, 0f, Pale, true, (1f, 0f), (1f, 0.25f), (0.4f, 0.5f), (0.3f, 1.7f), (0.55f, 2f), (0f, 2f));
                    var middle = new Vector3(0f, 3.6f, 0f);
                    Bow("Ring", middle, 1.45f, 1.45f, 0f, 360f, 16, 0.12f, 0.12f, Gold, Vector3.right, Vector3.up);
                    Bow("Ring", middle, 1.3f, 1.3f, 0f, 360f, 16, 0.12f, 0.12f, Gold, Vector3.forward, Vector3.up);
                    Bow("Ring", middle, 1.38f, 1.38f, 0f, 360f, 16, 0.18f, 0.18f, Bronze, Vector3.right, (Vector3.forward + Vector3.up * 0.45f).normalized);
                    Ball("World", 0f, 3.6f, 0f, 0.42f, 0.42f, new Color(0.20f, 0.40f, 0.62f));
                    Beam("Axis", middle + new Vector3(-0.7f, -1.6f, 0f), middle + new Vector3(0.7f, 1.6f, 0f), 0.08f, 0.08f, Iron);
                    return;
                }
                Round("Drum", 0f, 0f, 0f, Pale, true, (1.18f, 0f), (1.18f, 0.9f), (0f, 0.9f));
                for (int i = 0; i < 12; i++) Box("Hour", Mathf.Cos(i * 0.524f) * 1f, 0.92f, Mathf.Sin(i * 0.524f) * 1f, 0.16f, 0.06f, 0.16f, Bronze, false);
                // The pointer is a sail of bronze that leans to the south.
                Beam("Pointer", new Vector3(0f, 0.9f, 1f), new Vector3(0f, 4.8f, 1f), 0.16f, 0.12f, Bronze);
                for (int i = 0; i < 9; i++) Box("Pointer", 0f, 1.12f + i * 0.42f, 1f - (8 - i) * 0.105f, 0.09f, 0.44f, (8 - i) * 0.21f + 0.1f, Bronze, false);
                Ball("Knob", 0f, 4.95f, 1f, 0.24f, 0.24f, Gold);
            }
        }
    }
}
