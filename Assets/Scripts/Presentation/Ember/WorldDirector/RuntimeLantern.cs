using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Inventory;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>The flame of a lantern and the light that falls from it, wherever the lantern is.</summary>
    public sealed class RuntimeLantern : MonoBehaviour
    {
        private const float Wick = 0.1f, Pause = 0.3f, UnderTheSun = 0.05f;
        private Light _light;
        private float _strength, _next;

        /// <summary>What is held before the eye is on the layer of the player's own body, and the light for the land leaves that layer out.</summary>
        internal const int HandLayer = 2;

        /// <param name="raised">Metres over the flame from which the light falls. From the flame itself it would burn a hole into the ground
        /// beside it.</param>
        public static RuntimeLantern On(Transform lantern, float strength = 4f, float raised = 0.7f)
        {
            var flame = new GameObject("LanternFlame");
            flame.transform.SetParent(lantern, worldPositionStays: false);
            flame.transform.localPosition = Vector3.up * Wick;
            var glow = new RuntimeBoxBatch();
            glow.Add("Flame", Vector3.zero, new Vector3(0.05f, 0.075f, 0.05f), RuntimeMaterialPalette.Glow(new Color(1f, 0.82f, 0.45f)), solid: false);
            glow.Build(flame.transform);
            var lamp = flame.AddComponent<RuntimeLantern>();
            (lamp._light, lamp._strength) = (Shine(flame, "LanternLight", Vector3.up * raised, strength, 17f, ~(1 << HandLayer)), strength);
            return lamp;
        }

        // By day a lamp adds next to nothing to the sun. At full strength it burnt a white hole into the ground at noon.
        private void Update()
        {
            if (Time.time < _next) return;
            _next = Time.time + Pause;
            _light.intensity = _strength * Mathf.Lerp(1f, UnderTheSun, Mathf.InverseLerp(0.25f, 0.9f, RuntimeFigureLight.Daylight(transform.position).grayscale));
        }

        internal static Light Shine(GameObject from, string name, Vector3 at, float strength, float range, int layers)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(from.transform, worldPositionStays: false);
            light.transform.localPosition = at;
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.52f);
            light.range = range;
            light.intensity = strength;
            light.shadows = LightShadows.None;
            light.cullingMask = layers;
            light.renderMode = LightRenderMode.ForcePixel; // a piece of land takes four lamps, and this is always one of them
            return light;
        }

        public bool Burns
        {
            get => gameObject.activeSelf;
            set { if (gameObject.activeSelf != value) gameObject.SetActive(value); }
        }
    }

    /// <summary>The lantern in the player's left hand. The world says whether there is one and whether it burns, and nothing here
    /// remembers it, so the hand, the pack and the light always agree.</summary>
    public sealed class RuntimeLanternView : MonoBehaviour
    {
        private GameObject _hand;
        private RuntimeLantern _flame;

        public bool IsHeld => _hand != null;

        private void Update()
        {
            var world = (EmberDomainAdapterLocator.Current as DomainSimulationAdapter)?.World;
            bool held = world != null && LanternRules.InHand(world) != null;
            if (held != (_hand != null))
            {
                if (held) TakeUp();
                else Destroy(_hand);
                if (!held) _hand = null;
            }
            if (_hand != null) _flame.Burns = LanternRules.Burns(world);
        }

        private void TakeUp()
        {
            var eye = GetComponentInChildren<UnityEngine.Camera>();
            _hand = new GameObject("LeftHand");
            _hand.transform.SetParent(eye != null ? eye.transform : transform, worldPositionStays: false);
            _hand.transform.localPosition = new Vector3(-0.52f, -0.42f, 0.82f);
            _hand.transform.localRotation = Quaternion.Euler(0f, 22f, 0f);
            _flame = RuntimeLantern.On(RuntimeGoods.Build(_hand.transform, WorldItemCatalog.LanternTemplateId).transform, 7.5f, 0.3f);
            RuntimeLantern.Shine(_flame.gameObject, "HandLight", new Vector3(0.4f, 0.3f, -0.3f), 0.3f, 1.7f, 1 << RuntimeLantern.HandLayer);
            var fist = new RuntimeBoxBatch();
            var glove = RuntimeMaterialPalette.Solid(new Color(0.45f, 0.31f, 0.19f));
            fist.Add("Fist", Vector3.zero, new Vector3(0.05f, 0.045f, 0.075f), glove, solid: false);
            fist.Add("Thumb", new Vector3(0.012f, 0.026f, 0.018f), new Vector3(0.022f, 0.02f, 0.045f), glove, solid: false);
            var cloth = RuntimeMaterialPalette.Solid(new Color(0.30f, 0.27f, 0.24f));
            fist.Add("Cuff", new Vector3(0f, -0.004f, -0.075f), new Vector3(0.06f, 0.056f, 0.09f), cloth, solid: false);
            fist.Add("Sleeve", new Vector3(0f, -0.006f, -0.4f), new Vector3(0.078f, 0.074f, 0.6f), cloth, solid: false); // on out of the picture, or it is an arm without a body
            var wrist = new GameObject("Wrist");
            wrist.transform.SetParent(_hand.transform, worldPositionStays: false);
            wrist.transform.localPosition = new Vector3(0f, 0.262f, 0f);
            wrist.transform.localRotation = Quaternion.Euler(-32f, 8f, 0f); // from below and behind
            fist.Build(wrist.transform);
            foreach (var body in _hand.GetComponentsInChildren<Collider>()) body.enabled = false; // one's own hand is not in one's way
            foreach (var part in _hand.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = RuntimeLantern.HandLayer;
        }
    }
}
