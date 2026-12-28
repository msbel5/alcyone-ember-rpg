using System.Collections.Generic;
using EmberCrpg.Presentation.Ember.Views;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>What only a beast does that somebody has to fight, and how eight legs and a shroud move.</summary>
    public sealed partial class RuntimeBeastBody
    {
        private static readonly Dictionary<string, Material> Eyes = new Dictionary<string, Material>();

        private SkinnedMeshRenderer _drawn;
        private MaterialPropertyBlock _dye;
        private Color _dyed = Color.white;
        private float _sees; // how far it has turned its head to the player
        private float _fallen = -1f; // from nought to one, less while it is up
        private bool _stood;
        private float _gathered, _air = -1f; // down on its legs before a leap, and how far through the air
        private ActorView _view;
        private ActorCombatFeedbackView _blows;

        /// <summary>Whether its body lies on the ground.</summary>
        public bool Lies => IsShown && _fallen >= 1f;

        private static bool Glows(string kind) => kind == "wolf" || kind == "spider" || kind == "ghost";

        private static Material EyesOf(string kind)
        {
            if (Eyes.TryGetValue(kind, out var known) && known != null) return known;
            var glow = new Material(Shader.Find("Sprites/Default")) { name = kind + " eyes", hideFlags = HideFlags.DontSave, color = BeastSculptor.EyesOf(kind), renderQueue = (int)RenderQueue.Transparent + 1 }; // in the dark one sees them first
            return Eyes[kind] = glow;
        }

        // How far it is stretched out in the air. While it flies its legs do not run.
        private float Leapt(ref float gone)
        {
            if (!_foe) return 0f;
            if (_view == null) (_view, _blows) = (GetComponent<ActorView>(), GetComponent<ActorCombatFeedbackView>());
            _gathered = Mathf.MoveTowards(_gathered, _blows != null && _blows.Crouches && (_view == null || _view.Flight < 0f) ? 1f : 0f, Time.deltaTime * 4f);
            _air = _view != null ? _view.Flight : -1f;
            if (_air < 0f) return 0f;
            gone = 0f;
            return Mathf.Sin(Mathf.PI * Mathf.Clamp01(_air));
        }

        /// <summary>True when it has fallen and does nothing any more.</summary>
        private bool Fight(Transform eye, float gone)
        {
            var colour = ((SpriteRenderer)_figure).color;
            if (_dyed != colour)
            {
                (_dye ??= new MaterialPropertyBlock()).SetColor("_BaseColor", _dyed = colour); // red when it is struck, grey when it is dead
                _drawn.SetPropertyBlock(_dye, 0);
            }
            if (_figure.transform.up.y < 0.7f)
            {
                if (_fallen < 0f)
                {
                    _fallen = _stood ? 0f : 1f; // or it lay there before anybody came
                    _drawn.sharedMaterials = new[] { _drawn.sharedMaterial, _drawn.sharedMaterial }; // and its eyes go out
                    _drawn.SetPropertyBlock(_dye, 1);
                }
                _fallen = Mathf.MoveTowards(_fallen, 1f, Time.deltaTime * 2.6f);
                Lie(Mathf.SmoothStep(0f, 1f, _fallen));
                return true;
            }
            _stood = true;
            var to = eye.position - transform.position;
            to.y = 0f;
            if (to.magnitude < 7f && _speed < 0.5f) _turn.LookTo(Vector3.RotateTowards(_turn.Heading, to.normalized, Time.deltaTime * 5f, 0f));
            _sees = Mathf.MoveTowards(_sees, to.magnitude < 14f ? Mathf.Clamp(Vector3.SignedAngle(_turn.Heading, to, Vector3.up), -50f, 50f) : 0f, Time.deltaTime * 140f);
            return false;
        }

        // A wolf on its side, a spider on its back with its legs drawn in, and of a ghost the empty shroud.
        private void Lie(float down)
        {
            var (turn, middle, thick) = _kind == "spider" ? (new Vector3(0f, 0f, 178f), 0.42f, 0.26f) : _kind == "ghost" ? (new Vector3(-88f, 0f, 0f), 0f, 0.16f) : (new Vector3(0f, 0f, 86f), 0.62f, 0.18f);
            var ground = Quaternion.Inverse(transform.rotation) * Quaternion.LookRotation(_turn.Heading);
            var tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(turn * down), 1f);
            var heart = Vector3.up * middle;
            _stand.localRotation = ground * tilt;
            // Its middle comes down as far as it is thick, over the spot where it stood.
            _stand.localPosition = new Vector3(_figure.transform.localPosition.x, 0f, _figure.transform.localPosition.z) + (Vector3.up * Mathf.Lerp(middle, thick, down) - _stand.localRotation * heart) * _size;
            if (_kind == "ghost") _stand.localScale = new Vector3(1f + 0.25f * down, 1f - 0.12f * down, 1f - 0.55f * down) * _size;
            _bones[BeastSculptor.Back].localPosition = _body.Joints[BeastSculptor.Back];
            _bones[BeastSculptor.Back].localRotation = Quaternion.identity;
            _bones[BeastSculptor.Neck].localRotation = Quaternion.Euler(_kind == "wolf" ? 14f * down : 0f, 0f, 0f);
            for (int leg = 0; leg < _body.Soles.Length; leg++)
            {
                int hip = BeastSculptor.FirstLeg + leg * 2;
                if (_kind == "spider")
                {
                    // The knees fall out to the sides, and the feet meet over the belly.
                    var aside = (_body.Soles[leg] - Vector3.forward * 0.07f).normalized;
                    Reach(leg, Vector3.Lerp(_body.Soles[leg] - _body.Joints[hip], (Vector3.down - aside * (0.02f + 0.045f * (leg * 3 % 8))) * 0.41f, down), Vector3.Slerp(Vector3.up, aside, down));
                    continue;
                }
                _bones[hip].localRotation = Quaternion.Euler((leg < 2 ? 16f : -14f) * down, 0f, (leg % 2 == 0 ? 4f : -7f) * down);
                _bones[hip + 1].localRotation = Quaternion.Euler((leg < 2 ? -30f : 26f) * down, 0f, 0f);
            }
        }

        // A leg that goes out to the side: over the knee, which stands off that way from the line between hip and foot.
        private void Reach(int leg, Vector3 foot, Vector3 bends)
        {
            int hip = BeastSculptor.FirstLeg + leg * 2;
            Vector3 thigh = _body.Joints[hip + 1] - _body.Joints[hip], shin = _body.Soles[leg] - _body.Joints[hip + 1];
            float upper = thigh.magnitude, lower = shin.magnitude, far = Mathf.Clamp(foot.magnitude, Mathf.Abs(upper - lower) + 0.005f, upper + lower - 0.001f);
            Vector3 ahead = foot.normalized, over = Vector3.ProjectOnPlane(bends, ahead).normalized;
            float cos = Mathf.Clamp((upper * upper + far * far - lower * lower) / (2f * upper * far), -1f, 1f);
            Vector3 up = ahead * cos + over * Mathf.Sqrt(1f - cos * cos), down = (ahead * far - up * upper) / lower;
            Quaternion rests = Quaternion.LookRotation(thigh, Vector3.Cross(thigh, shin)), goes = Quaternion.LookRotation(up, Vector3.Cross(up, down));
            var turned = goes * Quaternion.Inverse(rests);
            _bones[hip].localRotation = turned;
            _bones[hip + 1].localRotation = Quaternion.Inverse(turned) * Quaternion.LookRotation(down, Vector3.Cross(up, down)) * Quaternion.Inverse(Quaternion.LookRotation(shin, Vector3.Cross(thigh, shin)));
        }

        // Nobody walks under a shroud. It hangs in the air, its hem trails behind it, and it bends to whoever it looks at.
        private void Float()
        {
            float time = Time.time + _odd, trails = Mathf.Clamp01(_speed / 2.5f);
            _bones[BeastSculptor.Back].localPosition = _body.Joints[BeastSculptor.Back] + Vector3.up * (0.05f + 0.045f * Mathf.Sin(time * 1.4f) - 0.12f * _gathered);
            _bones[BeastSculptor.Back].localRotation = Quaternion.Euler(3f + 9f * trails + 1.5f * Mathf.Sin(time * 0.9f) - 16f * _gathered + (_air >= 0f ? 34f * Mathf.Sin(Mathf.PI * _air) : 0f), 0f, 2.5f * Mathf.Sin(time * 0.7f)); // it draws back before it sweeps in
            _bones[BeastSculptor.Neck].localRotation = Quaternion.Euler(4f * Mathf.Sin(time * 0.8f), _sees * 0.8f, 5f * Mathf.Sin(time * 0.6f));
            for (int leg = 0; leg < _body.Soles.Length; leg++)
            {
                float wind = (Mathf.PerlinNoise(time * 0.8f, leg * 7.3f) - 0.5f) * 2f, across = (Mathf.PerlinNoise(leg * 5.1f, time * 0.7f) - 0.5f) * 2f;
                _bones[BeastSculptor.FirstLeg + leg * 2].localRotation = Quaternion.Euler(10f * wind + 24f * trails, 0f, 8f * across);
                _bones[BeastSculptor.FirstLeg + leg * 2 + 1].localRotation = Quaternion.Euler(16f * wind + 26f * trails, 0f, 12f * across);
            }
        }
    }
}
