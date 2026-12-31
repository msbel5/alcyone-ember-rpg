using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>What lies under the picture and where the picture does not reach: the colours the model saw, put right by what was painted.</summary>
    public static partial class FigureSculptor
    {
        // By how much the model is wrong about the colour of each corner. Known where the picture shows it, and from there it spreads over the skin.
        private static Vector3[] Lack(Work work, IFigureShape shape, Vector3[] picture)
        {
            var colours = shape.Ask(work.At).Colours;
            int reach = Math.Max(1, work.Side / 90);
            float[][] calm = Enumerable.Range(0, 3).Select(k => Blur(picture.Select(dot => k == 0 ? dot.X : k == 1 ? dot.Y : dot.Z).ToArray(), work.Side, reach)).ToArray();
            // Each corner that is surely shown says how wrong the model is there. Its neighbours are heard too, for one buckle says nothing about a coat.
            var sure = work.Painted.Select(shown => Soft(0.6f, 0.95f, shown)).ToArray();
            var lack = new Vector3[colours.Length];
            for (int i = 0; i < lack.Length; i++)
            {
                int dot = At(work, work.Seen[i]);
                if (sure[i] > 0f) lack[i] = (new Vector3(calm[0][dot], calm[1][dot], calm[2][dot]) - colours[i] * 255f) * sure[i];
            }
            var heard = sure.Select(one => new Vector3(one)).ToArray();
            for (int round = 0; round < 6; round++) (lack, heard) = (Around(lack, work.Faces).Select((around, i) => (around + lack[i]) / 2f).ToArray(), Around(heard, work.Faces).Select((around, i) => (around + heard[i]) / 2f).ToArray());
            for (int i = 0; i < lack.Length; i++)
            {
                // How light it is may be put right by more than what colour it has, or a grey beard makes the coat beside it blue.
                lack[i] /= Math.Max(heard[i].X, 0.05f);
                float light = Vector3.Dot(lack[i], Grey);
                lack[i] = new Vector3(Math.Clamp(light, -50f, 50f)) + Vector3.Clamp((lack[i] - new Vector3(light)) * 0.6f, new Vector3(-12f), new Vector3(12f));
            }
            var from = (Vector3[])lack.Clone();
            for (int round = 0; round < 80; round++)
            {
                var around = Around(lack, work.Faces);
                for (int i = 0; i < lack.Length; i++) lack[i] = Vector3.Lerp(around[i], from[i], Math.Min(1f, heard[i].X * 1.5f));
            }
            return lack;
        }

        // What the model sees, put right. It knows its colours only every few centimetres, so a small cloth is enough for them.
        private static Vector3[] Undercoat(Work work, IFigureShape shape, List<Vector2> flat, int[] faces, int[] piece, Vector3[] lack)
        {
            int wide = Wide / Rough, high = High / Rough;
            var coat = new Vector3[wide * high];
            var at = new Vector3[coat.Length];
            var inside = new float[coat.Length];
            var on = new int[coat.Length];
            Array.Fill(inside, float.MinValue);
            Array.Fill(on, -1);
            for (int face = 0; face < faces.Length; face += 3)
            {
                int a = faces[face], b = faces[face + 1], c = faces[face + 2], one = work.Corners[a], two = work.Corners[b], three = work.Corners[c], its = piece[face / 3];
                Cover(flat[a] / Rough, flat[b] / Rough, flat[c] / Rough, wide, high, 1.2f, (dot, share) =>
                {
                    float least = Math.Min(share.X, Math.Min(share.Y, share.Z));
                    if (least <= inside[dot]) return;
                    (inside[dot], on[dot]) = (least, its);
                    share = Vector3.Clamp(share, Vector3.Zero, Vector3.One);
                    share /= share.X + share.Y + share.Z;
                    at[dot] = work.At[one] * share.X + work.At[two] * share.Y + work.At[three] * share.Z;
                    coat[dot] = lack[one] * share.X + lack[two] * share.Y + lack[three] * share.Z;
                });
            }
            var asked = Enumerable.Range(0, coat.Length).Where(i => on[i] >= 0).ToArray();
            var colours = shape.Ask(asked.Select(i => at[i]).ToList()).Colours;
            for (int i = 0; i < asked.Length; i++) coat[asked[i]] = Vector3.Clamp(coat[asked[i]] + colours[i] * 255f, Vector3.Zero, new Vector3(255f));
            Lighten(work, coat, asked, at);
            // It has blots as well. Each dot takes the mean of those round it on the same piece.
            foreach (int step in new[] { 1, wide })
            {
                var calm = (Vector3[])coat.Clone();
                foreach (int i in asked)
                {
                    var sum = coat[i];
                    int count = 1;
                    for (int way = -step; way <= step; way += 2 * step)
                        for (int k = 1, there = i + way; k <= 2 && there >= 0 && there < coat.Length && on[there] == on[i]; k++, there += way) (sum, count) = (sum + coat[there], count + 1);
                    calm[i] = sum / count;
                }
                coat = calm;
            }
            Spread(coat, on.Select(its => its >= 0).ToArray(), wide, 2);
            return coat;
        }

        // The painter let the light fall from the front, and so the model sees most backs nearly black. A coat is as light behind as it is in front.
        private static void Lighten(Work work, Vector3[] coat, int[] asked, Vector3[] at)
        {
            const int Bands = 24;
            float[] front = new float[Bands], back = new float[Bands], shown = new float[Bands], hidden = new float[Bands];
            for (int i = 0; i < work.At.Count; i++)
            {
                if (work.Painted[i] < 0.5f) continue;
                int band = Math.Clamp((int)(work.Upright[i].Z * Bands), 0, Bands - 1), dot = At(work, work.Seen[i]) * 4;
                (front[band], shown[band]) = (front[band] + Vector3.Dot(new Vector3(work.Dots[dot], work.Dots[dot + 1], work.Dots[dot + 2]), Grey), shown[band] + 1f);
            }
            var stands = asked.Select(i => work.Stand(at[i])).ToArray();
            for (int i = 0; i < asked.Length; i++)
            {
                if (stands[i].X > 0f) continue; // before its middle
                int band = Math.Clamp((int)(stands[i].Z * Bands), 0, Bands - 1);
                (back[band], hidden[band]) = (back[band] + Vector3.Dot(coat[asked[i]], Grey), hidden[band] + 1f);
            }
            var gain = new float[Bands];
            for (int band = 0; band < Bands; band++)
                gain[band] = shown[band] < 3f || hidden[band] < 3f ? 1f : Math.Clamp(0.7f * front[band] / shown[band] / Math.Max(4f, back[band] / hidden[band]), 1f, 2.6f);
            for (int i = 0; i < asked.Length; i++)
            {
                float on = Math.Clamp(stands[i].Z * Bands - 0.5f, 0f, Bands - 1.001f), share = on - (int)on;
                // Softly from the sides to the back, and not on the head: hair is darker than a face.
                float more = 1f + ((gain[(int)on] * (1f - share) + gain[(int)on + 1] * share) - 1f) * Soft(0.05f, -0.06f, stands[i].X) * Soft(work.Neck, work.Shoulders, stands[i].Z);
                coat[asked[i]] = Vector3.Clamp(coat[asked[i]] * more, Vector3.Zero, new Vector3(255f));
            }
        }
    }
}
