using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// What a house of a grown town carries on its walls, and what shows from the street which trade is done under it. No
    /// storey is hinted at that one cannot go up to. Of two floors the lower one has the street and the upper one the roof.
    /// </summary>
    internal static class RuntimeRoofs
    {
        private const float Eaves = 0.35f, Slab = 0.12f;

        public static void Add(RuntimeBoxBatch batch, BuildingPlacement house, HouseUse use, Material wall)
        {
            var style = house.Style.Value;
            if (style.Roof == HouseRoof.Open)
            {
                Rubble(batch, house, wall);
                return;
            }
            var tiles = RuntimeMaterialPalette.House(RuntimeMaterialPalette.RoofTextureId(style.Roofing), RuntimeMaterialPalette.RoofColor(style.Roofing), 1f / 3.2f);
            float top = house.Height, sizeX = house.SizeX + Eaves * 2f, sizeZ = house.SizeZ + Eaves * 2f;
            var beam = RuntimeMaterialPalette.Solid(new Color(0.27f, 0.19f, 0.12f));
            if (house.Stair != 0 && house.Floor == 0)
            {
                if (house.WingSide != 0) SideRoof(batch, house, style.Roof == HouseRoof.Flat ? wall : tiles);
                Crown(batch, house, use, top, tiles, wall);
                return;
            }
            batch.Add("Roof", new Vector3(0f, top + Slab / 2f, 0f), new Vector3(style.Roof == HouseRoof.Flat || style.Roof == HouseRoof.Battlement ? house.SizeX + 0.2f : sizeX, Slab, style.Roof == HouseRoof.Flat || style.Roof == HouseRoof.Battlement ? house.SizeZ + 0.2f : sizeZ),
                style.Roof == HouseRoof.Flat || style.Roof == HouseRoof.Battlement ? wall : beam);
            float steep = style.Roofing == 0 ? 0.95f : style.Roofing == 1 ? 1.05f : style.Roofing == 2 ? 0.55f : 0.75f; // straw and slate shed the snow, tiles need not
            float ridge = Mathf.Min(sizeX, sizeZ) / 2f * steep * (use == HouseUse.Temple ? 1.35f : 1f);
            bool alongX = sizeX >= sizeZ;
            if (use == HouseUse.Temple || use == HouseUse.Granary) alongX = house.DoorX != 0; // the gable looks at the street
            switch (style.Roof)
            {
                case HouseRoof.Gable: batch.AddRoof("RoofSlope", new Vector3(0f, top + Slab, 0f), sizeX, sizeZ, ridge, 0f, alongX, tiles); break;
                case HouseRoof.Hip: batch.AddRoof("RoofSlope", new Vector3(0f, top + Slab, 0f), sizeX, sizeZ, ridge * 0.9f, Mathf.Min(sizeX, sizeZ) * 0.42f, alongX, tiles); break;
                case HouseRoof.Flat: Parapet(batch, house, wall, 0.45f, 0f); break;
                case HouseRoof.Battlement: Parapet(batch, house, wall, 0.5f, 0.55f); break;
            }
            if (house.WingSide != 0) SideRoof(batch, house, style.Roof == HouseRoof.Flat ? wall : tiles);
            uint roll = house.Variation;
            if (use != HouseUse.Watch && use != HouseUse.Temple && use != HouseUse.Granary && (use != HouseUse.Home || (roll & 3u) != 0u))
            {
                float high = (style.Roof == HouseRoof.Flat ? 0.8f : ridge * 0.8f + 0.5f) + (use == HouseUse.Shop ? 0.35f : 0f), wide = use == HouseUse.Shop ? 0.7f : 0.45f;
                batch.Add("Chimney", new Vector3(house.SizeX * 0.3f * ((roll >> 3 & 1u) == 0u ? 1f : -1f), top + Slab + high / 2f, house.SizeZ * -0.22f), new Vector3(wide, high, wide), RuntimeMaterialPalette.Solid(new Color(0.34f, 0.30f, 0.28f)));
            }
            float peak = style.Roof == HouseRoof.Gable ? ridge : style.Roof == HouseRoof.Hip ? ridge * 0.9f : 0.6f; // on a flat roof it stands on its own feet
            Crown(batch, house, use, top + Slab + peak, tiles, wall);
        }

        private static void Parapet(RuntimeBoxBatch batch, BuildingPlacement house, Material wall, float high, float teeth)
        {
            float halfX = house.SizeX / 2f, halfZ = house.SizeZ / 2f, at = house.Height + Slab + high / 2f;
            const float thick = 0.22f;
            for (int side = -1; side <= 1; side += 2)
            {
                batch.Add("Parapet", new Vector3(side * halfX, at, 0f), new Vector3(thick, high, house.SizeZ + thick), wall);
                batch.Add("Parapet", new Vector3(0f, at, side * halfZ), new Vector3(house.SizeX - thick, high, thick), wall);
                for (int tooth = 0; teeth > 0f && tooth < 4; tooth++)
                {
                    float along = (tooth / 3f - 0.5f) * 0.92f;
                    batch.Add("Merlon", new Vector3(side * halfX, at + (high + teeth) / 2f, along * house.SizeZ), new Vector3(thick, teeth, 0.6f), wall);
                    batch.Add("Merlon", new Vector3(along * house.SizeX, at + (high + teeth) / 2f - 0.02f, side * halfZ), new Vector3(0.6f, teeth, thick), wall); // a little lower, or the corners flicker
                }
            }
        }

        private static void SideRoof(RuntimeBoxBatch batch, BuildingPlacement house, Material tiles)
        {
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            float near = halfSide + TownPlan.WallThickness / 2f, far = halfSide * 2f * TownPlan.WingReach + 0.28f, width = halfDepth * TownPlan.WingSpan * 2f + 0.56f;
            var (x, z) = HouseShape.Place(house, 0f, (near + far) / 2f * house.WingSide);
            float sizeX = house.DoorX != 0 ? width : far - near, sizeZ = house.DoorX != 0 ? far - near : width, top = HouseShape.SideRoomHeight(house);
            batch.Add("SideRoof", new Vector3(x, top + 0.06f, z), new Vector3(sizeX, 0.12f, sizeZ), tiles);
            // A lean-to with its high edge at the house, as far as the wall of that lets it.
            float rise = Mathf.Min(0.7f, house.Height - top - 0.15f);
            if (rise > 0.2f && house.Style.Value.Roof != HouseRoof.Flat) batch.AddRoof("SideSlope", new Vector3(x, top + 0.12f, z), sizeX, sizeZ, rise, 0f, house.DoorX == 0, tiles);
        }

        // The one thing by which one knows the house from afar.
        private static void Crown(RuntimeBoxBatch batch, BuildingPlacement house, HouseUse use, float top, Material tiles, Material wall)
        {
            var wood = RuntimeMaterialPalette.Solid(new Color(0.36f, 0.26f, 0.15f));
            var straw = RuntimeMaterialPalette.Solid(new Color(0.72f, 0.60f, 0.30f));
            var sack = RuntimeMaterialPalette.Solid(new Color(0.62f, 0.53f, 0.38f));
            HouseShape.Measure(house, 0f, 0f, out _, out _, out float halfDepth, out float halfSide);
            var way = new Vector3(house.DoorX, 0f, house.DoorZ);
            var side = house.DoorX != 0 ? Vector3.forward : Vector3.right; // as HouseShape counts it
            Vector3 Before(float aside, float out_, float high) => way * (halfDepth + out_) + side * aside + Vector3.up * high;
            Vector3 Size(float aside, float high, float out_) => new Vector3(Mathf.Abs(side.x) * aside + Mathf.Abs(way.x) * out_, high, Mathf.Abs(side.z) * aside + Mathf.Abs(way.z) * out_);
            bool roofed = house.Stair == 0 || house.Floor != 0, street = house.Floor == 0;
            if (street) foreach (var piece in HouseFront.Of(house, use))
            {
                var (atX, atZ, halfX, halfZ) = HouseFront.Place(house, piece);
                batch.Add(piece.Name, new Vector3(atX, piece.From + piece.High / 2f, atZ), new Vector3(halfX * 2f, piece.High, halfZ * 2f),
                    piece.Name == "Sack" ? sack : piece.Name == "Straw" ? straw : piece.Name == "CoalBin" ? RuntimeMaterialPalette.Solid(new Color(0.13f, 0.12f, 0.12f)) : wood);
            }
            switch (use)
            {
                case HouseUse.Temple when !roofed:
                case HouseUse.Inn when !street:
                    break;
                case HouseUse.Temple: // a bell over the gable
                    var front = way * (halfDepth - 0.7f);
                    foreach (int hand in new[] { -1, 1 }) batch.Add("BellPost", front + side * (hand * 0.55f) + Vector3.up * (top + 0.35f), new Vector3(0.18f, 1.9f, 0.18f), wall, solid: false);
                    batch.Add("Bell", front + Vector3.up * (top + 0.55f), new Vector3(0.5f, 0.5f, 0.5f), RuntimeMaterialPalette.Solid(new Color(0.60f, 0.46f, 0.18f)), solid: false);
                    batch.AddRoof("BellSlope", front + Vector3.up * (top + 1.3f), 1.6f, 1.6f, 1.1f, 0.8f, true, tiles);
                    break;
                case HouseUse.Study: // a lantern room full of light
                    batch.Add("Lantern", Vector3.up * (top + 0.05f), new Vector3(1.1f, 1.3f, 1.1f), RuntimeMaterialPalette.Glass(lit: true), solid: false);
                    batch.AddRoof("LanternSlope", Vector3.up * (top + 0.7f), 1.6f, 1.6f, 0.9f, 0.8f, true, tiles);
                    break;
                case HouseUse.Watch:
                    batch.Add("FlagPole", new Vector3(halfSide * 0.5f, house.Height + 2.3f, halfSide * 0.5f), new Vector3(0.1f, 3.6f, 0.1f), wood, solid: false);
                    batch.Add("Flag", new Vector3(halfSide * 0.5f + 0.65f, house.Height + 3.6f, halfSide * 0.5f), new Vector3(1.2f, 0.7f, 0.04f), RuntimeMaterialPalette.Solid(new Color(0.24f, 0.34f, 0.62f)), solid: false);
                    break;
                case HouseUse.Granary: // a beam to hoist by, and what waits for it
                    batch.Add("HoistBeam", Before(0f, 0.6f, house.Height + 0.55f), Size(0.18f, 0.18f, 1.6f), wood, solid: false);
                    batch.Add("HoistRope", Before(0f, 1.2f, house.Height - 0.6f), new Vector3(0.05f, 2.1f, 0.05f), sack, solid: false);
                    break;
                case HouseUse.Market: // two counters under a striped cloth
                    for (int hand = -1; hand <= 1; hand += 2)
                        for (int stripe = 0; stripe < 5; stripe++)
                            batch.Add(stripe % 2 == 0 ? "ClothRed" : "ClothPale", Before(hand * 2.5f + (stripe - 2) * 0.42f, 0.6f, 2.3f), Size(0.42f, 0.06f, 1.2f), RuntimeMaterialPalette.Solid(stripe % 2 == 0 ? new Color(0.62f, 0.22f, 0.16f) : new Color(0.82f, 0.76f, 0.62f)), solid: false);
                    break;
                case HouseUse.Harbour:
                    batch.Add("HoistBeam", Before(-1.6f, 0.9f, house.Height + 0.3f), Size(0.18f, 0.18f, 2.2f), wood, solid: false);
                    break;
                case HouseUse.Inn:
                    Porch(batch, house, wood);
                    break;
                case HouseUse.Shop:
                    batch.Add("Canopy", Before(-halfSide * 0.55f, 0.7f, 2.45f), Size(2.2f, 0.08f, 1.3f), wood, solid: false);
                    break;
                case HouseUse.Home:
                    if ((house.Variation >> 7 & 3u) == 0u) Porch(batch, house, wood);
                    break;
                case HouseUse.Empty: // boards nailed over door and windows
                    foreach (var gap in HouseShape.Walls(house))
                    {
                        if (gap.Gap != WallGap.Window) continue;
                        for (int plank = 0; plank < 3; plank++)
                            batch.Add("Board", new Vector3(gap.GapX + gap.OutX * 0.17f, gap.GapBottom + 0.2f + plank * 0.36f, gap.GapZ + gap.OutZ * 0.17f), new Vector3(gap.AlongX ? 1.5f : 0.05f, 0.2f, gap.AlongX ? 0.05f : 1.5f), wood, solid: false);
                    }
                    break;
            }
        }

        private static void Porch(RuntimeBoxBatch batch, BuildingPlacement house, Material wood)
        {
            var at = RuntimeBuildingBuilder.Entrance(house, out var outward) - new Vector3(house.OriginX, 0f, house.OriginZ);
            var lateral = new Vector3(outward.z, 0f, -outward.x);
            var size = new Vector3(Mathf.Abs(lateral.x) * 2.2f + Mathf.Abs(outward.x), 0.08f, Mathf.Abs(lateral.z) * 2.2f + Mathf.Abs(outward.z));
            batch.Add("Awning", at + outward * 0.62f + Vector3.up * (HouseShape.DoorHeight + 0.18f), size, wood);
            for (int side = -1; side <= 1; side += 2)
                batch.Add("AwningPost", at + outward + lateral * (side * 0.98f) + Vector3.up * ((HouseShape.DoorHeight + 0.14f) / 2f), new Vector3(0.10f, HouseShape.DoorHeight + 0.14f, 0.10f), wood, solid: false); // too thin to hold anybody up
        }

        // Nobody has built it up again. What fell in lies along the walls, so one can walk through.
        private static void Rubble(RuntimeBoxBatch batch, BuildingPlacement house, Material wall)
        {
            var burnt = RuntimeMaterialPalette.Solid(new Color(0.10f, 0.09f, 0.08f));
            uint dice = house.Variation;
            float halfX = house.SizeX / 2f - 0.45f, halfZ = house.SizeZ / 2f - 0.45f;
            for (int i = 0; i < 7; i++)
            {
                unchecked { dice ^= dice << 13; dice ^= dice >> 17; dice ^= dice << 5; }
                float along = (dice % 100u) / 50f - 1f, size = 0.2f + (dice >> 8 & 7u) * 0.04f;
                bool x = (dice >> 12 & 1u) == 0u;
                float hand = (dice >> 13 & 1u) == 0u ? 1f : -1f;
                batch.Add("Rubble", new Vector3(x ? along * halfX : hand * halfX, size / 2f, x ? hand * halfZ : along * halfZ), new Vector3(size * 1.6f, size, size * 1.2f), wall, solid: false);
            }
            foreach (int hand in new[] { -1, 1 }) batch.Add("BurntBeam", new Vector3(hand * halfX, house.Height + 0.35f, halfZ), new Vector3(0.16f, 0.9f, 0.16f), burnt, solid: false);
        }
    }
}
