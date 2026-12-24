using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>The deck of the ship the party stands on when it halts at sea. Nobody can step overboard.</summary>
    public static class RuntimeShipDeck
    {
        private const float Length = 24f, Width = 7f, OverWater = 2.4f, Rail = 1.05f;

        public static GameObject Build(Transform parent, Quaternion course)
        {
            var root = new GameObject("ShipDeck");
            root.transform.SetParent(parent, worldPositionStays: false);
            root.transform.localRotation = course;
            var plank = RuntimeMaterialPalette.Textured("env_portmarket", new Color(0.45f, 0.33f, 0.20f), tiling: 4f);
            var wood = RuntimeMaterialPalette.Solid(new Color(0.34f, 0.24f, 0.14f));
            var dark = RuntimeMaterialPalette.Solid(new Color(0.22f, 0.15f, 0.09f));
            var cloth = RuntimeMaterialPalette.Solid(new Color(0.78f, 0.73f, 0.62f));

            Box("DeckFloor", new Vector3(0f, -0.1f, 0f), new Vector3(Width, 0.2f, Length), plank);
            Box("Hull", new Vector3(0f, -1.6f, 0f), new Vector3(Width - 0.3f, 2.8f, Length - 0.3f), dark);
            Box("Bow", new Vector3(0f, -1.2f, Length / 2f + 1.6f), new Vector3(Width * 0.55f, 2.4f, 3.4f), dark);
            Box("Bowsprit", new Vector3(0f, 1.1f, Length / 2f + 4f), new Vector3(0.22f, 0.22f, 5f), wood);
            foreach (int side in new[] { -1, 1 })
            {
                Box("Rail", new Vector3(side * (Width / 2f - 0.1f), Rail, 0f), new Vector3(0.14f, 0.12f, Length), wood);
                for (float z = -Length / 2f + 1f; z < Length / 2f; z += 2.2f)
                    Box("Post", new Vector3(side * (Width / 2f - 0.1f), Rail / 2f, z), new Vector3(0.12f, Rail, 0.12f), wood);
                Wall(new Vector3(side * (Width / 2f), 1.5f, 0f), new Vector3(0.3f, 3f, Length));
                Wall(new Vector3(0f, 1.5f, side * (Length / 2f)), new Vector3(Width, 3f, 0.3f));
                Box("RailAcross", new Vector3(0f, Rail, side * (Length / 2f - 0.1f)), new Vector3(Width, 0.12f, 0.14f), wood);
            }
            Box("Mast", new Vector3(0f, 5.5f, 2.6f), new Vector3(0.42f, 11f, 0.42f), wood);
            Box("Yard", new Vector3(0f, 8.6f, 2.9f), new Vector3(9f, 0.24f, 0.24f), wood);
            Box("Sail", new Vector3(0f, 6.1f, 3.1f), new Vector3(8.2f, 4.8f, 0.08f), cloth);
            Box("Hatch", new Vector3(0f, 0.16f, -4.6f), new Vector3(1.9f, 0.32f, 1.9f), dark);
            Box("Crate", new Vector3(-2.2f, 0.45f, -7.4f), new Vector3(0.9f, 0.9f, 0.9f), wood);
            Box("CrateSmall", new Vector3(-2.1f, 0.3f, -6.2f), new Vector3(0.6f, 0.6f, 0.6f), wood);

            var lamp = new GameObject("SternLamp").AddComponent<Light>();
            lamp.transform.SetParent(root.transform, worldPositionStays: false);
            lamp.transform.localPosition = new Vector3(0f, 2.6f, -Length / 2f + 0.8f);
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.78f, 0.45f);
            lamp.range = 14f;
            lamp.intensity = 2.4f;

            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Sea";
            Object.Destroy(sea.GetComponent<Collider>());
            sea.transform.SetParent(parent, worldPositionStays: false);
            sea.transform.localPosition = new Vector3(0f, -OverWater, 0f);
            sea.transform.localScale = new Vector3(120f, 1f, 120f); // 1200 m, farther than one sees
            var water = sea.GetComponent<MeshRenderer>();
            water.sharedMaterial = RuntimeMaterialPalette.Water();
            water.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;

            void Box(string part, Vector3 at, Vector3 size, Material material)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = part;
                box.transform.SetParent(root.transform, worldPositionStays: false);
                box.transform.localPosition = at;
                box.transform.localScale = size;
                box.GetComponent<MeshRenderer>().sharedMaterial = material;
            }

            void Wall(Vector3 at, Vector3 size)
            {
                var wall = new GameObject("RailGuard").AddComponent<BoxCollider>();
                wall.transform.SetParent(root.transform, worldPositionStays: false);
                wall.transform.localPosition = at;
                wall.size = size;
            }
        }
    }
}
