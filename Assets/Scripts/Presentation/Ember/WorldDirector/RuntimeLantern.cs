using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Inventory;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>The flame of a lantern and the light that falls from it, wherever the lantern is.</summary>
    public sealed class RuntimeLantern : MonoBehaviour
    {
        private const float GlassMiddle = 0.09f;

        public static RuntimeLantern On(Transform lantern)
        {
            var flame = new GameObject("LanternFlame");
            flame.transform.SetParent(lantern, worldPositionStays: false);
            flame.transform.localPosition = Vector3.up * GlassMiddle;
            var glow = new RuntimeBoxBatch();
            glow.Add("Flame", Vector3.zero, new Vector3(0.062f, 0.1f, 0.062f), RuntimeMaterialPalette.Glow(new Color(1f, 0.8f, 0.42f)), solid: false);
            glow.Build(flame.transform);
            var light = flame.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.82f, 0.52f);
            light.range = 12f;
            light.intensity = 2.4f;
            light.shadows = LightShadows.None;
            return flame.AddComponent<RuntimeLantern>();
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
            _hand.transform.localPosition = new Vector3(-0.36f, -0.4f, 0.66f);
            _flame = RuntimeLantern.On(RuntimeGoods.Build(_hand.transform, WorldItemCatalog.LanternTemplateId).transform);
            var arm = new RuntimeBoxBatch();
            var glove = RuntimeMaterialPalette.Solid(new Color(0.34f, 0.23f, 0.14f));
            arm.Add("Fist", Vector3.zero, new Vector3(0.075f, 0.06f, 0.085f), glove, solid: false);
            arm.Add("Sleeve", new Vector3(0f, -0.01f, -0.2f), new Vector3(0.085f, 0.085f, 0.32f), RuntimeMaterialPalette.Solid(new Color(0.24f, 0.22f, 0.2f)), solid: false);
            var wrist = new GameObject("Wrist");
            wrist.transform.SetParent(_hand.transform, worldPositionStays: false);
            wrist.transform.localPosition = new Vector3(0f, 0.262f, 0f);
            wrist.transform.localRotation = Quaternion.Euler(-24f, 24f, 0f); // from the shoulder, which is behind and below
            arm.Build(wrist.transform);
            foreach (var body in _hand.GetComponentsInChildren<Collider>()) body.enabled = false; // one's own hand is not in one's way
        }
    }
}
