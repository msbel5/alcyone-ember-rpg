using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// VISIBLE CARAVANS (F1): the adapter publishes how many caravans currently sit at the home site; the
    /// realized trade cart shows itself only while one is in town — arrivals and departures of the sims
    /// daily CaravanSystem become a thing you can watch from the plaza. Same static-mirror pattern as crops.
    /// </summary>
    public static class RuntimeCaravanMirror
    {
        public static int AtSiteCount { get; private set; }

        public static void Publish(int atSiteCount) => AtSiteCount = atSiteCount < 0 ? 0 : atSiteCount;
    }

    /// <summary>Shows/hides the cart body to match the mirror (polled, cheap).</summary>
    public sealed class CaravanCartView : MonoBehaviour
    {
        private float _nextPoll;
        private bool _shown = true;

        private void Update()
        {
            if (Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + 2f;
            bool show = RuntimeCaravanMirror.AtSiteCount > 0;
            if (show == _shown) return;
            _shown = show;
            for (int i = 0; i < transform.childCount; i++)
                transform.GetChild(i).gameObject.SetActive(show);
        }
    }

    /// <summary>Realizes one trade cart near the plaza; visible only while a caravan is at the site.</summary>
    public static class RuntimeCaravanBuilder
    {
        /// <param name="turn">Quarter turns of the square it stops at.</param>
        public static GameObject Build(Transform parent, Vector3 at, int turn)
        {
            var root = new GameObject("TradeCart");
            root.transform.SetParent(parent, worldPositionStays: false);
            root.transform.localPosition = at;
            root.transform.localRotation = Quaternion.Euler(0f, -90f * turn, 0f);
            root.AddComponent<CaravanCartView>();

            var wood = RuntimeMaterialPalette.Solid(new Color(0.40f, 0.28f, 0.16f));
            var dark = RuntimeMaterialPalette.Solid(new Color(0.16f, 0.13f, 0.10f));
            var cloth = RuntimeMaterialPalette.Solid(new Color(0.62f, 0.55f, 0.42f));

            Slab(root.transform, "Bed", new Vector3(0f, 0.7f, 0f), new Vector3(2.4f, 0.25f, 1.3f), wood);
            foreach (var (x, z) in new[] { (-0.8f, 0.72f), (-0.8f, -0.72f), (0.8f, 0.72f), (0.8f, -0.72f) })
            {
                Slab(root.transform, "Wheel", new Vector3(x, 0.45f, z), new Vector3(0.9f, 0.05f, 0.9f), dark, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90f, 0f, 0f);
                Slab(root.transform, "Hub", new Vector3(x, 0.45f, z), new Vector3(0.2f, 0.09f, 0.2f), wood, PrimitiveType.Cylinder).localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
            Slab(root.transform, "Cargo", new Vector3(0f, 1.15f, 0f), new Vector3(1.8f, 0.7f, 1.0f), cloth);
            Slab(root.transform, "Shaft", new Vector3(1.9f, 0.55f, 0f), new Vector3(1.4f, 0.12f, 0.12f), wood);
            return root;
        }

        private static Transform Slab(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material, PrimitiveType shape = PrimitiveType.Cube)
        {
            var slab = GameObject.CreatePrimitive(shape);
            slab.name = name;
            slab.transform.SetParent(parent, worldPositionStays: false);
            slab.transform.localPosition = localPosition;
            slab.transform.localScale = size;
            var renderer = slab.GetComponent<MeshRenderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return slab.transform;
        }
    }
}
