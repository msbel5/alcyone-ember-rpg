using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>What stands in open land because of the party: its fire with a bed for each of them, and the post at the
    /// road that says where it leads. Both follow the world's data, so a load finds them where they were.</summary>
    [DisallowMultipleComponent]
    public sealed class RuntimeCampView : MonoBehaviour
    {
        private GridPosition? _camp;
        private GameObject _fire;
        private float _nextLook;
        private bool _looked;

        private void Update()
        {
            if (Time.time < _nextLook || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter)) return;
            _nextLook = Time.time + 0.25f;
            if (!_looked && adapter.World.OpenLand != null && adapter.Ground != null)
            {
                _looked = true;
                if (adapter.Journey != null) Post(adapter);
            }
            if (Same(_camp, adapter.World.Camp)) return;
            _camp = adapter.World.Camp;
            if (_fire != null) Destroy(_fire);
            _fire = _camp == null ? null : Fire(adapter, _camp.Value, 1 + adapter.World.CompanionIds.Count);
        }

        private static bool Same(GridPosition? a, GridPosition? b) => a.HasValue == b.HasValue && (!a.HasValue || a.Value.Equals(b.Value));

        internal static Transform Stand(Transform land, DomainSimulationAdapter adapter, string thing, WorldSpot spot)
        {
            var (east, north) = WorldSpot.At(adapter.BillboardOriginCell()).To(spot, adapter.Overland);
            var root = new GameObject(thing).transform;
            root.position = new Vector3((float)east, adapter.HeightAt((float)east, (float)north), (float)north);
            root.SetParent(land, worldPositionStays: true); // the land may have been moved since
            return root;
        }

        private GameObject Fire(DomainSimulationAdapter adapter, GridPosition cell, int beds)
        {
            // A step beside the body, so nobody wakes up in the flames.
            var root = Stand(transform, adapter, "Camp", WorldSpot.At(cell).Moved(0d, 2d, adapter.Overland));
            Kindle(root);
            var blanket = RuntimeMaterialPalette.Solid(new Color(0.42f, 0.30f, 0.24f));
            var pillow = RuntimeMaterialPalette.Solid(new Color(0.62f, 0.56f, 0.44f));
            for (int i = 0; i < beds; i++)
            {
                float turn = 180f + (i - (beds - 1) / 2f) * 55f;
                var at = Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 0.06f, 1.9f);
                Part(root, "BedRoll", at, new Vector3(0.75f, 0.09f, 1.8f), turn, blanket);
                Part(root, "Pillow", at + Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 0.09f, 0.7f), new Vector3(0.5f, 0.1f, 0.3f), turn, pillow);
            }
            Debug.Log($"[OpenLand] the camp stands at {WorldSpot.At(cell)}.");
            return root.gameObject;
        }

        /// <summary>Stones, logs, flames and their light.</summary>
        internal static GameObject Kindle(Transform root)
        {
            var stone = RuntimeMaterialPalette.Solid(new Color(0.38f, 0.37f, 0.35f));
            var log = RuntimeMaterialPalette.Solid(new Color(0.24f, 0.15f, 0.08f));
            var flame = RuntimeMaterialPalette.Solid(new Color(1f, 0.55f, 0.14f));
            for (int i = 0; i < 7; i++) Part(root, "FireStone", Quaternion.Euler(0f, i * 51f, 0f) * new Vector3(0f, 0.08f, 0.55f), new Vector3(0.26f, 0.2f, 0.2f), i * 51f, stone);
            for (int i = 0; i < 3; i++) Part(root, "Log", new Vector3(0f, 0.12f, 0f), new Vector3(0.12f, 0.12f, 0.8f), i * 60f, log);
            for (int i = 0; i < 3; i++) Part(root, "Flame", new Vector3(0f, 0.3f + i * 0.17f, 0f), new Vector3(0.34f - i * 0.1f, 0.22f, 0.34f - i * 0.1f), i * 30f, flame);
            var glow = new GameObject("FireGlow").AddComponent<Light>();
            glow.transform.SetParent(root, worldPositionStays: false);
            glow.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            glow.type = LightType.Point;
            glow.color = new Color(1f, 0.62f, 0.28f);
            glow.range = 13f;
            glow.shadows = LightShadows.None;
            glow.gameObject.AddComponent<FireGlow>();
            return root.gameObject;
        }

        private sealed class FireGlow : MonoBehaviour
        {
            private Light _light;
            private void Awake() => _light = GetComponent<Light>();
            private void Update() => _light.intensity = 2.6f + Mathf.PerlinNoise(Time.time * 6f, 0f) * 1.2f;
        }

        // Beside the road, six steps ahead: where it goes and where it comes from.
        private void Post(DomainSimulationAdapter adapter)
        {
            var journey = adapter.Journey;
            if (journey.OnBoard || !adapter.WayAhead(out float bearing) || adapter.Ground.MetresToRoad(adapter.PlayerSpot) > 30d) return;
            var map = adapter.Overland;
            float rad = bearing * Mathf.Deg2Rad;
            var root = Stand(transform, adapter, "SignPost", WorldSpot.At(adapter.BillboardOriginCell()).Moved(Mathf.Sin(rad) * 6f + Mathf.Cos(rad) * 3.6f, Mathf.Cos(rad) * 6f - Mathf.Sin(rad) * 3.6f, map));
            root.rotation = Quaternion.Euler(0f, bearing, 0f);
            var wood = RuntimeMaterialPalette.Solid(new Color(0.36f, 0.26f, 0.15f));
            Part(root, "Pole", new Vector3(0f, 1.2f, 0f), new Vector3(0.14f, 2.4f, 0.14f), 0f, wood);
            if (map.TryGetSettlement(new SettlementId(journey.To), out var to)) Board(root, 2.15f, to.Name + "  \u25b2", wood);
            if (map.TryGetSettlement(new SettlementId(journey.From), out var from)) Board(root, 1.7f, from.Name + "  \u25bc", wood);
        }

        // Read by one who comes along the road, so it faces back along it.
        private static void Board(Transform post, float height, string text, Material wood)
        {
            Part(post, "Board", new Vector3(0f, height, -0.1f), new Vector3(2.3f, 0.36f, 0.07f), 0f, wood);
            var label = new GameObject("BoardText").AddComponent<TMPro.TextMeshPro>();
            label.transform.SetParent(post, worldPositionStays: false);
            label.transform.localPosition = new Vector3(0f, height, -0.15f);
            label.rectTransform.sizeDelta = new Vector2(2.2f, 0.34f);
            label.fontSizeMin = 1f;
            label.fontSizeMax = 2.4f;
            label.enableAutoSizing = true;
            label.alignment = TMPro.TextAlignmentOptions.Center;
            label.color = new Color(0.94f, 0.88f, 0.72f);
            label.text = text;
        }

        private static void Part(Transform root, string part, Vector3 at, Vector3 size, float turn, Material material)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.name = part;
            if (part != "Pole") Destroy(box.GetComponent<Collider>()); // one steps over a fire's stones and a blanket
            box.transform.SetParent(root, worldPositionStays: false);
            box.transform.localPosition = at;
            box.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            box.transform.localScale = size;
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
