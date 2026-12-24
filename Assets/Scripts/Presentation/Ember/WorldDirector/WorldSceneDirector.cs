using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// Facade/Director that REALIZES the player's current overland location into the live scene at runtime,
    /// straight from world data — no editor baking. It resolves the home region tile + settlement kind, asks
    /// the deterministic <see cref="SettlementLayoutStrategy"/> for a plan, then drives the runtime builders
    /// (ground → buildings → lighting → player rig). It owns no geometry itself; NPCs are added afterwards by
    /// the host's existing EmberGeneratedActorSpawner (which anchors on the "PlayerRig" this creates).
    ///
    /// This is the heart of "New Game generates the world you stand in": the world is data, and the location
    /// you occupy is built on demand and deterministically (same seed → same town).
    /// </summary>
    public static class WorldSceneDirector
    {
        public static void Realize(IWorldViewReadModel view, string start = null)
        {
            if (view == null)
            {
                Debug.LogWarning("[WorldDirector] no read model — skipping realize.");
                return;
            }

            var map = view.Overland;
            if (map == null)
            {
                // BROKEN-state failsafe: never strand the player in a black void. Build the Perlin fallback
                // pad + lighting + a rig so the scene stays walkable, and say loudly that the world is missing
                // (this should be unreachable now that fast travel carries the adapter across the reload).
                Debug.LogError("[WorldDirector] BROKEN: no overland map in the generated-world scene — realizing an empty fallback pad.");
                var fallbackRoot = new GameObject("GeneratedLocation");
                var fallbackStreamer = new GameObject("TerrainStreamer");
                fallbackStreamer.transform.SetParent(fallbackRoot.transform, worldPositionStays: false);
                fallbackStreamer.AddComponent<TerrainStreamer>().Initialize(1u, BiomeKind.Plains);
                RuntimeLightingRig.Apply(fallbackRoot.transform, BiomeKind.Plains);
                RuntimePlayerRig.Build(new Vector3(0f, 0.2f, 0f), Quaternion.identity);
                return;
            }

            // Project-standard logger seam: Simulation code logs through EmberLog once a sink exists.
            if (EmberCrpg.Simulation.Diagnostics.EmberLog.Sink == null)
                EmberCrpg.Simulation.Diagnostics.EmberLog.Sink = Debug.Log;

            var adapter = EmberDomainAdapterLocator.Current as DomainSimulationAdapter;
            var root = new GameObject("GeneratedLocation");
            if (adapter != null && adapter.World.OpenLand != null) OpenLand(root.transform, adapter);
            else Settlement(root.transform, view, map, adapter, start);
        }

        // The place the party stands in, with the land round it.
        private static void Settlement(Transform root, IWorldViewReadModel view, OverlandMap map, DomainSimulationAdapter adapter, string start)
        {
            var plan = TownPlan.At(map, view.PlayerOverlandTile);
            var kind = plan.Kind;
            string name = string.IsNullOrEmpty(view.StartingSettlementName) ? "the wilds" : view.StartingSettlementName;
            Debug.Log($"[WorldDirector] directing settlement '{name}' kind={kind} biome={plan.Tile.Biome} seed={plan.Seed}");
            LayLand(root, plan.Seed, plan.Tile.Biome, adapter);
            var place = BuildPlace(root, plan, adapter);
            RuntimeLightingRig.Apply(root, plan.Tile.Biome, underground: kind == SettlementKind.Dungeon);
            var layout = plan.Layout;
            int buildingCount = plan.Buildings.Count;
            bool shortAdventure = adapter != null && adapter.World.IsShortAdventure;

            // The layout origin is occupied by the communal table. Face the inn
            // from the clear side of the square, or start by the chosen doorway.
            var spawn = new Vector3(-3f, 0.2f, -2.5f);
            var facing = Quaternion.Euler(0f, layout.PlayerFacingDeg, 0f);
            if (buildingCount >= 3)
            {
                var building = layout.Buildings[start == "forge" ? 2 : 0];
                var door = RuntimeBuildingBuilder.Entrance(building, out var outward);
                if (start == "tavern" || start == "forge")
                    spawn = door + outward * 2.2f + Vector3.up * 0.2f;
                else
                    spawn = new Vector3(door.x < 0f ? -2.8f : 2.8f, 0.2f, door.z < 0f ? -1.8f : 1.8f);
                facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(door - spawn, Vector3.up));
            }
            // TAVAN-SPAWN FIX ("zindanlarin tavaninda goruyorum kendimi"): the fixed (0,0.2,0)
            // spawn sits INSIDE the crest-floated dungeon interior; CharacterController
            // depenetration ejected the player onto the ROOF stack. The middle of the first room is
            // always clear and at floor level. Face what comes first: the chest, or the first corridor.
            if (kind == SettlementKind.Dungeon)
            {
                spawn = RuntimeDungeonLayoutInfo.StartRoomWorld + Vector3.up * 0.4f;
                facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(
                    (shortAdventure ? RuntimeDungeonLayoutInfo.ChestWorld : RuntimeDungeonLayoutInfo.TrapWorld) - spawn, Vector3.up));
            }
            PutThePlayer(root, spawn, facing, underground: kind == SettlementKind.Dungeon);
            if (kind != SettlementKind.Dungeon) root.gameObject.AddComponent<OpenLandView>().Begin(place);

            // Realize READINESS REPORT (asset-gate v1): one summary line a playtest log is checked against.
            // v2 (queued) blocks behind the loading screen until missing forge sprites are generated.
            Debug.Log($"[WorldDirector] realize complete for '{name}': kind={kind}, buildings={buildingCount}, " +
                      $"geo={(adapter?.Ground != null ? "REAL" : "LEGACY")}, npcCap={RuntimeNpcDensity.Cap}, rig at {spawn}.");
        }

        // Land without a settlement, or the deck of a ship: the party, the road and the weather.
        private static void OpenLand(Transform root, DomainSimulationAdapter adapter)
        {
            var spot = adapter.PlayerSpot;
            bool onBoard = adapter.Journey is { OnBoard: true };
            var biome = onBoard || adapter.Ground == null ? BiomeKind.Coast : adapter.Ground.BiomeAt(spot);
            RuntimeNpcDensity.Cap = NpcCapFor(SettlementKind.Inn);
            RuntimeInteriorInfo.Record(Vector3.zero, Vector3.zero, Vector3.zero);
            var facing = Quaternion.Euler(0f, adapter.WayAhead(out float bearing) ? bearing : 0f, 0f);
            if (onBoard) RuntimeShipDeck.Build(root, facing);
            else
            {
                if (adapter.Ground != null) adapter.Ground.Camp = WorldSpot.At(adapter.BillboardOriginCell());
                LayLand(root, 1u, biome, adapter);
            }
            RuntimeLightingRig.Apply(root, biome);
            var spawn = onBoard ? facing * new Vector3(1.8f, 0.2f, -3f) : new Vector3(0f, 0.2f, 0f); // not behind the mast
            PutThePlayer(root, spawn, facing, underground: false);
            if (!onBoard) root.gameObject.AddComponent<OpenLandView>().Begin(null);
            Debug.Log($"[WorldDirector] realize complete for {(onBoard ? "a ship" : "open land")} at {spot}: biome={biome}, geo={(adapter.Ground != null ? "REAL" : "LEGACY")}, {adapter.PlaceInWords}.");
        }

        // Streaming terrain (Phase C): a bubble of seamless Unity-Terrain tiles loaded around the player as
        // they walk (Daggerfall-style), instead of one fixed plane. Bound to the SAME WorldGeography the atlas
        // map renders from, so the ground the player walks is the map (real elevation, sea, beaches, roads) —
        // not a detached Perlin pad.
        private static void LayLand(Transform root, uint seed, BiomeKind biome, DomainSimulationAdapter adapter)
        {
            var streamer = new GameObject("TerrainStreamer").AddComponent<TerrainStreamer>();
            streamer.transform.SetParent(root, worldPositionStays: false);
            var ground = adapter?.Ground;
            if (ground == null)
            {
                Debug.Log("[WorldDirector] no geography snapshot — legacy Perlin terrain (PARTIAL).");
                streamer.Initialize(seed, biome);
                return;
            }
            var middle = WorldSpot.At(adapter.BillboardOriginCell());
            streamer.Initialize(ground, middle, ground.At(middle).Height);
            Debug.Log($"[WorldDirector] terrain bound to world geography (REAL — {middle}).");
        }

        private static void PutThePlayer(Transform root, Vector3 spawn, Quaternion facing, bool underground)
        {
            RuntimePlayerSpawn.Record(spawn); // F15: the death-screen awaken teleports the rig back here
            RuntimePlayerRig.Build(spawn, facing);

            // F3/audio v1: procedural minimum sound set — wind ambience, motion footsteps, encounter sting.
            RuntimeAudioDirector.Attach(GameObject.Find("PlayerRig"));

            // F8/music: GemRB DAY/NIGHT/BATTLE slots, procedurally synthesized, slot follows sim hour +
            // the battle mirror, variant rotates — slot transitions logged for the shipcheck.
            RuntimeMusicDirector.Attach(GameObject.Find("PlayerRig"), underground: underground);

            // F3/swim v1: underwater blue fog below the local waterline (water index fed by the streamer).
            RuntimeWaterIndex.Clear(); // fresh location → fresh levels (travel reload)
            SwimView.Attach(GameObject.Find("PlayerRig"));

        }

        /// <summary>A place with its middle in the middle of the scene: houses, square, fields and mine, or the rooms of a
        /// delve. The land under it is there already. Everything hangs on what this returns.</summary>
        internal static GameObject BuildPlace(Transform land, TownPlan plan, DomainSimulationAdapter adapter)
        {
            var root = new GameObject("Place"); // at zero, wherever the land has been moved to since
            root.transform.SetParent(land, worldPositionStays: true);
            var kind = plan.Kind;
            uint seed = plan.Seed;
            var layout = plan.Layout;

            // Population identity: an Inn must not draw a city crowd. The spawner is created by the host
            // AFTER this method, so the kind-aware cap travels via the static channel.
            RuntimeNpcDensity.Cap = NpcCapFor(kind);
            Debug.Log($"[WorldDirector] npc billboard cap for {kind}: {RuntimeNpcDensity.Cap}");

            // F26: the first three shells become FUNCTIONAL — tavern (sleep), temple (heal),
            // shop (trade counter). A glowing sign cube keys each from the street.
            var functionalWorld = new Vector3[3];
            int buildingCount = plan.Buildings.Count;
            var houses = new GameObject[buildingCount];
            for (int i = 0; i < buildingCount; i++)
            {
                var building = RuntimeBuildingBuilder.Build(root.transform, plan, i,
                    adapter == null ? (System.Func<float, float, float>)null : (x, z) => adapter.HeightAt(layout.Buildings[i].OriginX + x, layout.Buildings[i].OriginZ + z),
                    adapter?.CurrentSettlementKey ?? 0UL);
                houses[i] = building;
                if (i >= 3) continue;
                functionalWorld[i] = building.transform.position;
                AttachFunctionalRole(building, i);
            }
            RuntimeHouseLights.Begin(root, houses);
            if (buildingCount >= 3)
            {
                RuntimeInteriorInfo.Record(functionalWorld[0], functionalWorld[1], functionalWorld[2]);
                adapter?.PublishTavern(functionalWorld[0]);
                Debug.Log("[WorldDirector] functional interiors: tavern/temple/shop on buildings 0/1/2.");
            }
            else RuntimeInteriorInfo.Record(Vector3.zero, Vector3.zero, Vector3.zero);
            if (buildingCount > 0)
                RuntimeForgeView.Build(root.transform, new Vector3(plan.Bench.X, 0f, plan.Bench.Y), functionalWorld[TownPlan.Shop]);
            Debug.Log($"[WorldDirector] {buildingCount} buildings built");

            // MINES (content phase): the planet's ore layer reaches the ground — a rich IronOre/Coal tile
            // under the settlement realizes a mine mouth at the town edge (the sim's mining worksites get
            // their visible anchor; the richer ore picks the face).
            if (kind != SettlementKind.Dungeon && EmberCrpg.Simulation.Overland.PlanetAtlas.TryGetTileOre(
                    adapter?.Overland, plan.Tile.X, plan.Tile.Y, out double iron, out double coal)
                && (iron > 0.5d || coal > 0.5d))
            {
                float mineAngle = seed % 360u;
                RuntimeMineBuilder.Build(root.transform, layout.GroundRadius + 14f, mineAngle, coal >= iron);
                Debug.Log($"[WorldDirector] {(coal >= iron ? "coal" : "iron")} mine realized at town edge (iron={iron:0.00}, coal={coal:0.00}).");
            }

            // FIELDS (F7/economy realism): the farm BELT derives from population — DF ratios (1 farmer ≈ 10
            // plots ≈ feeds 3-7 people) scaled to a readable visual. Tier populations: Capital 180k, City
            // 75k, Town 6k, Village 650, Hamlet 200. Stalks still read the live PlantGrowth mirror.
            if (kind != SettlementKind.Dungeon && kind != SettlementKind.Shrine)
            {
                int pop = kind == SettlementKind.City ? 75000
                    : kind == SettlementKind.Town ? 6000
                    : kind == SettlementKind.Village ? 650
                    : kind == SettlementKind.Hamlet ? 200 : 350;
                int plots = Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(pop) / 9f), 2, 12);
                // REFORM #1 (ARCHITECTURE_GAPS #4): the polar decor belt is RETIRED - crops render
                // at the sim plants' projected cells via SimFieldView (id-keyed, per-plant stage).
                var simFields = new GameObject("SimFields");
                simFields.transform.SetParent(root.transform, worldPositionStays: false);
                simFields.AddComponent<SimFieldView>();
                Debug.Log($"[WorldDirector] fields={plots} plots for pop={pop} ({kind}) — farm belt at the town edge.");
            }

            // Readable signs at the actual entrance. Tall buildings hid the old roof marker.
            static void AttachFunctionalRole(GameObject building, int roleIndex)
            {
                var hinge = building.transform.Find("DoorHinge");
                var signColor = roleIndex == 0 ? new Color(1.0f, 0.72f, 0.25f)   // tavern amber
                    : roleIndex == 1 ? new Color(0.92f, 0.94f, 1.0f)             // temple white
                    : new Color(0.35f, 0.85f, 0.40f);                            // shop green
                var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sign.name = roleIndex == 0 ? "TavernSign" : roleIndex == 1 ? "TempleSign" : "ShopSign";
                Object.Destroy(sign.GetComponent<Collider>());
                sign.transform.SetParent(building.transform, worldPositionStays: false);
                sign.transform.rotation = hinge.rotation;
                sign.transform.position = hinge.position + hinge.right * 0.8f + hinge.forward * 0.24f + Vector3.up * 1.68f;
                sign.transform.localScale = new Vector3(2.4f, 0.48f, 0.12f);
                sign.GetComponent<MeshRenderer>().sharedMaterial = RuntimeMaterialPalette.Solid(new Color(0.24f, 0.14f, 0.09f));
                var label = new GameObject("DoorSign").AddComponent<TMPro.TextMeshPro>(); // a TextMesh is drawn over every wall in front of it
                label.transform.SetParent(building.transform, false);
                label.transform.SetPositionAndRotation(sign.transform.position + hinge.forward * 0.075f,
                    Quaternion.LookRotation(-hinge.forward));
                label.rectTransform.sizeDelta = new Vector2(2.3f, 0.48f);
                label.fontSize = 3.2f; // tenths of a metre
                label.alignment = TMPro.TextAlignmentOptions.Center;
                label.color = signColor;
                label.text = roleIndex == 0 ? "TAVERN" : roleIndex == 1 ? "TEMPLE" : "FORGE & SHOP";
                var glow = new GameObject("SignGlow").AddComponent<Light>(); // away from the board, or it burns a white spot into the word
                glow.transform.SetParent(building.transform, false);
                glow.transform.position = sign.transform.position + hinge.forward * 1.1f + Vector3.up * 0.7f;
                glow.type = LightType.Point;
                glow.color = signColor;
                glow.range = 7f;
                glow.intensity = 3.0f;
                glow.shadows = LightShadows.None;

                if (roleIndex == 0) building.AddComponent<RuntimeTavernView>();
                else if (roleIndex == 1) building.AddComponent<RuntimeTempleView>();
                else building.AddComponent<RuntimeShopCounterView>();
            }

            // A Dungeon "settlement" is a delve, not a hamlet: the player starts in its first room, under the shaft
            // they climbed down. No mine mouth outside, its mound stood in the doorway of whatever room lay there.
            if (kind == SettlementKind.Dungeon)
            {
                RuntimeDungeonBuilder.Build(root.transform, EmberCrpg.Simulation.World.DelveGround.For(seed), adapter != null && adapter.World.IsShortAdventure);

                // F10→F18 dwellers: 0-2 Outlaws per room + the Warden (2× HP, 1.5× dmg) by the hoard.
                int dwellers = adapter != null
                    ? adapter.EnsureDungeonDwellers(
                        RuntimeDungeonLayoutInfo.DwellerSpots, RuntimeDungeonLayoutInfo.BossSpot,
                        RuntimeDungeonLayoutInfo.ArchetypeName) // F29: archetype picks the bestiary mix
                    : 0;
                Debug.Log($"[WorldDirector] delve dwellers ensured: +{dwellers} across {RuntimeDungeonLayoutInfo.RoomCount} rooms (idempotent — corpses stay down).");
            }

            root.AddComponent<RuntimeLooseItems>();
            root.AddComponent<RuntimeAnimals>();
            if (kind != SettlementKind.Dungeon)
                BuildPlaza(root, plan.Tile.RegionId.Value, adapter?.Town);
            return root;
        }

        private static void BuildPlaza(GameObject root, ulong region, EmberCrpg.Simulation.Interaction.TownScene town)
        {
            // TRADE CART (F1/caravans): realized once, VISIBLE only while a caravan is at this site — the
            // CaravanCartView polls the mirror the adapter feeds each tick.
            RuntimeCaravanBuilder.Build(root.transform);
            Debug.Log("[WorldDirector] trade cart realized (visibility bound to the caravan mirror).");

            // REGION BANNER (political identity v1): a pole + flag at the plaza edge, coloured
            // deterministically from the tile's RegionId — neighbouring towns of the same region fly the
            // same colours, crossing a border changes them. Faction-level refinement is the queued v2.
            BuildRegionBanner(root.transform, region);

            // Paved plaza: the spawn circle was bare ground pretending to be a square. A flat
            // stone disc marks the town heart every layout already keeps clear.
            var plaza = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            plaza.name = "PlazaFloor";
            Object.Destroy(plaza.GetComponent<Collider>());
            plaza.transform.SetParent(root.transform, worldPositionStays: false);
            plaza.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            plaza.transform.localScale = new Vector3(14f, 0.02f, 14f);
            plaza.GetComponent<MeshRenderer>().sharedMaterial =
                RuntimeMaterialPalette.Textured("wall_showroomoverview", new Color(0.52f, 0.50f, 0.47f), tiling: 3f);

            // PLAYTEST ("ortada masa gormuyorum, hic esya renderimiz yok"): the communal food
            // spot is a REAL table now - long top on two trestles, benches both sides, and a
            // stone well off-centre. Same flat-shaded primitive language as the buildings;
            // deterministic, zero assets. NPС seat cells ring this table at +/-1..2 m.
            static void PlazaProp(Transform parent, string propName, Vector3 pos, Vector3 size, Material mat)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = propName;
                box.transform.SetParent(parent, worldPositionStays: false);
                box.transform.localPosition = pos;
                box.transform.localScale = size;
                box.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            var plazaWood = RuntimeMaterialPalette.Solid(new Color(0.40f, 0.29f, 0.17f));
            var plazaWoodDark = RuntimeMaterialPalette.Solid(new Color(0.30f, 0.21f, 0.12f));
            var plazaStone = RuntimeMaterialPalette.Solid(new Color(0.47f, 0.46f, 0.43f));
            PlazaProp(root.transform, "TableTop", new Vector3(0f, 0.78f, 0f), new Vector3(3.0f, 0.10f, 1.1f), plazaWood);
            PlazaProp(root.transform, "TableTrestleA", new Vector3(-1.2f, 0.38f, 0f), new Vector3(0.18f, 0.76f, 0.9f), plazaWoodDark);
            PlazaProp(root.transform, "TableTrestleB", new Vector3(1.2f, 0.38f, 0f), new Vector3(0.18f, 0.76f, 0.9f), plazaWoodDark);
            const float bench = EmberCrpg.Simulation.Interaction.TownThings.BenchZ, wellX = EmberCrpg.Simulation.Interaction.TownThings.WellX, wellZ = EmberCrpg.Simulation.Interaction.TownThings.WellZ;
            PlazaProp(root.transform, "BenchNorth", new Vector3(0f, 0.24f, bench), new Vector3(2.6f, 0.45f, 0.34f), plazaWoodDark);
            PlazaProp(root.transform, "BenchSouth", new Vector3(0f, 0.24f, -bench), new Vector3(2.6f, 0.45f, 0.34f), plazaWoodDark);
            var wellRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            wellRing.name = "WellRing";
            wellRing.transform.SetParent(root.transform, worldPositionStays: false);
            wellRing.transform.localPosition = new Vector3(wellX, 0.45f, wellZ);
            wellRing.transform.localScale = new Vector3(1.4f, 0.45f, 1.4f);
            wellRing.GetComponent<MeshRenderer>().sharedMaterial = plazaStone;
            PlazaProp(root.transform, "WellPost", new Vector3(wellX, 1.45f, wellZ), new Vector3(0.12f, 1.2f, 0.12f), plazaWoodDark);
            if (town == null) return;
            foreach (var thing in EmberCrpg.Simulation.Interaction.TownThings.OfSquare(town))
            {
                var spot = new GameObject(thing.Id.Kind.ToString());
                spot.transform.SetParent(root.transform, worldPositionStays: false);
                spot.transform.localPosition = new Vector3(thing.X, 0f, thing.Z);
                RuntimeThing.Attach(spot, thing.Id);
            }
        }

        private static void BuildRegionBanner(Transform parent, ulong regionValue)
        {
            var root = new GameObject("RegionBanner");
            root.transform.SetParent(parent, worldPositionStays: false);
            root.transform.localPosition = new Vector3(3.2f, 0f, 3.2f); // plaza edge, clear of the spawn

            float hue = ((regionValue * 47UL) % 360UL) / 360f;
            var flagColor = Color.HSVToRGB(hue, 0.62f, 0.78f);

            var pole = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pole.name = "Pole";
            pole.transform.SetParent(root.transform, worldPositionStays: false);
            pole.transform.localPosition = new Vector3(0f, 2.1f, 0f);
            pole.transform.localScale = new Vector3(0.12f, 4.2f, 0.12f);
            pole.GetComponent<MeshRenderer>().sharedMaterial = RuntimeMaterialPalette.Solid(new Color(0.35f, 0.27f, 0.18f));

            var flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flag.name = "Flag";
            flag.transform.SetParent(root.transform, worldPositionStays: false);
            flag.transform.localPosition = new Vector3(0.66f, 3.6f, 0f);
            flag.transform.localScale = new Vector3(1.2f, 0.8f, 0.05f);
            flag.GetComponent<MeshRenderer>().sharedMaterial = RuntimeMaterialPalette.Solid(flagColor);

            Debug.Log($"[WorldDirector] region banner raised (region {regionValue}, hue {hue:0.00}).");
        }

        // Kind → billboard density: the visible half of settlement identity (layout size is the other half).
        private static int NpcCapFor(SettlementKind kind)
        {
            switch (kind)
            {
                case SettlementKind.City: return 24;
                case SettlementKind.Town: return 24;
                case SettlementKind.Village: return 10;
                case SettlementKind.Hamlet: return 6;
                case SettlementKind.Inn: return 5;
                case SettlementKind.Shrine: return 4;
                case SettlementKind.Dungeon: return 14; // F18: ≤9 dwellers + the Warden + plaza strays must all fit the nearest-N cull
                default: return 10;
            }
        }

    }
}
