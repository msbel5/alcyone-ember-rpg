using System;
using System.Collections.Generic;
using System.Numerics;

namespace EmberCrpg.Simulation.Forge
{
    public static partial class FigureSculptor
    {
        // TripoSR can lose a cord or a shaft narrower than a voxel. Follow only isolated,
        // continuous strokes at the outside edge of the painting that reach a grip on the mesh.
        private static void MendHeldItems(Work work, Sculpture body)
        {
            int bottom = (int)MathF.Round(work.Low.Y * work.Side);
            int left = (int)MathF.Round(work.Low.X * work.Side);
            int width = (int)MathF.Round((work.High.X - work.Low.X) * work.Side);
            int height = (int)MathF.Round((work.High.Y - work.Low.Y) * work.Side);
            var line = new List<Vector2>(); // horizontal centre and diameter, in source pixels
            foreach (int direction in new[] { 1, -1 })
            {
                int limit = (int)(height * .96f);
                for (int y = 0; y <= limit; y++)
                {
                    int first = (bottom + y) * work.Side + left + (direction < 0 ? width - 1 : 0);
                    bool Ink(int x) => work.Dots[(first + x * direction) * 4 + 3] > 100;
                    int a = 0;
                    while (a < width && !Ink(a)) a++;
                    int b = a;
                    while (b < width && Ink(b)) b++;
                    int c = b;
                    while (c < width && !Ink(c)) c++;
                    float x = (a + b) * .5f;
                    bool narrow = y < limit && x < width * .3f && b - a <= height * .024f && c < width && c - b > height * .012f;
                    if (direction < 0) x = width - x;
                    if (line.Count > 0 && (!narrow || MathF.Abs(x - line[line.Count - 1].X) > height * .012f))
                    {
                        if (line.Count >= height * .045f && y >= height * .30f)
                            Bridge(work, body, line, y - line.Count, width, height);
                        line.Clear();
                    }
                    if (narrow) line.Add(new Vector2(x, b - a));
                }
            }
        }

        // Compare the painted stroke with the projected net, in the standing figure's frame.
        // Existing geometry at both ends supplies depth. Without a lower end the shaft hangs free.
        private static void Bridge(Work work, Sculpture body, List<Vector2> line, int start, int width, int height)
        {
            int pad = Math.Max(1, (int)(height * .026f));
            var nearest = new int[line.Count + pad * 2];
            Array.Fill(nearest, -1);
            float Distance(int i, int y) => MathF.Abs((work.Seen[work.Corners[i]].X - work.Low.X) * work.Side -
                line[Math.Clamp(y, 0, line.Count - 1)].X);
            for (int i = 0; i < work.Corners.Count; i++)
            {
                int y = (int)MathF.Round(body.Points[i].Y * height) - start;
                if (y < -pad || y >= line.Count + pad || Distance(i, y) > height * .017f) continue;
                ref int best = ref nearest[y + pad];
                if (best < 0 || Distance(i, y) < Distance(best, y)) best = i;
            }
            int lo = 0, hi = 0, last = -1;
            bool raised = start > .7f * height;
            for (int y = -pad; y <= line.Count + pad; y++)
            {
                if (y < line.Count + pad && nearest[y + pad] < 0) continue;
                // A strand behind the head may cross its silhouette. Keep its root at the shoulder.
                if (raised && y >= 0 && y < line.Count + pad && body.Points[nearest[y + pad]].Y > .87f) continue;
                if (y - last > hi - lo && y > 0 && last < line.Count) (lo, hi) = (last, y);
                last = y;
            }
            if (hi - lo < height * .032f) return;
            int lower = nearest[lo + pad], upper = hi == line.Count + pad ? -1 : nearest[hi + pad];
            // A net often tapers to a sub-pixel needle before dropping a shaft entirely.
            // Overlap that taper to the grip, or individual rows blink out at walking distance.
            if (lower < 0 && upper >= 0 && !raised)
            {
                var tip = work.Upright[work.Corners[upper]];
                int lastRow = Math.Min(line.Count - 1, hi + height / 8);
                for (int row = hi + 1; row <= lastRow; row++)
                {
                    int next = nearest[row + pad];
                    if (next < 0) continue;
                    var offset = work.Upright[work.Corners[next]] - tip;
                    if (MathF.Abs(offset.X) > .012f || MathF.Abs(offset.Y) > .012f) break;
                    (hi, upper) = (row, next);
                }
            }
            int grip = raised ? lower : upper;
            if (grip < 0) return;
            // A long shaft can meet the boot below a missing section. The first point
            // above that gap is not the grip. Find its upper end near the actual hand.
            bool staff = !raised && line.Count > height * .18f && start + line.Count >= height * .40f;
            if (!staff && body.Points[grip].Y < .28f) return;
            Vector2 Stroke(int y) => line[Math.Clamp(y, 0, line.Count - 1)];
            var anchor = work.Upright[work.Corners[grip]];
            Vector3 Tip(int y, int origin) => new Vector3(anchor.X, anchor.Y + (Stroke(y).X - Stroke(origin).X) / height, (float)(start + y) / height);
            if (lower < 0) lo = 0;
            if (upper < 0) hi = line.Count - 1;
            var foot = lower >= 0 ? work.Upright[work.Corners[lower]] : Tip(lo, hi);
            var top = upper >= 0 ? work.Upright[work.Corners[upper]] : Tip(hi, lo);
            if (hi <= lo || top.Z <= foot.Z || MathF.Abs(foot.X - top.X) > .09f) return;

            if (staff)
            {
                for (int row = line.Count + pad / 2; row > hi; row--)
                {
                    if (nearest[row + pad] < 0) continue;
                    grip = nearest[row + pad];
                    break;
                }
                // Do not let the boot swing a piece of the shaft on every step.
                for (int i = 0; i < work.Corners.Count; i++)
                {
                    int row = (int)MathF.Round(body.Points[i].Y * height) - start;
                    if (row < -pad || row > line.Count || Distance(i, row) > .019f * height) continue;
                    body.Bones[i] = body.Bones[grip];
                    body.Shares[i] = body.Shares[grip];
                }
            }
            // A hanging pouch must follow the same hand as the cord, including across UV seams.
            else if (lower >= 0 && !raised)
            {
                for (int i = 0; i < work.Corners.Count; i++)
                {
                    var offset = work.Upright[work.Corners[i]] - foot;
                    if (offset.Z > .012f || offset.Z < -.09f || MathF.Abs(offset.X) > .075f || MathF.Abs(offset.Y) > .044f) continue;
                    body.Bones[i] = body.Bones[grip];
                    body.Shares[i] = body.Shares[grip];
                }
            }
            int steps = Math.Max(3, (int)MathF.Ceiling((hi - lo) * 90f / height));
            // Overlap the existing tips slightly so a hairline seam cannot open at a glancing angle.
            if (lower >= 0) foot.Z -= .004f;
            if (upper >= 0) top.Z += .004f;
            float scale = Math.Min((Size - 2f * Seam) / height, (Half - 2f * Seam) / width);
            (Vector3 Centre, float Radius, Vector2 UV) Ring(int step)
            {
                float t = (float)step / steps;
                int y = (int)MathF.Round(lo + t * (hi - lo));
                var stroke = Stroke(y);
                var centre = Vector3.Lerp(foot, top, t);
                centre.Y += (stroke.X - Vector2.Lerp(Stroke(lo), Stroke(hi), t).X) / height;
                var uv = (new Vector2(Seam) + new Vector2(stroke.X, start + y + .5f) * scale) / Size;
                return (work.Out(centre), Math.Clamp(.5f * stroke.Y / height, .0032f, .008f), uv);
            }
            AddShaft(body, grip, steps, raised, Ring);
        }

