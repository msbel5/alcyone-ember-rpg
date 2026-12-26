using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>The well and the banner of a square, each in four kinds. Which a town has follows from its neighbours, see TownMarks.</summary>
    internal static class RuntimeSquare
    {
        private static readonly Color Stone = new Color(0.47f, 0.46f, 0.43f), Wood = new Color(0.33f, 0.23f, 0.14f), Iron = new Color(0.17f, 0.17f, 0.19f), Pale = new Color(0.86f, 0.82f, 0.70f), Dark = new Color(0.14f, 0.13f, 0.16f);

        private static Transform Stand(Transform root, string name, TownPlan plan, SquareThing thing, float x, float z)
        {
            var (atX, atZ) = plan.OnTheSquare(x, z, thing);
            var stand = new GameObject(name).transform;
            stand.SetParent(root, worldPositionStays: false);
            stand.SetLocalPositionAndRotation(new Vector3(atX, 0f, atZ), Quaternion.Euler(0f, -90f * plan.TurnOf(thing), 0f));
            return stand;
        }

        /// <summary>Where one arrives: the corner of the table nearest to the door of the inn from which nothing on the square stands
        /// in the way of the eye.</summary>
        public static Vector3 Arrival(TownPlan plan, Vector3 door)
        {
            float Off(Vector3 from, float x, float z, SquareThing thing)
            {
                var (atX, atZ) = plan.OnTheSquare(x, z, thing);
                Vector2 way = new Vector2(door.x - from.x, door.z - from.z), to = new Vector2(atX - from.x, atZ - from.z);
                return (to - way * Mathf.Clamp01(Vector2.Dot(to, way) / way.sqrMagnitude)).magnitude;
            }
            var nearest = new Vector3(door.x < 0f ? -2.8f : 2.8f, 0.2f, door.z < 0f ? -1.8f : 1.8f);
            foreach (var spot in new[] { nearest, new Vector3(-nearest.x, nearest.y, nearest.z), new Vector3(nearest.x, nearest.y, -nearest.z), new Vector3(-nearest.x, nearest.y, -nearest.z) })
                if (Off(spot, TownPlan.LandmarkX, TownPlan.LandmarkZ, SquareThing.Landmark) > 2.4f && Off(spot, TownThings.WellX, TownThings.WellZ, SquareThing.Well) > 1.8f) return spot;
            return nearest;
        }

        public static void Well(Transform root, TownPlan plan)
        {
            var stand = Stand(root, "Well", plan, SquareThing.Well, TownThings.WellX, TownThings.WellZ);
            var batch = new RuntimeBoxBatch();
            Material stone = RuntimeMaterialPalette.Solid(Stone), wood = RuntimeMaterialPalette.Solid(Wood), iron = RuntimeMaterialPalette.Solid(Iron), water = RuntimeMaterialPalette.Water();
            int kind = plan.Layout.Grown?.Mark.Well ?? 0;
            if (kind <= 1)
            {
                batch.AddRound("WellRing", Vector3.zero, stone, 12, true, (0.72f, 0f), (0.70f, 0.9f), (0.52f, 0.9f), (0.52f, 0.5f));
                batch.AddRound("Water", Vector3.zero, water, 12, false, (0.52f, 0.52f), (0f, 0.52f));
            }
            switch (kind)
            {
                case 0: // under a little roof, with a windlass
                    foreach (int hand in new[] { -1, 1 }) batch.Add("WellPost", new Vector3(hand * 0.72f, 1.5f, 0f), new Vector3(0.14f, 2.2f, 0.14f), wood);
                    batch.AddBeam("Windlass", new Vector3(-0.72f, 1.75f, 0f), new Vector3(0.95f, 1.75f, 0f), 0.16f, 0.16f, wood);
                    batch.AddBeam("Crank", new Vector3(0.95f, 1.75f, 0f), new Vector3(0.95f, 1.4f, 0.18f), 0.06f, 0.06f, iron);
                    batch.AddBeam("Rope", new Vector3(0f, 1.75f, 0f), new Vector3(0f, 1.15f, 0f), 0.04f, 0.04f, RuntimeMaterialPalette.Solid(Pale));
                    batch.AddRound("Bucket", new Vector3(0f, 0.92f, 0f), wood, 8, false, (0f, 0f), (0.13f, 0f), (0.17f, 0.26f), (0f, 0.2f));
                    batch.AddRoof("WellSlope", new Vector3(0f, 2.55f, 0f), 2.1f, 1.5f, 0.75f, 0f, true, RuntimeMaterialPalette.Solid(new Color(0.42f, 0.20f, 0.13f)));
                    break;
                case 1: // a long pole that dips the bucket
                    batch.AddBeam("WellPost", new Vector3(-0.95f, 0f, 0f), new Vector3(-0.95f, 2.7f, 0f), 0.24f, 0.18f, wood, true);
                    batch.AddBeam("Sweep", new Vector3(-2.5f, 1.35f, 0f), new Vector3(0.15f, 3.7f, 0f), 0.2f, 0.09f, wood);
                    batch.AddRound("SweepStone", new Vector3(-2.45f, 1.05f, 0f), stone, 7, false, (0f, 0f), (0.24f, 0.15f), (0.2f, 0.4f), (0f, 0.5f));
                    batch.AddBeam("Rope", new Vector3(0.12f, 3.65f, 0f), new Vector3(0.12f, 1.3f, 0f), 0.04f, 0.04f, RuntimeMaterialPalette.Solid(Pale));
                    batch.AddRound("Bucket", new Vector3(0.12f, 1.06f, 0f), wood, 8, false, (0f, 0f), (0.13f, 0f), (0.17f, 0.26f), (0f, 0.2f));
                    break;
                case 2: // a square basin of pale stone under a spout
                    var pale = RuntimeMaterialPalette.Solid(new Color(0.74f, 0.68f, 0.55f));
                    foreach (int hand in new[] { -1, 1 })
                    {
                        batch.Add("WellRing", new Vector3(hand * 0.85f, 0.35f, 0f), new Vector3(0.24f, 0.7f, 1.94f), pale);
                        batch.Add("WellRing", new Vector3(0f, 0.35f, hand * 0.85f), new Vector3(1.46f, 0.7f, 0.24f), pale);
                    }
                    batch.Add("Water", new Vector3(0f, 0.5f, 0f), new Vector3(1.46f, 0.04f, 1.46f), water, solid: false);
                    batch.Add("WellPost", new Vector3(0f, 1.15f, 0.85f), new Vector3(0.6f, 2.3f, 0.36f), pale);
                    batch.AddRoof("WellSlope", new Vector3(0f, 2.3f, 0.85f), 0.8f, 0.5f, 0.35f, 0f, true, RuntimeMaterialPalette.Solid(new Color(0.18f, 0.42f, 0.50f)));
                    batch.AddBeam("Spout", new Vector3(0f, 1.5f, 0.7f), new Vector3(0f, 1.4f, 0.38f), 0.14f, 0.1f, iron);
                    batch.AddBeam("Water", new Vector3(0f, 1.38f, 0.38f), new Vector3(0f, 0.5f, 0.25f), 0.07f, 0.12f, RuntimeMaterialPalette.Solid(new Color(0.66f, 0.80f, 0.88f)));
                    break;
                default: // a pump and its trough
                    batch.Add("WellRing", new Vector3(0f, 0.08f, 0f), new Vector3(1.7f, 0.16f, 1.7f), stone);
                    batch.AddRound("WellPost", new Vector3(-0.3f, 0f, 0f), iron, 8, true, (0.24f, 0.1f), (0.2f, 0.3f), (0.17f, 2f), (0.24f, 2.1f), (0f, 2.4f));
                    batch.AddBeam("PumpHandle", new Vector3(-0.3f, 1.9f, 0f), new Vector3(-1.05f, 1.2f, 0f), 0.09f, 0.07f, iron);
                    batch.AddBeam("Spout", new Vector3(-0.3f, 1.5f, 0f), new Vector3(0.2f, 1.35f, 0f), 0.13f, 0.1f, iron);
                    foreach (int hand in new[] { -1, 1 })
                    {
                        batch.Add("Trough", new Vector3(0.45f, 0.45f, hand * 0.33f), new Vector3(1.2f, 0.6f, 0.1f), wood);
                        batch.Add("Trough", new Vector3(0.45f + hand * 0.55f, 0.45f, 0f), new Vector3(0.1f, 0.6f, 0.56f), wood);
                    }
                    batch.Add("Water", new Vector3(0.45f, 0.6f, 0f), new Vector3(1f, 0.04f, 0.56f), water, solid: false);
                    break;
            }
            batch.Build(stand);
        }

        /// <summary>The towns of one region fly one colour. How it is cut and what is on it is the town's own.</summary>
        public static void Banner(Transform root, TownPlan plan)
        {
            ulong region = plan.Tile.RegionId.Value;
            var stand = Stand(root, "RegionBanner", plan, SquareThing.Banner, 3.2f, 3.2f); // clear of where one comes in
            Material own = RuntimeMaterialPalette.Solid(Color.HSVToRGB(region * 47UL % 360UL / 360f, 0.62f, 0.78f)), pale = RuntimeMaterialPalette.Solid(Pale), dark = RuntimeMaterialPalette.Solid(Dark);
            var batch = new RuntimeBoxBatch();
            void Cloth(float x, float y, float wide, float high, Material of, float thick = 0.05f) => batch.Add("Flag", new Vector3(x, y, 0f), new Vector3(wide, high, thick), of, solid: false);
            batch.Add("Pole", new Vector3(0f, 2.7f, 0f), new Vector3(0.12f, 5.4f, 0.12f), RuntimeMaterialPalette.Solid(Wood));
            switch (plan.Layout.Grown?.Mark.Flag ?? 0)
            {
                case 0:
                    Cloth(0.86f, 4.7f, 1.6f, 1.1f, own);
                    break;
                case 1: // hangs from a yard, with a cross and two tails
                    batch.Add("Yard", new Vector3(0f, 5.1f, 0f), new Vector3(1.4f, 0.09f, 0.09f), RuntimeMaterialPalette.Solid(Wood), solid: false);
                    Cloth(0f, 4.1f, 1.2f, 1.9f, own);
                    foreach (int hand in new[] { -1, 1 }) Cloth(hand * 0.4f, 2.9f, 0.4f, 0.5f, own);
                    Cloth(0f, 4.2f, 0.2f, 1.2f, pale, 0.14f);
                    Cloth(0f, 4.4f, 0.8f, 0.2f, pale, 0.14f);
                    break;
                case 2: // quartered
                    for (int i = 0; i < 4; i++) Cloth(0.5f + i % 2 * 0.8f, 4.98f - i / 2 * 0.56f, 0.8f, 0.56f, i == 0 || i == 3 ? own : pale);
                    break;
                default: // a long tongue with a dark hem
                    for (int i = 0; i < 6; i++)
                    {
                        Cloth(0.28f + i * 0.42f, 4.75f, 0.42f, 1.1f - i * 0.16f, own);
                        Cloth(0.28f + i * 0.42f, 5.3f - i * 0.08f, 0.42f, 0.12f, dark, 0.07f);
                        Cloth(0.28f + i * 0.42f, 4.2f + i * 0.08f, 0.42f, 0.12f, dark, 0.07f);
                    }
                    break;
            }
            batch.Build(stand);
        }
    }
}
