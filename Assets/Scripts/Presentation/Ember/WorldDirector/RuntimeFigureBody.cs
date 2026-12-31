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
    public sealed partial class RuntimeFigureBody : MonoBehaviour
    {
        private const float Near = 22f, Far = 26f;
        // In parts of its height: how far a standing foot goes under the body, how high the other is lifted, and where the ankle is.
        private const float Reach = 0.38f, Lift = 0.05f, HemReach = 0.15f, HemLift = 0.01f, Ankle = 0.04f;
        private const float Patience = 120f; // seconds

        private sealed class Made
        {
            public Task<Sculpture> Work;
            public Sculpture Body;
            public int FaceCount, Generation;
            public Vector3[] Joints, Soles, Ankles, Hands;
            public Mesh Shape;
            public Material Cloth;
            public float PortraitYaw;
            public float Back; // how far it reaches behind its middle, where it would lie on a bed
        }

        private static readonly Dictionary<(Texture2D, string), Made> All = new();

        private string _name;
        private SpriteRenderer _picture;
        private RuntimeFigureLight _light;
        private Color _reflected;
        private bool _foe, _failed, _needsPainting, _canCommission, _willDo;
        private int _generation;
        private Made _made;
        private Transform _stand;
        private Transform[] _bones;
        private Renderer _drawn;
        private MaterialPropertyBlock _dye;
        private Color _dyed = Color.clear;
        private Vector3 _last, _heading, _goal;
        private readonly Vector3[] _goals = new Vector3[2]; // of the ankles
        private float _liftChin, _tall, _stride, _speed, _goes, _drop, _look, _odd, _asked;

        public bool IsShown => _stand != null && _stand.gameObject.activeSelf;
        public int Faces => IsShown ? _made.FaceCount : 0;
        public bool Detailed => IsShown && _fine;
        public bool FromForge => IsShown && _made.Body != null;
        private bool _fine;
        private Views.ActorView _actor;
        private int _lanternHand = -1;
        private int _lastGrasp;
        private float _sit, _work;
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
        /// <param name="willDo">Whether the picture is good enough for a body when nobody paints a better one.</param>
        public static void On(GameObject person, SpriteRenderer picture, string figure, float tall, bool foe, bool needsPainting = false, bool willDo = false)
        {
            if (picture.TryGetComponent<Views.CameraFacingBillboard>(out var facing)) facing.PreservePictureSide = true;
            var body = person.AddComponent<RuntimeFigureBody>();
            // The library lookup can return a sketch before the disk read completes.
            // Do not sculpt it while the actual painting is still on its way.
            (body._canCommission, body._willDo) = (needsPainting, willDo);
            body._needsPainting = needsPainting || LocalFigureSprites.Pending(figure);
            body._light = picture.GetComponent<RuntimeFigureLight>();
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
            // A figure facing us has its local -X on the right of the source picture.
            _lanternHand = spot.x < 0f ? 1 : 0;
            _lastGrasp = Time.frameCount;
            // The watchman's high grasp follows the upright staff, and that goes with the chest.
            bool raised = spot.y > 0.3f;
            int bone = raised ? Sculpture.Chest : _made.Body.Swings[_lanternHand] ? Sculpture.FirstArm + 2 * _lanternHand + 1 : Sculpture.Trunk;
            at = _bones[bone].TransformPoint((raised ? new Vector3(-spot.x, 0.5f + spot.y, 0f) : _made.Hands[_lanternHand]) - _made.Joints[bone]);
            return true;
        }

        private void LateUpdate()
        {
            var eye = UnityEngine.Camera.main;
            float away = eye != null ? Vector3.Distance(eye.transform.position, transform.position) : float.MaxValue;
            _fine = away < (_fine ? Far : Near);
            if (_needsPainting && eye != null) TryPainting();
            bool shown = eye != null && !_needsPainting && RuntimePlayerSettings.PeopleInTheRound &&
                SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null && IsMade();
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
            if (_drawn.isVisible) PeopleBudget.Seen();
            // The same sky, lamps and occlusion must reach both versions of the painting.
            Color reflected = _light != null ? _light.Shade : RuntimeFigureLight.Daylight(transform.position);
            if (_dyed != _picture.color || reflected != _reflected)
            {
                _dyed = _picture.color;
                _reflected = reflected;
                _dye.SetColor("_BaseColor", _dyed * reflected); // its own tint, and red when it is struck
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
            Pose();
        }

        // ----- Made once for everybody who has the same picture

        // Older art without generation metadata remains a sketch until the local painter accepts a full figure.
        private void TryPainting()
        {
            var painted = LocalFigureSprites.Look(_name, _canCommission && _fine && RuntimePlayerSettings.PeopleInTheRound);
            if (painted == null)
            {
                if (!_fine || _asked == 0f) _asked = Time.realtimeSinceStartup;
                bool enough = _canCommission && _willDo && (LocalFigureSprites.GaveUp(_name) || !LocalFigureSprites.HasFinePainter || StillWaits());
                _needsPainting = !enough && (_canCommission || LocalFigureSprites.Pending(_name));
                return;
            }
            _picture.sprite = painted;
            _picture.transform.localScale = Vector3.one * (_tall / painted.bounds.size.y);
            _needsPainting = false;
        }

        // Another program may hold the graphics card for the whole evening. Then the picture of the library has to do.
        private bool StillWaits()
        {
            if (Time.realtimeSinceStartup - _asked < Patience) return false;
            _asked = Time.realtimeSinceStartup;
            return ForgeLocator.PicturesWait?.Invoke() == true;
        }

        private bool IsMade()
        {
            // Only commission nearby people. Once ready, the very same rig follows them out of town.
            if (_stand != null) return true;
            if (!_fine || _picture == null || _picture.sprite == null || string.IsNullOrEmpty(_name)) return false;
            if (_generation != FigureForge.Generation)
            {
                _generation = FigureForge.Generation;
                _failed = false; // a local model pack may have been installed while the game was open
            }
            if (_failed) return false;
            try
            {
                var picture = _picture.sprite.texture;
                // A newly painted sprite faces forward even if its library sketch was turned.
                string source = picture.name.StartsWith("npc_local_", StringComparison.Ordinal) ? picture.name : _name;
                var key = (picture, source);
                if (!All.TryGetValue(key, out var next) || next.Work.IsFaulted && next.Generation != _generation)
                    All[key] = next = new Made { Work = FigureForge.Of(source, picture, LocalFigureSprites.FaceOf(picture)), Generation = _generation };
                if (!next.Work.IsCompleted) return false;
                if (next.Shape == null) Finish(source, next);

                _bones = RuntimeBeastBody.Rig(transform, next.Shape, next.Cloth, next.Joints, Sculpture.FirstLeg, Sculpture.Chest);
                _made = next;
                _stand = _bones[0].parent;
                _drawn = _stand.GetComponent<Renderer>();
                _actor = GetComponent<Views.ActorView>();
                return true;
            }
            catch (Exception e)
            {
                _failed = true;
                EmberLog.For("Figures").Info($"keeping sprite figure:{_name} reason:{e.GetBaseException().GetType().Name}");
                return false;
            }
        }

        private static Vector3 Of(System.Numerics.Vector3 spot) => new Vector3(spot.X, spot.Y, spot.Z);

        private static void Finish(string name, Made made)
        {
            made.PortraitYaw = FigureLooks.TurnedOf(name);
            var body = made.Body = made.Work.Result;
            made.Joints = body.Joints.Select(Of).ToArray();
            made.Soles = body.Soles.Select(Of).ToArray();
            made.Hands = body.Hands.Select(Of).ToArray();
            made.Ankles = made.Soles.Select(sole => sole + Vector3.up * Ankle).ToArray();
            var behind = body.Points.Where((at, i) => at.Y > 0.4f && at.Y < 0.8f && body.Normals[i].Z < -0.5f).Select(at => -at.Z).OrderBy(far => far).ToList();
            made.Back = behind.Count == 0 ? 0.08f : behind[behind.Count / 2];

            var shader = Resources.Load<Shader>("EmberPaintedFigure");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("Painted figure shader unavailable.");
            var cloth = new Texture2D(Sculpture.Wide, Sculpture.High, TextureFormat.DXT1, mipChain: true) { name = name + " cloth", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            cloth.LoadRawTextureData(body.Cloth);
            cloth.mipMapBias = -.35f;
            cloth.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            body.Cloth = null; // the card has it
            made.Cloth = new Material(shader) { name = cloth.name, mainTexture = cloth, hideFlags = HideFlags.DontSave };
            made.FaceCount = body.Faces.Length / 3;
            BuildShape(name, made);
        }

        private static void BuildShape(string name, Made made)
        {
            var body = made.Body;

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
            // Present the original three-quarter pose when addressed. Walking still follows the route.
            if (meant && _speed < .5f && to.sqrMagnitude > .001f)
            {
                to = Quaternion.Euler(0f, -_made.PortraitYaw, 0f) * to;
                _goal = to.normalized;
            }
            else if (way.magnitude > 0.0005f) _goal = way.normalized;
            _heading = Vector3.RotateTowards(_heading, _goal, Time.deltaTime * 6f, 0f).normalized;
            float aside = Vector3.SignedAngle(_heading, to, Vector3.up), idle = (Mathf.PerlinNoise(Time.time * 0.15f, _odd) - 0.5f) * 70f;
            float elevation = Mathf.Atan2(eye.position.y - transform.position.y - _tall * .88f, to.magnitude) * Mathf.Rad2Deg;
            _liftChin = Mathf.MoveTowards(_liftChin, meant ? Mathf.Clamp(elevation + 5f, -8f, 12f) : 0f, Time.deltaTime * 45f);
            _look = Mathf.MoveTowards(_look, to.magnitude < 5f && Mathf.Abs(aside) < 100f ? Mathf.Clamp(aside, -48f, 48f) : idle, Time.deltaTime * 110f);
        }

        private void Lie(Transform picture)
        {
            SetProps(null);
            _sit = _work = 0f;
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
            bool strides = Strides;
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
            // The hip goes ahead with its leg, and the shoulders go against it. So whoever has the hands in a coat walks with the arms as well.
            var trunk = _bones[Sculpture.Trunk];
            trunk.localPosition = joints[Sculpture.Trunk] + Vector3.down * _drop;
            trunk.localRotation = Quaternion.Euler(0.5f * breath + 5f * runs * _goes, 3f * Mathf.Cos(beat) * _goes, 1.2f * Mathf.Sin(beat) * _goes);
            _bones[Sculpture.Chest].localRotation = Quaternion.Euler(0.4f * breath, -10f * Mathf.Cos(beat) * _goes, 0f);
            _bones[Sculpture.Head].localRotation = Quaternion.Euler(1.2f * breath - _liftChin, _look, 0f);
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
