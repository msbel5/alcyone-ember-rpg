using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI.Options;
using EmberCrpg.Simulation.Diagnostics;
using EmberCrpg.Simulation.Forge;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// A person in the round in place of their painted figure, for whoever wants it and stands near. The body was made out of that very
    /// picture, see <see cref="FigureForge"/>. It changes what one sees and nothing else: where a figure is, lies, falls or strikes is settled
    /// where it always was, and the body goes along with the picture. As long as there is no body the picture stays.
    /// </summary>
    [DefaultExecutionOrder(60)] // after everybody who moves the picture
    public sealed class RuntimeFigureBody : MonoBehaviour
    {
        private const float Near = 22f, Far = 26f;
        private const float Painted = 1.2f; // the painter gave them shadows already, and the sun of the world gives them its own
        // In parts of its height: how far a standing foot goes under the body, how high the other is lifted, and where the ankle is.
        private const float Reach = 0.38f, Lift = 0.05f, HemReach = 0.15f, HemLift = 0.01f, Ankle = 0.04f;

        private sealed class Made
        {
            public Task<Sculpture> Work;
            public Sculpture Body;
            public Vector3[] Joints, Soles, Ankles;
            public Mesh Shape;
            public Material Cloth;
            public float Back; // how far it reaches behind its middle, where it would lie on a bed
        }

        private static readonly Dictionary<Texture2D, Made> All = new Dictionary<Texture2D, Made>();

        private string _name;
        private SpriteRenderer _picture;
        private bool _foe, _failed;
        private Made _made;
        private Transform _stand;
        private Transform[] _bones;
        private Renderer _drawn;
        private MaterialPropertyBlock _dye;
        private Color _dyed = Color.clear;
        private Vector3 _last, _heading, _goal, _found;
        private readonly Vector3[] _goals = new Vector3[2]; // of the ankles
        private Vector2 _asked = Vector2.positiveInfinity;
        private float _tall, _stride, _speed, _goes, _drop, _look, _odd;

        public bool IsShown => _stand != null && _stand.gameObject.activeSelf;
        public int Faces => IsShown ? _made.Body.Faces.Length / 3 : 0;
        /// <summary>Whether one sees its legs. Under a robe only the hem sways.</summary>
        public bool Strides => IsShown && _made.Body.Strides;
        /// <summary>The way it looks.</summary>
        public Vector3 Heading => _heading;
        /// <summary>Where that foot is now, the left or the right, for whoever wants to know whether it slides.</summary>
        public Vector3 FootAt(int leg)
        {
            int knee = Sculpture.FirstLeg + leg * 2 + 1;
            return _bones[knee].TransformPoint(_made.Soles[leg] - _made.Joints[knee]);
        }

        /// <param name="figure">The file name of the picture.</param>
        /// <param name="tall">In metres, as the picture stands there.</param>
        public static void On(GameObject person, SpriteRenderer picture, string figure, float tall, bool foe)
        {
            var body = person.AddComponent<RuntimeFigureBody>();
            (body._picture, body._name, body._tall, body._foe) = (picture, figure, tall, foe);
            (body._last, body._dye, body._odd) = (person.transform.position, new MaterialPropertyBlock(), UnityEngine.Random.value * 90f);
            body._heading = body._goal = Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f) * Vector3.forward; // not all of them the same way before their first step
        }

        /// <summary>Where the spot of the picture is on the body now, in metres of the world. False while the picture itself is shown.</summary>
        /// <param name="spot">In parts of the figure's height: aside from where it stands, and up from its middle.</param>
        internal bool TryFind(Vector2 spot, out Vector3 at)
        {
            at = default;
            if (!IsShown) return false;
            if (_asked != spot)
            {
                var paper = _picture.sprite.rect;
                int corner = FigureSculptor.CornerAt(_made.Body, new System.Numerics.Vector2(_picture.sprite.pivot.x + spot.x * paper.height, (0.5f + spot.y) * paper.height), paper.width, paper.height);
                (_asked, _found) = (spot, Of(_made.Body.Points[corner]) - _made.Joints[Sculpture.Trunk]);
            }
            at = _bones[Sculpture.Trunk].TransformPoint(_found);
            return true;
        }

        private void LateUpdate()
        {
            var eye = UnityEngine.Camera.main;
            float away = eye != null ? Vector3.Distance(eye.transform.position, transform.position) : float.MaxValue;
            bool shown = RuntimePlayerSettings.PeopleInTheRound && !_failed && away < (IsShown ? Far : Near) && IsMade();
            if (shown != IsShown)
            {
                _stand.gameObject.SetActive(shown);
                _picture.enabled = !shown;
            }
            var way = transform.position - _last;
            way.y = 0f;
            _last = transform.position;
            if (way.magnitude > 2f) way = Vector3.zero; // it was set down there, it did not walk
            if (!shown) return;
            if (_dyed != _picture.color)
            {
                _dyed = _picture.color;
                _dye.SetColor("_BaseColor", _dyed * Painted); // its own tint, and red when it is struck
                _drawn.SetPropertyBlock(_dye);
            }
            if (_picture.transform.up.y < 0.7f)
            {
                Lie(_picture.transform);
                return;
            }
            Face(way, eye.transform);
            var at = _picture.transform.position;
            _stand.SetPositionAndRotation(new Vector3(at.x, transform.position.y, at.z), Quaternion.LookRotation(_heading));
            _stand.localScale = Vector3.one * _tall;
            Walk(way.magnitude / _tall);
        }

        // ----- Made once for everybody who has the same picture

        private bool IsMade()
        {
            try
            {
                var picture = _picture.sprite != null ? _picture.sprite.texture : null;
                if (picture == null || string.IsNullOrEmpty(_name)) return false;
                if (!All.TryGetValue(picture, out _made)) All.Add(picture, _made = new Made { Work = FigureForge.Of(_name, picture) });
                if (!_made.Work.IsCompleted) return false;
                if (_made.Shape == null) Finish(_name, _made);
                if (_stand != null) return true;
                _bones = RuntimeBeastBody.Rig(transform, _made.Shape, _made.Cloth, _made.Joints, Sculpture.FirstLeg);
                _stand = _bones[0].parent;
                _drawn = _stand.GetComponent<Renderer>();
                return true;
            }
            catch (Exception e)
            {
                _failed = true; // the picture is as good
                EmberLog.For("Figures").Info($"picture stays figure:{_name} because:{(e is AggregateException all ? all.InnerException : e)?.GetType().Name}");
                return false;
            }
        }

        private static Vector3 Of(System.Numerics.Vector3 spot) => new Vector3(spot.X, spot.Y, spot.Z);

        private static void Finish(string name, Made made)
        {
            var body = made.Body = made.Work.Result;
            made.Joints = body.Joints.Select(Of).ToArray();
            made.Soles = body.Soles.Select(Of).ToArray();
            made.Ankles = made.Soles.Select(sole => sole + Vector3.up * Ankle).ToArray();
            var behind = body.Points.Where((at, i) => at.Y > 0.4f && at.Y < 0.8f && body.Normals[i].Z < -0.5f).Select(at => -at.Z).OrderBy(far => far).ToList();
            made.Back = behind.Count == 0 ? 0.08f : behind[behind.Count / 2];

            var cloth = new Texture2D(Sculpture.Size, Sculpture.Size, TextureFormat.RGB24, mipChain: true) { name = name + " cloth", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            cloth.SetPixelData(body.Cloth, 0);
            cloth.Apply(updateMipmaps: true);
            cloth.Compress(highQuality: false);
            cloth.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            body.Cloth = null; // the card has it
            made.Cloth = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = cloth.name, mainTexture = cloth, hideFlags = HideFlags.DontSave };
            if (made.Cloth.HasProperty("_Smoothness")) made.Cloth.SetFloat("_Smoothness", 0.06f);

            made.Shape = new Mesh
            {
                name = name + " body", hideFlags = HideFlags.DontSave, vertices = body.Points.Select(Of).ToArray(), normals = body.Normals.Select(Of).ToArray(),
                uv = body.Flat.Select(on => new Vector2(on.X, on.Y)).ToArray(), triangles = body.Faces, bindposes = made.Joints.Select(joint => Matrix4x4.Translate(-joint)).ToArray(),
                boneWeights = body.Bones.Zip(body.Shares, (bone, share) => new BoneWeight
                {
                    boneIndex0 = (int)bone.X, boneIndex1 = (int)bone.Y, boneIndex2 = (int)bone.Z, boneIndex3 = (int)bone.W, weight0 = share.X, weight1 = share.Y, weight2 = share.Z, weight3 = share.W,
                }).ToArray(),
            };
            made.Shape.RecalculateBounds();
        }

        // ----- What it does

        // It looks the way it goes. Whoever is looked at from near turns round to that, and a foe keeps the player before them. The head goes ahead of the rest.
        private void Face(Vector3 way, Transform eye)
        {
            var to = eye.position - transform.position;
            to.y = 0f;
            bool meant = to.magnitude < 2.6f && Vector3.Dot(eye.forward, -to.normalized) > 0.92f || _foe && to.magnitude < 6f;
            if (meant && _speed < 0.5f && Vector3.Angle(_heading, to) > 30f) _goal = to.normalized;
            else if (way.magnitude > 0.0005f) _goal = way.normalized;
            _heading = Vector3.RotateTowards(_heading, _goal, Time.deltaTime * 6f, 0f).normalized;
            float aside = Vector3.SignedAngle(_heading, to, Vector3.up), idle = (Mathf.PerlinNoise(Time.time * 0.15f, _odd) - 0.5f) * 70f;
            _look = Mathf.MoveTowards(_look, to.magnitude < 5f && Mathf.Abs(aside) < 100f ? Mathf.Clamp(aside, -48f, 48f) : idle, Time.deltaTime * 110f);
        }

        private void Lie(Transform picture)
        {
            // On its back, with the head where the picture has it.
            float size = _picture.sprite.bounds.size.y * picture.lossyScale.y;
            _stand.localScale = Vector3.one * size;
            _stand.SetPositionAndRotation(picture.TransformPoint(_picture.sprite.bounds.center) - picture.up * (size * 0.5f) - picture.forward * (_made.Back * size), Quaternion.LookRotation(-picture.forward, picture.up));
            for (int i = 0; i < _bones.Length; i++) _bones[i].localRotation = Quaternion.identity;
            _bones[Sculpture.Trunk].localPosition = _made.Joints[Sculpture.Trunk];
            (_goes, _drop) = (0f, 0f);
        }

        /// <param name="gone">In parts of its height.</param>
        private void Walk(float gone)
        {
            _speed = Mathf.Lerp(_speed, gone * _tall / Mathf.Max(0.001f, Time.deltaTime), 1f - Mathf.Exp(-8f * Time.deltaTime));
            bool strides = _made.Body.Strides;
            float runs = Mathf.Clamp01((_speed - 1.6f) / 1.8f), stands = Mathf.Lerp(0.6f, 0.42f, runs), reach = strides ? Reach : HemReach; // who runs is in the air for longer
            _stride += gone / (reach / stands);
            _goes = Mathf.MoveTowards(_goes, gone > 0.0001f ? 1f : 0f, Time.deltaTime * 6f);

            Vector3[] joints = _made.Joints, ankles = _made.Ankles, goals = _goals;
            float drop = 0f;
            for (int leg = 0; leg < 2; leg++)
            {
                var hip = joints[Sculpture.FirstLeg + leg * 2];
                float t = Mathf.Repeat(_stride + leg * 0.5f, 1f), swing = (t - stands) / (1f - stands);
                float ahead = (swing < 0f ? 0.5f - t / stands : Mathf.SmoothStep(0f, 1f, swing) - 0.5f) * reach, up = swing < 0f ? 0f : (strides ? Lift : HemLift) * Mathf.Sin(Mathf.PI * swing);
                goals[leg] = Vector3.Lerp(ankles[leg], new Vector3(ankles[leg].x, ankles[leg].y + up, hip.z + ahead), _goes);
                if (swing >= 0f) continue;
                // As far as the foot it stands on is from under it, the hip is lower.
                float length = (ankles[leg] - hip).magnitude - 0.002f, x = goals[leg].x - hip.x, z = goals[leg].z - hip.z;
                drop = Mathf.Max(drop, hip.y - ankles[leg].y - Mathf.Sqrt(Mathf.Max(0.01f, length * length - x * x - z * z)));
            }
            _drop = Mathf.MoveTowards(_drop, drop, Time.deltaTime * 0.3f);

            float beat = _stride * Mathf.PI * 2f, breath = Mathf.Sin(Time.time * 1.6f + _odd);
            var trunk = _bones[Sculpture.Trunk];
            trunk.localPosition = joints[Sculpture.Trunk] + Vector3.down * _drop;
            trunk.localRotation = Quaternion.Euler(0.5f * breath + 5f * runs * _goes, 3.5f * Mathf.Sin(beat) * _goes, 1.2f * Mathf.Cos(beat) * _goes);
            _bones[Sculpture.Head].localRotation = Quaternion.Euler(1.2f * breath, _look, 0f);
            for (int leg = 0; leg < 2; leg++)
            {
                int hip = Sculpture.FirstLeg + leg * 2;
                // The foot belongs to the ground, not to the body that sways above it.
                var foot = trunk.InverseTransformPoint(_stand.TransformPoint(goals[leg])) - (joints[hip] - joints[Sculpture.Trunk]);
                Vector3 thigh = joints[hip + 1] - joints[hip], shin = ankles[leg] - joints[hip + 1], hangs = thigh + shin;
                float aside = foot.x - hangs.x, turn, fold = 0f;
                var goal = new Vector2(foot.z, -Mathf.Sqrt(foot.y * foot.y + aside * aside));
                if (strides) RuntimeBeastBody.Bend(new Vector2(hangs.z, hangs.y), goal, new Vector2(thigh.z, thigh.y).magnitude, new Vector2(shin.z, shin.y).magnitude, 1f, out turn, out fold);
                else turn = Vector2.SignedAngle(new Vector2(hangs.z, hangs.y), goal);
                _bones[hip].localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aside, -foot.y) * Mathf.Rad2Deg) * Quaternion.Euler(-turn, 0f, 0f);
                _bones[hip + 1].localRotation = Quaternion.Euler(-fold, 0f, 0f);
            }
        }
    }
}
