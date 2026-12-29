using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.Quest;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// The light that falls on the picture of a person or an animal. Those are drawn unlit, so this looks at what shines round
    /// them: the sky, the sun where no roof is over them, and every lamp, fire or lantern near enough that no wall hides. The
    /// picture takes that colour and stays as solid as it was, so in the dark somebody is dark and not thin air.
    /// </summary>
    public sealed class RuntimeFigureLight : MonoBehaviour
    {
        private const float Pause = 0.15f, LampsAnew = 0.5f, Chest = 0.9f, FromTheSky = 1.25f, FromTheSun = 0.55f, FromALamp = 0.7f;
        private static readonly int Tint = Shader.PropertyToID("_Color");
        private static readonly List<Light> Lamps = new List<Light>();
        private static Light _sun;
        private static float _lampsAt = -1f;

        private Renderer _picture;
        private Transform _feet;
        private MaterialPropertyBlock _block;
        private Color _goal = Color.white, _shown = Color.clear;
        private float _next;

        /// <summary>The sun, or the moon at night. Null under the earth.</summary>
        internal static Light Sun
        {
            get
            {
                LookForLamps();
                return _sun;
            }
        }

        /// <summary>What the picture is multiplied with now.</summary>
        public Color Shade => _shown;

        /// <param name="feet">Stands where the figure stands, whichever way its picture turns or lies.</param>
        public static RuntimeFigureLight On(Renderer picture, Transform feet)
        {
            var light = picture.gameObject.AddComponent<RuntimeFigureLight>();
            (light._picture, light._feet, light._block) = (picture, feet, new MaterialPropertyBlock());
            light._next = Time.time + Random.value * Pause; // not all of them in one picture
            if (picture is SpriteRenderer figure) RuntimeFigureShadow.Of(figure, feet);
            return light;
        }

        private void LateUpdate()
        {
            if (Time.time >= _next)
            {
                _next = Time.time + Pause;
                _goal = At(_feet.position + Vector3.up * Chest, _feet);
            }
            if (_shown.a > 0f && Mathf.Abs(_shown.r - _goal.r) + Mathf.Abs(_shown.g - _goal.g) + Mathf.Abs(_shown.b - _goal.b) < 0.01f) return;
            _shown = _shown.a > 0f ? Color.Lerp(_shown, _goal, 1f - Mathf.Exp(-9f * Time.deltaTime)) : _goal;
            _picture.GetPropertyBlock(_block);
            _block.SetColor(Tint, _shown);
            _picture.SetPropertyBlock(_block);
        }

        /// <summary>What the sky and the sun give that spot, without any lamp.</summary>
        public static Color Daylight(Vector3 spot)
        {
            LookForLamps();
            var light = RenderSettings.ambientLight * FromTheSky;
            if (_sun != null && !Physics.Raycast(spot, Vector3.up, 20f, ~(1 << 2), QueryTriggerInteraction.Ignore)) light += _sun.color * (_sun.intensity * FromTheSun);
            return light;
        }

        /// <summary>The light on that spot, from black to white. It is always opaque.</summary>
        internal static Color At(Vector3 spot, Transform self = null)
        {
            var light = Daylight(spot);
            foreach (var lamp in Lamps)
            {
                if (lamp == null || !lamp.isActiveAndEnabled) continue;
                var from = lamp.transform.position;
                float metres = (from - spot).sqrMagnitude, far = metres / (lamp.range * lamp.range);
                if (far >= 1f || IsHidden(from, spot, self)) continue;
                far = 1f - far * far;
                light += lamp.color * (lamp.intensity * FromALamp * far * far / Mathf.Max(0.6f, metres)); // as it falls on a wall that far away
            }
            return new Color(Mathf.Clamp01(light.r), Mathf.Clamp01(light.g), Mathf.Clamp01(light.b), 1f);
        }

        // A wall or a shut door stops the light of a lamp. A person in between does not.
        private static bool IsHidden(Vector3 from, Vector3 to, Transform self)
            => Physics.Linecast(from, to, out var hit, ~(1 << 2), QueryTriggerInteraction.Ignore) && (self == null || !hit.transform.IsChildOf(self))
                && hit.collider.GetComponentInParent<ActorView>() == null && !(hit.collider is CharacterController);

        private static void LookForLamps()
        {
            if (Time.time < _lampsAt && Time.time > _lampsAt - LampsAnew * 2f) return;
            _lampsAt = Time.time + LampsAnew;
            Lamps.Clear();
            _sun = null;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional) _sun = light;
                else if (light.cullingMask != 1 << RuntimeLantern.HandLayer) Lamps.Add(light);
        }
    }

    /// <summary>The lantern of the guard who has the watch tonight. It hangs from the fist in their picture, whichever way that turns.</summary>
    [DefaultExecutionOrder(70)] // after RuntimeFigureBody has posed the hand
    public sealed class RuntimeWatchLantern : MonoBehaviour
    {
        private const float Pause = 1f, Ring = 0.262f, LightAt = 1.35f; // from the foot of a lantern to its ring, and how high a light has to be so as not to burn a hole into the ground

        // Where the fist is in each picture of a guard, in parts of their height: aside from where they stand, and up from their middle.
        private static readonly Dictionary<string, Vector2> Fists = new Dictionary<string, Vector2>
        {
            ["art_guard_watchman"] = new Vector2(0.173f, 0.349f), // round the staff
            ["art_knight"] = new Vector2(0.166f, -0.042f),
        };

        /// <summary>The name of the figure this guard wears.</summary>
        public string Look { get; private set; }

        private ActorId _guard;
        private SpriteRenderer _picture;
        private Sprite _source;
        private Vector2 _fist;
        private GameObject _lantern;
        private Transform _light;
        private float _next;

        public static void On(GameObject figure, SpriteRenderer picture, string look, ActorId guard)
        {
            var watch = figure.AddComponent<RuntimeWatchLantern>();
            (watch.Look, watch._picture, watch._guard) = (look, picture, guard);
            watch._source = picture.sprite;
            watch._fist = Fists.TryGetValue(look, out var known) ? known : Hip;
        }

        private static readonly Vector2 Hip = new Vector2(0.16f, -0.05f);
        private float High => _picture.bounds.center.y + _fist.y * _picture.bounds.size.y;

        private void LateUpdate()
        {
            // A new local painting does not inherit the old watchman's raised staff.
            if (_picture.sprite != _source) _fist = Hip;
            if (Time.time >= _next && EmberDomainAdapterLocator.Current is DomainSimulationAdapter game)
            {
                _next = Time.time + Pause;
                bool has = game.World.Actors.TryGet(_guard, out var guard) && guard.IsAlive && NightWatch.HasLantern(game.World, guard, game.World.Time);
                if (has && _lantern == null)
                {
                    _lantern = RuntimeGoods.Build(transform, EmberCrpg.Simulation.Inventory.WorldItemCatalog.LanternTemplateId);
                    _lantern.name = "WatchLantern";
                    foreach (var body in _lantern.GetComponentsInChildren<Collider>()) body.enabled = false;
                    RuntimeLantern.On(_lantern.transform, 2.5f, raised: Mathf.Max(0.05f, LightAt - (High - transform.position.y - Ring)));
                    _light = _lantern.GetComponentInChildren<Light>().transform;
                }
                else if (!has && _lantern != null)
                {
                    Destroy(_lantern);
                    _lantern = null;
                }
            }
            var eye = UnityEngine.Camera.main;
            if (_lantern == null || eye == null) return;
            var to = eye.transform.position - transform.position;
            to.y = 0f;
            to = to.sqrMagnitude > 0.01f ? to.normalized : Vector3.forward;
            // Fist offsets use the source picture's right. A posed body supplies its own hand.
            if (TryGetComponent<RuntimeFigureBody>(out var round) && round.TryFind(_fist, out var fist))
            {
                fist.y -= Ring;
                _light.position = new Vector3(fist.x, transform.position.y + LightAt, fist.z) + round.Heading * 0.6f; // a hand's breadth from the chest it would burn a hole into that as well
            }
            else
            {
                fist = transform.position + Vector3.Cross(to, Vector3.up) * (_fist.x * _picture.bounds.size.y) + to * 0.09f;
                fist.y = High - Ring;
            }
            _lantern.transform.position = fist;
        }
    }
}
