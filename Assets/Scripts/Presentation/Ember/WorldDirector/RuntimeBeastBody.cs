using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// An animal in the round in place of its drawn figure, for whoever wants it and stands near, and so a wolf, a spider and a ghost
    /// that somebody has to fight. It changes the picture and nothing else: where the animal is, what it does and who may touch it is
    /// settled where it always was. As long as there is no body or no coat, and wherever one cannot be made, the figure stays.
    /// </summary>
    [DefaultExecutionOrder(60)] // after everybody who moves the picture
    public sealed partial class RuntimeBeastBody : MonoBehaviour
    {
        private const float Near = 16f, Far = 19f;
        // A foot stands for six tenths of a stride, and as the body passes over it, it stays where it was set down.
        private const float Stands = 0.6f, Lift = 0.125f, GoatLeg = 0.56f;
        // Hind left, hind right, front left, front right. Those across from each other go nearly together, and of eight legs every other one.
        private static readonly float[] Turn = { 0f, 0.5f, 0.6f, 0.1f }, EightTurns = { 0f, 0.5f, 0.53f, 0.03f, 0.06f, 0.56f, 0.59f, 0.09f };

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
        private float _stride, _speed, _lift, _slope, _slopeNow, _nextFeel, _odd, _size = 1f, _leg;
        private bool _failed, _foe;

        public bool IsShown => _stand != null && _stand.gameObject.activeSelf;
        public int Faces => IsShown ? _body.Triangles.Length / 3 : 0;
        /// <summary>Where that hoof is now, for whoever wants to know whether it slides.</summary>
        public Vector3 HoofAt(int leg)
        {
            var knee = _bones[BeastSculptor.FirstLeg + leg * 2 + 1];
            return knee.TransformPoint(_body.Soles[leg] - _body.Joints[BeastSculptor.FirstLeg + leg * 2 + 1]);
        }

        /// <param name="size">Times the size its kind is made in.</param>
        /// <param name="foe">It fights: it keeps its eyes on the player, is red when it is struck, and one day it lies there.</param>
        public static void On(GameObject animal, Renderer figure, BeastTurn turn, string kind, int coat, float size = 1f, bool foe = false)
        {
            var body = animal.AddComponent<RuntimeBeastBody>();
            (body._figure, body._turn, body._kind, body._coat, body._size, body._foe) = (figure, turn, kind, coat, size, foe);
            (body._last, body._odd, body._stride) = (animal.transform.position, coat * 7.3f, coat * 0.37f);
        }

        private void LateUpdate()
        {
            bool wanted = RuntimePlayerSettings.AnimalsInTheRound && !_failed;
            _turn.Coat = wanted ? _coat : 0;
            var eye = UnityEngine.Camera.main;
            float away = eye != null ? Vector3.Distance(eye.transform.position, transform.position) : float.MaxValue;
            bool shown = wanted && away < (IsShown ? Far : Near) * (_foe ? 1.4f : 1f) && IsMade();
            if (shown != IsShown)
            {
                _stand.gameObject.SetActive(shown);
                _figure.enabled = !shown;
            }
            var way = transform.position - _last;
            way.y = 0f;
            _last = transform.position;
            if (!shown) return;
            float gone = way.magnitude < 2f ? way.magnitude : 0f; // further than that it was set down, not walking
            if (_foe && Fight(eye.transform, gone)) return;
            Walk(gone / _size);
            if (_foe && _blows != null)
            {
                var motion = _blows.AttackPose;
                if (_drawn.sharedMesh.blendShapeCount > 0)
                    _drawn.SetBlendShapeWeight(0, (motion.Move == Simulation.Combat.FoeMove.Touch ? motion.Stretch : motion.Gather) * 100f);
                if (_kind == "spider")
                    for (int i = 0; i < _body.Soles.Length; i++)
                    {
                        int hip = BeastSculptor.FirstLeg + i * 2;
                        if (_body.Joints[hip].z > 0f)
                            _bones[hip].localRotation *= Quaternion.Euler(-28f * motion.Gather, 0f, 0f);
                    }
            }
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
                    Coats[(_kind, _coat)] = coat = new Coat { Work = Task.Run(() => BeastSculptor.CoatOf(_kind, _body, _coat)), Fur = RuntimePelt.For(_kind, _coat) };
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
            if (coat.Skin.HasProperty("_Smoothness")) coat.Skin.SetFloat("_Smoothness", _kind == "spider" ? 0.35f : 0.06f);
            if (_kind == "ghost") Veil(coat.Skin);
        }

        // One sees through it, and not into it: what is behind its own front stays hidden.
        private static void Veil(Material skin)
        {
            skin.SetFloat("_Surface", 1f);
            skin.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            skin.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            skin.SetFloat("_ZWrite", 1f);
            skin.renderQueue = (int)RenderQueue.Transparent;
        }

        private static Mesh Shape(string kind, BeastSculptor.Body body)
        {
            var mesh = new Mesh { name = kind + " body", hideFlags = HideFlags.DontSave, vertices = body.Points, normals = body.Normals, uv = body.Flat, triangles = body.Triangles, boneWeights = body.Weights };
            if (Glows(kind)) // its eyes are a piece of their own
            {
                mesh.subMeshCount = 2;
                for (int part = 0; part < 2; part++)
                    mesh.SetTriangles(Enumerable.Range(0, body.Triangles.Length).Where(i => body.Stuff[body.Triangles[i]] == 3 == (part == 1)).Select(i => body.Triangles[i]).ToArray(), part);
            }
            mesh.bindposes = body.Joints.Select(joint => Matrix4x4.Translate(-joint)).ToArray();
            if (kind == "ghost" || kind == "wolf")
                mesh.AddBlendShapeFrame("Attack", 100f,
                    body.Points.Select(point => kind == "ghost" ? BeastAttackPose.Sleeve(point) : BeastAttackPose.Jaw(point)).ToArray(), null, null);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Assemble(Mesh shape, Material skin)
        {
            _bones = Rig(transform, shape, skin, _body.Joints, BeastSculptor.FirstLeg);
            _stand = _bones[0].parent;
            _stand.localScale = Vector3.one * _size;
            _leg = _body.Soles.Length > 0 ? _body.Joints[BeastSculptor.FirstLeg].y : GoatLeg;
            _drawn = _stand.GetComponent<SkinnedMeshRenderer>();
            if (Glows(_kind)) _drawn.sharedMaterials = new[] { skin, EyesOf(_kind) };
            if (_kind == "ghost") _drawn.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Hangs a body on its bones. The first is the back and carries the others, and every leg has two, a hip and a knee.</summary>
        /// <param name="chest">The bone that head and arms hang on, or less than nought where all of them hang on the trunk.</param>
        internal static Transform[] Rig(Transform on, Mesh shape, Material skin, Vector3[] joints, int firstLeg, int chest = -1)
        {
            var stand = new GameObject("Body").transform;
            stand.SetParent(on, worldPositionStays: false);
            var bones = new Transform[joints.Length];
            for (int i = 0; i < bones.Length; i++) bones[i] = new GameObject("Bone " + i).transform;
            for (int i = 0; i < bones.Length; i++)
            {
                bool knee = i >= firstLeg && i != chest && (i - firstLeg) % 2 == 1;
                int above = knee ? i - 1 : chest > 0 && i != chest && (i < firstLeg || i >= firstLeg + 4) ? chest : 0;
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
            float leapt = Leapt(ref gone), pitch = leapt > 0f ? Mathf.Lerp(-13f, 11f, _air) : 5f * _gathered;
            float speed = gone / Mathf.Max(0.001f, Time.deltaTime), goats = _leg / GoatLeg;
            _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-6f * Time.deltaTime));
            float cycle = Mathf.Max(goats * Mathf.Lerp(0.62f, 1f, (_speed / goats - 0.8f) / 1.4f), _speed / 7f); // it takes longer steps when it runs, and no more than seven a second
            float reach = Mathf.Min(cycle * Stands, _leg * 1.15f);
            _stride += gone / cycle;
            _lift = Mathf.MoveTowards(_lift, gone > 0.0002f ? 1f : 0f, Time.deltaTime * 7f); // when it stops, only the feet that are in the air come down
            _stand.localPosition = new Vector3(_figure.transform.localPosition.x, 0f, _figure.transform.localPosition.z); // it lunges with its picture
            _stand.localRotation = Quaternion.Inverse(transform.rotation) * Quaternion.LookRotation(_turn.Heading) * Quaternion.Euler(Slope() + pitch, 0f, 0f);
            if (_kind == "ghost") { Float(); return; }
            int legs = _body.Soles.Length;
            var turns = legs == 4 ? Turn : EightTurns;

            // As far as its feet are apart the back is lower, and that bends the knees.
            var joints = _body.Joints;
            float drop = 0f;
            for (int leg = 0; leg < legs && legs == 4; leg++) // of eight, every knee is bent as it is
            {
                var rest = _body.Soles[leg] - joints[BeastSculptor.FirstLeg + leg * 2];
                float half = reach / 2f + Mathf.Abs(rest.z), length = rest.magnitude;
                drop = Mathf.Max(drop, -rest.y - Mathf.Sqrt(Mathf.Max(0.03f * length * length, length * length - half * half)));
            }
            drop += (0.007f + 0.3f * _gathered) * _leg; // it goes down on its legs before a leap
            float beat = _stride * Mathf.PI * 2f;
            _bones[BeastSculptor.Back].localPosition = joints[BeastSculptor.Back] + Vector3.down * drop;
            _bones[BeastSculptor.Back].localRotation = Quaternion.Euler(0f, 1.3f * Mathf.Sin(beat) * _lift, 1.6f * Mathf.Cos(beat) * _lift);
            float idle = 1f - _lift, look = (Mathf.PerlinNoise(Time.time * 0.17f, _odd) - 0.5f) * 60f, nod = Mathf.PerlinNoise(_odd, Time.time * 0.13f);
            _bones[BeastSculptor.Neck].localRotation = _foe ? Quaternion.Euler(2.5f * Mathf.Sin(beat * 2f) * _lift, _sees * (legs == 4 ? 1f : 0.3f), 0f)
                : Quaternion.Euler(2.5f * Mathf.Sin(beat * 2f) * _lift + Mathf.Max(0f, nod - 0.55f) * 70f * idle, look * idle * 0.6f, 0f);
            _bones[BeastSculptor.Tail].localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 11f) * 22f * Mathf.Clamp01(Mathf.PerlinNoise(Time.time * 0.5f, _odd + 9f) * 5f - 3f), 0f);

            for (int leg = 0; leg < legs; leg++)
            {
                int hip = BeastSculptor.FirstLeg + leg * 2;
                float t = Mathf.Repeat(_stride + turns[leg], 1f), swing = (t - Stands) / (1f - Stands);
                float ahead = t < Stands ? 0.5f - t / Stands : Mathf.SmoothStep(0f, 1f, swing) - 0.5f, up = t < Stands ? 0f : Lift * _leg * Mathf.Sin(Mathf.PI * swing) * _lift;
                if (legs == 4 && leapt > 0f) (ahead, up) = (Mathf.Lerp(ahead, (leg < 2 ? -0.62f : 0.55f) * _leg / Mathf.Max(0.01f, reach), leapt), 0.2f * _leg * leapt); // stretched out in the air
                // The foot belongs to the ground, not to the back that sways above it.
                var foot = _bones[BeastSculptor.Back].InverseTransformPoint(_stand.TransformPoint(_body.Soles[leg] + new Vector3(0f, up, ahead * reach))) - (joints[hip] - joints[BeastSculptor.Back]);
                if (legs > 4) { Reach(leg, foot, Vector3.up); continue; }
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
            float all = upper + lower, far = Mathf.Clamp(to.magnitude, 0.1f * all, 0.9996f * all);
            float Angle(float a, float b, float across) => Mathf.Acos(Mathf.Clamp((a * a + b * b - across * across) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
            turn = Vector2.SignedAngle(hangs, to) + knee * Angle(upper, far, lower);
            fold = -knee * (180f - Angle(upper, lower, far));
        }

        // Its back lies as the ground does between its front and its hind feet.
        private float Slope()
        {
            if (_leg < 0.1f) return 0f; // a rat is no longer than a stone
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
