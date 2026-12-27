using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>
    /// The same limbs as a body of triangles. Back, neck and legs melt into one closed skin, and horns, ears, eyes, beard and
    /// tail are closed tubes that grow out of it. Each part of it lies on its own piece of the coat. Made once for a kind.
    /// </summary>
    public static partial class BeastSculptor
    {
        /// <summary>In metres, with x to its right, y up and z to the front, standing on the ground at nought.</summary>
        public sealed class Body
        {
            public Vector3[] Points, Normals;
            public Vector2[] Flat; // on the coat, from nought to one
            public BoneWeight[] Weights;
            public int[] Triangles;
            /// <summary>What a point is made of: the colour of its limb, or less than nought on the skin, which has it from those below.</summary>
            public int[] Stuff;
            /// <summary>Where each bone turns: back, neck, tail, then hip and knee of every leg.</summary>
            public Vector3[] Joints;
            /// <summary>The middle of the sole of each leg.</summary>
            public Vector3[] Soles;
        }

        public const int Back = 0, Neck = 1, Tail = 2, FirstLeg = 3; // each leg has two: hip and knee
        private const float Hoof = 0.055f;
        // Long along a leg, narrow across it: a leg is thin, and so has enough corners to be round.
        private static readonly Vector3 GoatCell = new Vector3(0.026f, 0.042f, 0.022f);

        private static Vector3 Out(Vector3 spot) => new Vector3(-spot.z, spot.y, spot.x);
        private static Vector3 In(Vector3 spot) => new Vector3(spot.z, spot.y, -spot.x);

        public static Body BodyOf(string kind)
        {
            var beast = Beasts[kind];
            Limb[] skin = Of(beast, "BNLS"), backs = Of(beast, "B"), necks = Of(beast, "N"), legs = Of(beast, "L"), shins = Of(beast, "S");
            var made = new Mould();

            var net = new List<Vector3>();
            var faces = new List<int>();
            Net(skin, beast.Melt, GoatCell * beast.Fine, net, faces);
            for (int i = 0; i < faces.Count; i += 3)
            {
                Vector3 a = net[faces[i]], b = net[faces[i + 1]], c = net[faces[i + 2]], middle = (a + b + c) / 3f;
                Distance(skin, skin.Length, beast.Melt, middle, out int nearest);
                var limb = skin[nearest];
                bool leg = System.Array.IndexOf(legs, limb) >= 0 || System.Array.IndexOf(shins, limb) >= 0;
                // One side of a limb and the other: from there each spot of it is seen once.
                Vector3 along = (limb.B - limb.A).sqrMagnitude > 1e-8f ? (limb.B - limb.A).normalized : Vector3.right, from = Vector3.ProjectOnPlane(Mathf.Abs(along.z) < 0.9f ? Vector3.forward : Vector3.right, along).normalized, up = Vector3.Cross(from, along);
                bool left = Vector3.Dot(middle - limb.A, from) >= 0f;
                for (int k = 0; k < 3; k++)
                {
                    var spot = net[faces[i + k]];
                    made.Face(nearest * 2 + (left ? 1 : 0), faces[i + k], spot, new Vector2(Vector3.Dot(spot - limb.A, up), Vector3.Dot(spot - limb.A, along)), () => Slope(skin, skin.Length, beast.Melt, spot, out _),
                        () => Weigh(spot, backs, necks, legs, shins), leg && spot.y < Hoof ? beast.Hoof : -1);
                }
            }
            for (int i = 0; i < beast.Limbs.Length; i++)
                if (char.IsLower(beast.Parts[i])) Tube(made, 100 + i, beast.Limbs[i], beast.Parts[i] == 't' ? Tail : Neck);

            var joints = new List<Vector3> { Out((backs[0].A + backs[0].B) / 2f), Out(necks[0].A), Out(Of(beast, "t")[0].A) };
            foreach (var leg in legs) joints.AddRange(new[] { Out(leg.A), Out(shins.Length > 0 ? leg.B : (leg.A + leg.B) / 2f) });
            return made.Done(joints.ToArray(), (shins.Length > 0 ? shins : legs).Select(leg => Out(new Vector3(leg.B.x, 0f, leg.B.z))).ToArray());
        }

        private static Limb[] Of(Beast beast, string parts) => beast.Limbs.Where((_, i) => parts.IndexOf(beast.Parts[i]) >= 0).ToArray();

        private static float Along(Limb limb, Vector3 spot) => Mathf.Clamp01(Vector3.Dot(spot - limb.A, limb.B - limb.A) / (limb.B - limb.A).sqrMagnitude);

        private static float Off(Limb limb, Vector3 spot)
        {
            float share = Along(limb, spot);
            return Vector3.Distance(spot, Vector3.Lerp(limb.A, limb.B, share)) - Mathf.Lerp(limb.Ra, limb.Rb, share);
        }

        // The two nearest of back, neck and legs carry a spot between them, and a leg bends softly at the knee.
        private static BoneWeight Weigh(Vector3 spot, Limb[] backs, Limb[] necks, Limb[] legs, Limb[] shins)
        {
            var parts = new List<(float Off, int Bone)> { (backs.Min(limb => Off(limb, spot)), Back), (necks.Min(limb => Off(limb, spot)), Neck) };
            for (int i = 0; i < legs.Length; i++) parts.Add((shins.Length > 0 ? Mathf.Min(Off(legs[i], spot), Off(shins[i], spot)) : Off(legs[i], spot), FirstLeg + 2 * i));
            parts.Sort((a, b) => a.Off.CompareTo(b.Off));
            float second = 0.5f * Mathf.Exp((parts[0].Off - parts[1].Off) / 0.032f);
            var bones = new List<(float Share, int Bone)>();
            for (int i = 0; i < 2; i++)
            {
                float share = i == 0 ? 1f - second : second;
                if (parts[i].Bone < FirstLeg)
                {
                    bones.Add((share, parts[i].Bone));
                    continue;
                }
                int leg = (parts[i].Bone - FirstLeg) / 2;
                float low = Mathf.SmoothStep(0f, 1f, shins.Length > 0 ? (Off(legs[leg], spot) - Off(shins[leg], spot)) / (2f * legs[leg].Rb) + 0.5f : (Along(legs[leg], spot) - 0.42f) / 0.16f);
                bones.Add((share * (1f - low), parts[i].Bone));
                bones.Add((share * low, parts[i].Bone + 1));
            }
            while (bones.Count < 4) bones.Add((0f, Back));
            return new BoneWeight
            {
                boneIndex0 = bones[0].Bone, weight0 = bones[0].Share, boneIndex1 = bones[1].Bone, weight1 = bones[1].Share,
                boneIndex2 = bones[2].Bone, weight2 = bones[2].Share, boneIndex3 = bones[3].Bone, weight3 = bones[3].Share,
            };
        }

        // One point in each cell the skin runs through, drawn onto the skin, and one face between the four cells round every
        // edge it cuts. So it is closed wherever the limbs are.
        private static void Net(Limb[] limbs, float melt, Vector3 cell, List<Vector3> points, List<int> faces)
        {
            Vector3 low = Vector3.one * 9f, high = -low;
            foreach (var limb in limbs)
            {
                low = Vector3.Min(low, Vector3.Min(limb.A - Vector3.one * limb.Ra, limb.B - Vector3.one * limb.Rb));
                high = Vector3.Max(high, Vector3.Max(limb.A + Vector3.one * limb.Ra, limb.B + Vector3.one * limb.Rb));
            }
            low -= cell * 1.5f;
            high += cell * 1.5f;
            low.z = -Mathf.Ceil(-low.z / cell.z) * cell.z; // both sides alike
            var count = new Vector3Int(Mathf.CeilToInt((high.x - low.x) / cell.x) + 1, Mathf.CeilToInt((high.y - low.y) / cell.y) + 1, Mathf.CeilToInt((high.z - low.z) / cell.z) + 1);
            var gap = new float[count.x, count.y, count.z];
            var at = new int[count.x, count.y, count.z];
            var rough = new List<Vector3>();
            Vector3 Node(Vector3Int node) => low + Vector3.Scale(node, cell);
            float Gap(Vector3Int node) => gap[node.x, node.y, node.z];
            for (int x = 0; x < count.x; x++) for (int y = 0; y < count.y; y++) for (int z = 0; z < count.z; z++)
                gap[x, y, z] = Distance(limbs, limbs.Length, melt, Node(new Vector3Int(x, y, z)), out _);

            for (int x = 0; x < count.x - 1; x++) for (int y = 0; y < count.y - 1; y++) for (int z = 0; z < count.z - 1; z++)
            {
                var sum = Vector3.zero;
                int cuts = 0;
                for (int axis = 0; axis < 3; axis++)
                    for (int corner = 0; corner < 4; corner++)
                    {
                        var from = new Vector3Int(x, y, z);
                        from[(axis + 1) % 3] += corner & 1;
                        from[(axis + 2) % 3] += corner >> 1;
                        var to = from;
                        to[axis]++;
                        float one = Gap(from), other = Gap(to);
                        if (one < 0f == other < 0f) continue;
                        sum += Vector3.Lerp(Node(from), Node(to), one / (one - other));
                        cuts++;
                    }
                if (cuts == 0) continue;
                at[x, y, z] = points.Count;
                var spot = sum / cuts;
                rough.Add(spot);
                for (int i = 0; i < 3; i++) spot -= Slope(limbs, limbs.Length, melt, spot, out _) * Mathf.Clamp(Distance(limbs, limbs.Length, melt, spot, out _), -0.4f * cell.x, 0.4f * cell.x);
                points.Add(spot);
            }

            for (int x = 1; x < count.x - 1; x++) for (int y = 1; y < count.y - 1; y++) for (int z = 1; z < count.z - 1; z++)
                for (int axis = 0; axis < 3; axis++)
                {
                    var here = new Vector3Int(x, y, z);
                    var next = here;
                    next[axis]++;
                    if (Gap(here) < 0f == Gap(next) < 0f) continue;
                    Vector3Int u = here, v = here, uv = here;
                    u[(axis + 1) % 3]--;
                    v[(axis + 2) % 3]--;
                    uv[(axis + 1) % 3]--;
                    uv[(axis + 2) % 3]--;
                    int a = at[here.x, here.y, here.z], b = at[u.x, u.y, u.z], c = at[uv.x, uv.y, uv.z], d = at[v.x, v.y, v.z];
                    if (Gap(here) >= 0f) (b, d) = (d, b); // it looks the other way
                    faces.AddRange((points[a] - points[c]).sqrMagnitude <= (points[b] - points[d]).sqrMagnitude ? new[] { a, b, c, a, c, d } : new[] { a, b, d, b, c, d });
                }

            // In a narrow fold between two limbs a face may have turned over while its corners were drawn onto the skin. They go back.
            for (int round = 0; round < 3; round++)
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    var out_ = Slope(limbs, limbs.Length, melt, points[a], out _) + Slope(limbs, limbs.Length, melt, points[b], out _) + Slope(limbs, limbs.Length, melt, points[c], out _);
                    if (Vector3.Dot(Vector3.Cross(points[b] - points[a], points[c] - points[a]), out_) > 0f) continue;
                    foreach (int corner in new[] { a, b, c }) points[corner] = Vector3.Lerp(points[corner], rough[corner], round == 0 ? 0.5f : 1f);
                }
        }

        private static void Tube(Mould made, int piece, Limb limb, int bone)
        {
            const int Round = 8;
            var way = limb.B - limb.A;
            float length = Mathf.Max(way.magnitude, 0.0005f);
            way /= length;
            var side = Vector3.Cross(way, Mathf.Abs(way.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var over = Vector3.Cross(side, way);
            var rings = new[] { (-1f, 0f), (-0.7f, 0.72f), (0f, 1f), (0f, 1f), (0.7f, 0.72f), (1f, 0f) }; // round at both ends
            void Corner(int ring, int i)
            {
                bool far = ring > 2;
                var (ahead, wide) = rings[ring];
                float radius = far ? limb.Rb : limb.Ra, turn = i * Mathf.PI * 2f / Round;
                var aside = side * Mathf.Cos(turn) + over * Mathf.Sin(turn);
                var spot = (far ? limb.B : limb.A) + way * (ahead * radius) + aside * (wide * radius);
                var normal = (aside * wide + way * ahead).normalized;
                made.Face(piece, ring * 16 + i, spot, new Vector2(turn * Mathf.Max(limb.Ra, limb.Rb), (far ? length : 0f) + ahead * radius), () => normal,
                    () => new BoneWeight { boneIndex0 = bone, weight0 = 1f }, limb.Colour);
            }
            for (int ring = 0; ring < rings.Length - 1; ring++)
                for (int i = 0; i < Round; i++)
                {
                    if (ring < rings.Length - 2) { Corner(ring, i); Corner(ring + 1, i); Corner(ring + 1, i + 1); }
                    if (ring > 0) { Corner(ring, i); Corner(ring + 1, i + (ring == rings.Length - 2 ? 0 : 1)); Corner(ring, i + 1); }
                }
        }

        // Collects the corners of all faces. A corner is there once for each piece of the coat it belongs to.
        private sealed class Mould
        {
            private readonly Dictionary<(int, int), int> _known = new Dictionary<(int, int), int>();
            private readonly List<Vector3> _points = new List<Vector3>(), _normals = new List<Vector3>();
            private readonly List<Vector2> _flat = new List<Vector2>();
            private readonly List<BoneWeight> _weights = new List<BoneWeight>();
            private readonly List<int> _pieces = new List<int>(), _stuff = new List<int>(), _faces = new List<int>();

            public void Face(int piece, int corner, Vector3 spot, Vector2 flat, System.Func<Vector3> normal, System.Func<BoneWeight> weight, int stuff)
            {
                if (!_known.TryGetValue((piece, corner), out int index))
                {
                    _known.Add((piece, corner), index = _points.Count);
                    _points.Add(Out(spot));
                    _normals.Add(Out(normal()));
                    _flat.Add(flat);
                    _weights.Add(weight());
                    _pieces.Add(piece);
                    _stuff.Add(stuff);
                }
                _faces.Add(index);
            }

            public Body Done(Vector3[] joints, Vector3[] soles)
            {
                // The pieces lie in rows on the coat, the tallest first, as large as they all fit.
                const float Seam = 5f / Size;
                var box = Enumerable.Range(0, _points.Count).GroupBy(i => _pieces[i]).ToDictionary(piece => piece.Key, piece =>
                    (Low: piece.Aggregate(Vector2.one * 9f, (low, i) => Vector2.Min(low, _flat[i])), High: piece.Aggregate(Vector2.one * -9f, (high, i) => Vector2.Max(high, _flat[i]))));
                var order = box.OrderByDescending(row => row.Value.High.y - row.Value.Low.y).ThenBy(row => row.Key).ToList();
                var place = new Dictionary<int, Vector2>();
                float scale = 12f;
                for (bool fits = false; !fits; scale = fits ? scale : scale * 0.985f)
                {
                    place.Clear();
                    float x = Seam, y = Seam, row = 0f;
                    fits = true;
                    foreach (var piece in order)
                    {
                        var size = (piece.Value.High - piece.Value.Low) * scale;
                        if (x + size.x + Seam > 1f) (x, y, row) = (Seam, y + row + Seam, 0f);
                        place[piece.Key] = new Vector2(x, y);
                        x += size.x + Seam;
                        row = Mathf.Max(row, size.y);
                        fits &= x <= 1f && y + size.y + Seam <= 1f;
                    }
                }
                return new Body
                {
                    Points = _points.ToArray(), Normals = _normals.ToArray(), Weights = _weights.ToArray(), Triangles = _faces.ToArray(), Stuff = _stuff.ToArray(), Joints = joints, Soles = soles,
                    Flat = _flat.Select((flat, i) => place[_pieces[i]] + (flat - box[_pieces[i]].Low) * scale).ToArray(),
                };
            }
        }
    }
}
