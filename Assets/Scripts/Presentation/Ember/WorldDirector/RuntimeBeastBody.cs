using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.Diagnostics;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// An animal in the round in place of its drawn figure, for whoever wants it and stands near. It changes the picture and
    /// nothing else: where the animal is, what it does and who may touch it is settled where it always was. As long as there
    /// is no body or no coat, and wherever one cannot be made, the figure stays.
    /// </summary>
    public sealed class RuntimeBeastBody : MonoBehaviour
    {
        private const float Near = 16f, Far = 19f;
        // A foot stands for six tenths of a stride, and as the body passes over it, it stays where it was set down.
        private const float Stands = 0.6f, Lift = 0.07f;
        // Hind left, hind right, front left, front right. Those across from each other go nearly together.
        private static readonly float[] Turn = { 0f, 0.5f, 0.6f, 0.1f };

        private static readonly Dictionary<string, Task<BeastSculptor.Body>> Bodies = new Dictionary<string, Task<BeastSculptor.Body>>();
        private static readonly Dictionary<string, Mesh> Shapes = new Dictionary<string, Mesh>();
        private static readonly Dictionary<(string Kind, int Coat), Coat> Coats = new Dictionary<(string, int), Coat>();

        private sealed class Coat
        {
            public Task<Color32[]> Work;
            public Task<Color[]> Fur;
            public Material Skin; // one for all that wear this coat
        }

        private string _kind;
        private int _coat;
        private Renderer _figure;
        private BeastTurn _turn;
        private Transform _stand;
        private Transform[] _bones;
        private BeastSculptor.Body _body;
        private Vector3 _last;
        private float _stride, _speed, _lift, _slope, _slopeNow, _nextFeel, _odd;
        private bool _failed;

        public bool IsShown => _stand != null && _stand.gameObject.activeSelf;
        public int Faces => IsShown ? _body.Triangles.Length / 3 : 0;
        /// <summary>Where that hoof is now, for whoever wants to know whether it slides.</summary>
        public Vector3 HoofAt(int leg)
        {
            var knee = _bones[BeastSculptor.FirstLeg + leg * 2 + 1];
            return knee.TransformPoint(_body.Soles[leg] - _body.Joints[BeastSculptor.FirstLeg + leg * 2 + 1]);
        }

        public static void On(GameObject animal, Renderer figure, BeastTurn turn, string kind, int coat)
        {
            if (!BeastSculptor.HasBody(kind)) return;
            var body = animal.AddComponent<RuntimeBeastBody>();
            (body._figure, body._turn, body._kind, body._coat) = (figure, turn, kind, coat);
            (body._last, body._odd, body._stride) = (animal.transform.position, coat * 7.3f, coat * 0.37f);
        }

        private void LateUpdate()
        {
            bool wanted = RuntimePlayerSettings.AnimalsInTheRound && !_failed;
            _turn.Coat = wanted ? _coat : 0;
            var eye = UnityEngine.Camera.main;
            float away = eye != null ? Vector3.Distance(eye.transform.position, transform.position) : float.MaxValue;
            bool shown = wanted && away < (IsShown ? Far : Near) && IsMade();
            if (shown != IsShown)
            {
                _stand.gameObject.SetActive(shown);
                _figure.enabled = !shown;
            }
            var way = transform.position - _last;
            way.y = 0f;
            _last = transform.position;
            if (shown) Walk(way.magnitude < 2f ? way.magnitude : 0f); // further than that it was set down, not walking
        }

        // ----- Made once for all of its kind, and coloured once for all who wear that coat

        private bool IsMade()
        {
            try
            {
                if (!Bodies.TryGetValue(_kind, out var body)) Bodies.Add(_kind, body = Task.Run(() => BeastSculptor.BodyOf(_kind)));
                if (!body.IsCompleted) return false;
                _body = body.Result;
                if (!Shapes.TryGetValue(_kind, out var shape) || shape == null) Shapes[_kind] = shape = Shape(_kind, _body);
                if (!Coats.TryGetValue((_kind, _coat), out var coat) || coat.Skin == null && coat.Work == null)
                    Coats[(_kind, _coat)] = coat = new Coat { Work = Task.Run(() => BeastSculptor.CoatOf(_kind, _body, _coat)), Fur = RuntimePelt.Of(_kind, _coat) };
                Dress(coat);
                if (coat.Skin == null) return false;
                if (_stand == null) Assemble(shape, coat.Skin);
                return true;
            }
            catch (Exception e)
            {
                _failed = true; // its figure is as good
                EmberLog.For("Beasts").Warn($"body refused kind:{_kind} because:{(e is AggregateException all ? all.InnerException : e)?.GetType().Name}");
                return false;
            }
        }

        private void Dress(Coat coat)
        {
            if (coat.Work == null && coat.Fur is { IsCompleted: true })
            {
                var fur = coat.Fur.Result;
                coat.Fur = null;
                if (fur != null) coat.Work = Task.Run(() => BeastSculptor.CoatOf(_kind, _body, _coat, fur));
            }
            if (coat.Work == null || !coat.Work.IsCompleted) return;
            var cloth = new Texture2D(BeastSculptor.Size, BeastSculptor.Size, TextureFormat.RGBA32, mipChain: true) { name = $"{_kind} coat {_coat}", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            cloth.SetPixels32(coat.Work.Result);
            coat.Work = null;
            cloth.Apply(updateMipmaps: true);
            cloth.Compress(highQuality: false);
            cloth.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            if (coat.Skin == null) coat.Skin = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = cloth.name, hideFlags = HideFlags.DontSave };
            else Destroy(coat.Skin.mainTexture);
            coat.Skin.mainTexture = cloth;
            if (coat.Skin.HasProperty("_Smoothness")) coat.Skin.SetFloat("_Smoothness", 0.06f);
        }

        private static Mesh Shape(string kind, BeastSculptor.Body body)
        {
            var mesh = new Mesh { name = kind + " body", hideFlags = HideFlags.DontSave, vertices = body.Points, normals = body.Normals, uv = body.Flat, triangles = body.Triangles, boneWeights = body.Weights };
            mesh.bindposes = body.Joints.Select(joint => Matrix4x4.Translate(-joint)).ToArray();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Assemble(Mesh shape, Material skin)
        {
            _bones = Rig(transform, shape, skin, _body.Joints, BeastSculptor.FirstLeg);
            _stand = _bones[0].parent;
        }

        /// <summary>Hangs a body on its bones. The first is the back and carries the others, and every leg has two, a hip and a knee.</summary>
        internal static Transform[] Rig(Transform on, Mesh shape, Material skin, Vector3[] joints, int firstLeg)
        {
            var stand = new GameObject("Body").transform;
            stand.SetParent(on, worldPositionStays: false);
            var bones = new Transform[joints.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                bool knee = i >= firstLeg && (i - firstLeg) % 2 == 1;
                int above = knee ? i - 1 : 0;
                bones[i] = new GameObject("Bone " + i).transform;
                bones[i].SetParent(i == 0 ? stand : bones[above], worldPositionStays: false);
                bones[i].localPosition = joints[i] - (i == 0 ? Vector3.zero : joints[above]);
            }
            var renderer = stand.gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = shape;
            renderer.bones = bones;
            renderer.rootBone = bones[0];
            renderer.sharedMaterial = skin;
            renderer.localBounds = new Bounds(shape.bounds.center - joints[0], shape.bounds.size * 1.3f);
            stand.gameObject.SetActive(false);
            return bones;
        }

        // ----- How it goes

        private void Walk(float gone)
        {
            float speed = gone / Mathf.Max(0.001f, Time.deltaTime);
            _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-6f * Time.deltaTime));
            float cycle = Mathf.Lerp(0.62f, 1f, (_speed - 0.8f) / 1.4f), reach = cycle * Stands; // it takes longer steps when it runs
            _stride += gone / cycle;
            _lift = Mathf.MoveTowards(_lift, gone > 0.0002f ? 1f : 0f, Time.deltaTime * 7f); // when it stops, only the feet that are in the air come down
            _stand.localRotation = Quaternion.Inverse(transform.rotation) * Quaternion.LookRotation(_turn.Heading) * Quaternion.Euler(Slope(), 0f, 0f);

            // As far as its feet are apart the back is lower, and that bends the knees.
            var joints = _body.Joints;
            float drop = 0f;
            for (int leg = 0; leg < 4; leg++)
            {
                var rest = _body.Soles[leg] - joints[BeastSculptor.FirstLeg + leg * 2];
                float half = reach / 2f + Mathf.Abs(rest.z), length = rest.magnitude;
                drop = Mathf.Max(drop, -rest.y - Mathf.Sqrt(Mathf.Max(0.01f, length * length - half * half)));
            }
            drop += 0.004f;
            float beat = _stride * Mathf.PI * 2f;
            _bones[BeastSculptor.Back].localPosition = joints[BeastSculptor.Back] + Vector3.down * drop;
            _bones[BeastSculptor.Back].localRotation = Quaternion.Euler(0f, 1.3f * Mathf.Sin(beat) * _lift, 1.6f * Mathf.Cos(beat) * _lift);
            float idle = 1f - _lift, look = (Mathf.PerlinNoise(Time.time * 0.17f, _odd) - 0.5f) * 60f, nod = Mathf.PerlinNoise(_odd, Time.time * 0.13f);
            _bones[BeastSculptor.Neck].localRotation = Quaternion.Euler(2.5f * Mathf.Sin(beat * 2f) * _lift + Mathf.Max(0f, nod - 0.55f) * 70f * idle, look * idle * 0.6f, 0f);
            _bones[BeastSculptor.Tail].localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 11f) * 22f * Mathf.Clamp01(Mathf.PerlinNoise(Time.time * 0.5f, _odd + 9f) * 5f - 3f), 0f);

            for (int leg = 0; leg < 4; leg++)
            {
                int hip = BeastSculptor.FirstLeg + leg * 2;
                float t = Mathf.Repeat(_stride + Turn[leg], 1f), swing = (t - Stands) / (1f - Stands);
                float ahead = t < Stands ? 0.5f - t / Stands : Mathf.SmoothStep(0f, 1f, swing) - 0.5f, up = t < Stands ? 0f : Lift * Mathf.Sin(Mathf.PI * swing) * _lift;
                // The foot belongs to the ground, not to the back that sways above it.
                var foot = _bones[BeastSculptor.Back].InverseTransformPoint(_stand.TransformPoint(_body.Soles[leg] + new Vector3(0f, up, ahead * reach))) - (joints[hip] - joints[BeastSculptor.Back]);
                var knee = joints[hip + 1] - joints[hip];
                var sole = _body.Soles[leg] - joints[hip + 1];
                float aside = foot.x - knee.x - sole.x; // the hip sways to the side, the foot does not
                Bend(new Vector2(knee.z + sole.z, knee.y + sole.y), new Vector2(foot.z, -Mathf.Sqrt(foot.y * foot.y + aside * aside)), knee.magnitude, sole.magnitude, leg < 2 ? -1f : 1f, out float turn, out float fold);
                _bones[hip].localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aside, -foot.y) * Mathf.Rad2Deg) * Quaternion.Euler(-turn, 0f, 0f);
                _bones[hip + 1].localRotation = Quaternion.Euler(-fold, 0f, 0f);
            }
        }

        // Turns a leg from where it hangs to where the foot is to stand. Seen from its right: to the front and up.
        internal static void Bend(Vector2 hangs, Vector2 to, float upper, float lower, float knee, out float turn, out float fold)
        {
            float far = Mathf.Clamp(to.magnitude, 0.05f, upper + lower - 0.0002f);
            float Angle(float a, float b, float across) => Mathf.Acos(Mathf.Clamp((a * a + b * b - across * across) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            turn = Vector2.SignedAngle(hangs, to) + knee * Angle(upper, far, lower);
            fold = -knee * (180f - Angle(upper, lower, far));
        }

        // Its back lies as the ground does between its front and its hind feet.
        private float Slope()
        {
            if (Time.time >= _nextFeel)
            {
                _nextFeel = Time.time + 0.12f;
                float Ground(float ahead) => Physics.Raycast(transform.position + _turn.Heading * ahead + Vector3.up * 0.9f, Vector3.down, out var hit, 2f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? hit.point.y : transform.position.y;
                _slope = Mathf.Clamp(Mathf.Atan2(Ground(-0.34f) - Ground(0.26f), 0.6f) * Mathf.Rad2Deg, -28f, 28f);
            }
            return _slopeNow = Mathf.MoveTowards(_slopeNow, _slope, Time.deltaTime * 60f);
        }
    }
}