        // Closed rings rather than flat strips, so that an item still has volume in a side view.
        private static void AddShaft(Sculpture body, int grip, int steps, bool raised, Func<int, (Vector3 Centre, float Radius, Vector2 UV)> ring)
        {
            const int sides = 8;
            int first = body.Points.Length, count = first + sides * (steps + 1) + 2;
            int face = body.Faces.Length;
            Array.Resize(ref body.Points, count);
            Array.Resize(ref body.Normals, count);
            Array.Resize(ref body.Bones, count);
            Array.Resize(ref body.Shares, count);
            Array.Resize(ref body.Flat, count);
            Array.Resize(ref body.Faces, face + 6 * sides * (steps + 1));
            void Triangle(int a, int b, int c)
            {
                body.Faces[face++] = a;
                body.Faces[face++] = b;
                body.Faces[face++] = c;
            }
            void Vertex(int i, Vector3 point, Vector3 normal, Vector2 uv)
            {
                body.Points[i] = point;
                body.Normals[i] = normal;
                body.Flat[i] = uv;
                body.Bones[i] = raised ? Vector4.Zero : body.Bones[grip];
                body.Shares[i] = raised ? Vector4.UnitX : body.Shares[grip];
            }
            var axis = Vector3.Normalize(ring(steps).Centre - ring(0).Centre);
            var right = Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitZ));
            var around = Vector3.Cross(axis, right);
            for (int j = 0; j <= steps; j++)
            {
                var (centre, radius, uv) = ring(j);
                int row = first + sides * j;
                for (int k = 0; k < sides; k++)
                {
                    float angle = 2f * MathF.PI * k / sides;
                    var normal = right * MathF.Cos(angle) + around * MathF.Sin(angle);
                    int a = row + k, b = row + (k + 1) % sides;
                    Vertex(a, centre + radius * normal, normal, uv);
                    if (j == 0) Triangle(count - 2, b, a);
                    else
                    {
                        Triangle(a - sides, b - sides, a);
                        Triangle(a, b - sides, b);
                    }
                    if (j == steps) Triangle(count - 1, a, b);
                }
            }
            Vertex(count - 2, ring(0).Centre, -axis, ring(0).UV);
            Vertex(count - 1, ring(steps).Centre, axis, ring(steps).UV);
        }
    }
}
