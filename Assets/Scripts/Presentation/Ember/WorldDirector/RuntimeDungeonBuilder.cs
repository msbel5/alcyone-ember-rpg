using System.Collections.Generic;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.World;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// F18 MULTI-ROOM DELVE: draws the rooms, corridors and things <see cref="DelveGround"/> lays out. It holds no
    /// plan of its own, because creatures walk on that same plan. Each place has its own mark: daylight and a ladder
    /// at the way out, a red lamp over the crushing plate, a golden light round the key and three glowing cuts in
    /// the seal of the last room. Same primitive + Solid() construction as ever (banked rule: no runtime alpha-clip
    /// materials). The whole footprint floats on the highest ground under it.
    /// </summary>
    public static class RuntimeDungeonBuilder
    {
        private const float WallHeight = 4.6f;  // skirts ~1m below the floor AND seals the roof line —
                                                // 3.8 left a 0.35m daylight band under every roof slab
                                                // (proof frames read as outdoors, not a delve)
        private const float DoorGap = DelveGround.DoorGap;

        public static GameObject Build(Transform parent, DelveGround ground, bool shortAdventure)
        {
            var root = new GameObject("DungeonInterior");
            root.transform.SetParent(parent, worldPositionStays: false);
            root.transform.localRotation = Quaternion.Euler(0f, 90f - ground.AngleDeg, 0f); // the turn of DelveGround.ToTown
            var rooms = ground.Layout.Rooms;
            Vector3 At((float X, float Z) spot) => new Vector3(spot.X, 0f, spot.Z);
            Vector3 World((float X, float Z) spot) => root.transform.TransformPoint(At(spot));

            Physics.SyncTransforms(); // the terrain under us was moved into place in this same frame
            float crest = 0f;
            foreach (var room in rooms) crest = Mathf.Max(crest, HighestGround(root.transform, At(ground.Middle(room)), room.Width, room.Height));
            foreach (var passage in ground.Passages)
                crest = Mathf.Max(crest, HighestGround(root.transform, new Vector3(passage.X, 0f, passage.Z),
                    passage.Deeper ? DoorGap : passage.Span, passage.Deeper ? passage.Span : DoorGap));
            root.transform.position += Vector3.up * (crest + 0.05f);

            // F19: archetype palette — Mağara/Kripta/Harabe from the same seed that shaped the graph.
            var archetype = RuntimeDungeonArchetype.For((int)ground.Seed);
            // F29: the bestiary reads the archetype from the layout info (single-writer rule).
            RuntimeDungeonLayoutInfo.RecordArchetype(archetype.Name);
            // The painted stonework runs on in metres over every wall, so a narrow jamb has stones of the same size. The
            // archetype colour is its tint, and all there is where the picture is missing.
            var rock = RuntimeMaterialPalette.House("wall_combatdungeon", archetype.Rock, 1f / 3f);
            var floor = RuntimeMaterialPalette.House("env_combatdungeon", archetype.Floor, 1f / 4f); // flagstones: one must see where the plate is
            foreach (var stone in new[] { rock, floor }) if (stone.mainTexture != null) stone.mainTexture.wrapMode = TextureWrapMode.Mirror; // turned over at each edge, or a row of stones is cut in two there

            foreach (var room in rooms)
            {
                var c = At(ground.Middle(room));
                float w = room.Width, h = room.Height;
                bool gapNorth = false, gapSouth = false, gapEast = false, gapWest = false;
                foreach (var door in ground.Layout.Doors)
                {
                    int otherId = door.FromRoomId == room.Id ? door.ToRoomId
                        : door.ToRoomId == room.Id ? door.FromRoomId : -1;
                    if (otherId < 0) continue;
                    var other = ground.Layout.FindRoom(otherId);
                    int dx = other.GridX - room.GridX, dy = other.GridY - room.GridY;
                    if (dx > 0) gapNorth = true;      // deeper
                    else if (dx < 0) gapSouth = true;
                    else if (dy > 0) gapEast = true;
                    else if (dy < 0) gapWest = true;
                }

                Slab(root.transform, $"R{room.Id}Floor", c + new Vector3(0f, 0.05f, 0f), new Vector3(w, 0.1f, h), floor);
                Slab(root.transform, $"R{room.Id}Roof", c + new Vector3(0f, 3.3f, 0f), new Vector3(w + 0.5f, 0.3f, h + 0.5f), rock);
                WallWithGap(root.transform, $"R{room.Id}N", c + new Vector3(0f, 0.9f, -h * 0.5f), w, alongX: true, gapNorth, rock);
                WallWithGap(root.transform, $"R{room.Id}S", c + new Vector3(0f, 0.9f, h * 0.5f), w, alongX: true, gapSouth, rock);
                WallWithGap(root.transform, $"R{room.Id}E", c + new Vector3(w * 0.5f, 0.9f, 0f), h, alongX: false, gapEast, rock);
                WallWithGap(root.transform, $"R{room.Id}W", c + new Vector3(-w * 0.5f, 0.9f, 0f), h, alongX: false, gapWest, rock);

                bool isLast = room.Id == ground.Last.Id;
                Torch(root.transform, c + new Vector3(0f, 2.6f, 0f), isLast ? 16f : 11f,
                    isLast ? archetype.BossTorch : room.Id == ground.KeyRoom.Id ? new Color(1f, 0.80f, 0.34f) : archetype.Torch,
                    isLast ? archetype.TorchIntensity + 0.8f : archetype.TorchIntensity);
            }

            Vector3 trapWorld = Vector3.zero, sealWorld = Vector3.zero;
            foreach (var passage in ground.Passages)
            {
                // Built along z, turned when it runs sideways.
                var corridor = new GameObject($"C{passage.Id}").transform;
                corridor.SetParent(root.transform, worldPositionStays: false);
                corridor.localPosition = new Vector3(passage.X, 0f, passage.Z);
                corridor.localRotation = Quaternion.Euler(0f, passage.Deeper ? 0f : 90f, 0f);
                float length = passage.Span + 0.6f; // into both walls
                // A hair lower than the rooms: two floors on one height flicker where they overlap.
                Slab(corridor, $"C{passage.Id}Floor", new Vector3(0f, 0.045f, 0f), new Vector3(DoorGap, 0.1f, length), floor);
                // And its roof ends a little behind its walls: over the corners of a doorway the two ends lay in one plane.
                Slab(corridor, $"C{passage.Id}Roof", new Vector3(0f, 3f, 0f), new Vector3(DoorGap + 0.8f, 0.5f, length - 0.06f), rock);
                Slab(corridor, $"C{passage.Id}WallL", new Vector3(-(DoorGap * 0.5f + 0.2f), 0.9f, 0f), new Vector3(0.4f, WallHeight, length), rock);
                Slab(corridor, $"C{passage.Id}WallR", new Vector3(DoorGap * 0.5f + 0.2f, 0.9f, 0f), new Vector3(0.4f, WallHeight, length), rock);

                if (passage.Sealed) // every way into the last room carries the same seal
                {
                    sealWorld = corridor.position;
                    var last = At(ground.Middle(ground.Last)) - corridor.localPosition;
                    float outside = -Mathf.Sign(passage.Deeper ? last.z : last.x);
                    BuildSeal(corridor, outside, archetype.BossTorch);
                }
                else if (passage.Id == ground.Trapped.Id)
                {
                    // Hug one wall: the free lane beside the plate is wider than the player's capsule.
                    float width = DoorGap - RuntimeTrapView.ClearLaneMeters;
                    var plate = Slab(corridor, "CrushingPlate", new Vector3((DoorGap - width) * 0.5f, 0.13f, 0f), new Vector3(width, 0.07f, 1.5f),
                        RuntimeMaterialPalette.Solid(new Color(0.45f, 0.14f, 0.10f))); // rust-blood metal reads DANGER
                    plate.AddComponent<RuntimeTrapView>();
                    trapWorld = plate.transform.position;
                    Torch(corridor, new Vector3(0f, 2.35f, 0f), 4f, new Color(1f, 0.26f, 0.16f), 2f);
                }
            }

            if (!shortAdventure)
            {
                var pillar = At(ground.Pillar);
                Slab(root.transform, "Pillar", pillar + Vector3.up * 1.6f, new Vector3(DelveGround.PillarWidth, 3.3f, DelveGround.PillarWidth), rock);
                Slab(root.transform, "PillarFoot", pillar + Vector3.up * 0.2f, new Vector3(DelveGround.PillarWidth + 0.3f, 0.3f, DelveGround.PillarWidth + 0.3f), rock);
            }

            BuildWayOut(root.transform, At(ground.Ladder));
            var key = BuildKey(root.transform, At(ground.Key));
            // The copper names are a lead, and must be obtainable before entering the sealed vault.
            var chestRoom = At(shortAdventure ? ground.Middle(ground.First) : ground.Middle(ground.Last));
            var chest = BuildChest(root.transform, At(ground.Chest(shortAdventure)), chestRoom);

            FellTrees(parent, root.transform, ground);

            // Footprint bounds for the proof topdown camera.
            var footprint = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var room in rooms) footprint.Encapsulate(new Bounds(At(ground.Middle(room)), new Vector3(room.Width, 0f, room.Height)));

            var dwellers = new List<Vector3>();
            foreach (var spot in ground.Dwellers()) dwellers.Add(World(spot));
            RuntimeDungeonLayoutInfo.Record(rooms.Count, World(ground.Middle(ground.First)), World(ground.Middle(ground.Last)),
                chest.position, root.transform.TransformPoint(footprint.center), Mathf.Max(footprint.size.x, footprint.size.z),
                dwellers, World(ground.Warden), trapWorld, key.position, sealWorld);

            Debug.Log($"[WorldDirector] multi-room delve realized: archetype={archetype.Name} rooms={rooms.Count} " +
                      $"doors={ground.Passages.Count} dwellerSpots={dwellers.Count} bossRoom=R{ground.Last.Id} keyRoom=R{ground.KeyRoom.Id} " +
                      $"seed={ground.Seed} floor={crest:0.0}m.");
            return root;
        }

        // Trees grow from 70 m outward and the far rooms reach there. No trunk may stand in a room.
        private static void FellTrees(Transform parent, Transform root, DelveGround ground)
        {
            const float clear = 2f;
            foreach (var terrain in parent.GetComponentsInChildren<Terrain>())
            {
                var grove = terrain.transform.Find("Vegetation");
                if (grove == null) continue;
                foreach (Transform tree in grove)
                {
                    var at = root.InverseTransformPoint(tree.position);
                    bool InTheWay((float X, float Z) middle, float width, float depth)
                        => Mathf.Abs(at.x - middle.X) < width * 0.5f + clear && Mathf.Abs(at.z - middle.Z) < depth * 0.5f + clear;
                    bool felled = false;
                    foreach (var room in ground.Layout.Rooms) felled |= InTheWay(ground.Middle(room), room.Width, room.Height);
                    foreach (var passage in ground.Passages)
                        felled |= InTheWay((passage.X, passage.Z), passage.Deeper ? DoorGap : passage.Span, passage.Deeper ? passage.Span : DoorGap);
                    if (felled) tree.gameObject.SetActive(false);
                }
            }
        }

        // Three names were cut into the copper, and three cuts glow in the seal. Its lamp hangs on the side one comes from.
        private static void BuildSeal(Transform corridor, float outside, Color glow)
        {
            var seal = new GameObject("BossDoor").transform;
            seal.SetParent(corridor, worldPositionStays: false);
            Slab(seal, "SealStone", new Vector3(0f, 1.35f, 0f), new Vector3(DoorGap + 0.5f, 2.7f, 0.35f),
                RuntimeMaterialPalette.Solid(new Color(0.30f, 0.28f, 0.24f)));
            for (int i = -1; i <= 1; i++)
                Slab(seal, "SealCut", new Vector3(i * 0.45f, 1.5f, 0f), new Vector3(0.1f, 1.1f - 0.2f * Mathf.Abs(i), 0.4f), RuntimeMaterialPalette.Solid(glow));
            Torch(corridor, new Vector3(0f, 2.35f, outside * 1.3f), 5f, glow, 2f);
            seal.gameObject.AddComponent<RuntimeLockedDoorView>();
        }

        // The shaft one climbed down through: a ladder in a corner under a patch of sky.
        private static void BuildWayOut(Transform root, Vector3 at)
        {
            var ladder = new GameObject("WayOut").transform;
            ladder.SetParent(root, worldPositionStays: false);
            ladder.localPosition = at;
            ladder.localRotation = Quaternion.LookRotation(-new Vector3(at.x, 0f, at.z)); // toward the middle of the room
            var wood = RuntimeMaterialPalette.Solid(new Color(0.42f, 0.31f, 0.18f));
            Slab(ladder, "RailL", new Vector3(-0.32f, 1.6f, 0f), new Vector3(0.09f, 3.2f, 0.09f), wood);
            Slab(ladder, "RailR", new Vector3(0.32f, 1.6f, 0f), new Vector3(0.09f, 3.2f, 0.09f), wood);
            for (int i = 0; i < 8; i++)
                Slab(ladder, "Rung", new Vector3(0f, 0.4f + i * 0.36f, 0f), new Vector3(0.6f, 0.06f, 0.06f), wood);
            Slab(ladder, "Sky", new Vector3(0f, 3.13f, 0f), new Vector3(1.3f, 0.04f, 1.3f), RuntimeMaterialPalette.Solid(new Color(0.88f, 0.95f, 1f)));
            Lamp(ladder, new Vector3(0f, 2.3f, 0.5f), 6f, new Color(0.80f, 0.90f, 1f), 3f);
            ladder.gameObject.AddComponent<RuntimeLadderView>();
        }

        private static Transform BuildKey(Transform root, Vector3 at)
        {
            var pedestal = new GameObject("KeyPedestal").transform;
            pedestal.SetParent(root, worldPositionStays: false);
            pedestal.localPosition = at;
            Slab(pedestal, "PedestalBase", new Vector3(0f, 0.25f, 0f), new Vector3(0.4f, 0.5f, 0.4f),
                RuntimeMaterialPalette.Solid(new Color(0.30f, 0.30f, 0.33f)));
            Slab(pedestal, "KeyGlint", new Vector3(0f, 0.62f, 0f), new Vector3(0.2f, 0.1f, 0.34f),
                RuntimeMaterialPalette.Solid(new Color(0.88f, 0.74f, 0.28f))); // tarnished gold catches the torch
            pedestal.gameObject.AddComponent<RuntimeKeyView>();
            return pedestal;
        }

        private static Transform BuildChest(Transform root, Vector3 at, Vector3 roomMiddle)
        {
            var chest = new GameObject("DungeonChest").transform;
            chest.SetParent(root, worldPositionStays: false);
            chest.localPosition = at;
            chest.localScale = Vector3.one * 1.4f; // the boss hoard reads BIGGER
            var front = roomMiddle - at;
            chest.localRotation = Quaternion.LookRotation(Mathf.Abs(front.x) > Mathf.Abs(front.z)
                ? new Vector3(front.x, 0f, 0f) : new Vector3(0f, 0f, front.z));
            Slab(chest, "ChestBody", new Vector3(0f, 0.35f, 0f), new Vector3(1.2f, 0.7f, 0.8f),
                RuntimeMaterialPalette.Solid(new Color(0.36f, 0.24f, 0.13f)));
            var lid = Slab(chest, "ChestLid", new Vector3(0f, 0.78f, -0.43f), new Vector3(1.26f, 0.18f, 0.86f),
                RuntimeMaterialPalette.Solid(new Color(0.30f, 0.20f, 0.11f)));
            Slab(chest, "ChestBand", new Vector3(0f, 0.5f, 0.41f), new Vector3(0.25f, 0.5f, 0.06f),
                RuntimeMaterialPalette.Solid(new Color(0.78f, 0.62f, 0.22f)));
            chest.gameObject.AddComponent<RuntimeChestView>().Bind(lid.transform);
            return chest;
        }

        private static float HighestGround(Transform root, Vector3 middle, float sizeX, float sizeZ)
        {
            float highest = 0f;
            int stepsX = Mathf.CeilToInt(sizeX / 2f), stepsZ = Mathf.CeilToInt(sizeZ / 2f);
            for (int x = 0; x <= stepsX; x++)
                for (int z = 0; z <= stepsZ; z++)
                    highest = Mathf.Max(highest, SampleGroundY(root.TransformPoint(
                        middle + new Vector3(sizeX * ((float)x / stepsX - 0.5f), 0f, sizeZ * ((float)z / stepsZ - 0.5f)))));
            return highest;
        }

        // A room wall along X or Z, with an optional centred 2.6m door gap (two flanking segments). Each ends inside the wall of
        // the corridor, which is the frame of the doorway.
        private static void WallWithGap(Transform parent, string name, Vector3 center, float length, bool alongX, bool gap, Material material)
        {
            if (!gap)
            {
                Slab(parent, name, center,
                    alongX ? new Vector3(length + 0.4f, WallHeight, 0.4f) : new Vector3(0.4f, WallHeight, length + 0.4f),
                    material);
                return;
            }
            float from = DoorGap * 0.5f + 0.2f, to = length * 0.5f + 0.1f;
            if (to - from <= 0.2f) return; // doorway wider than the wall — leave it fully open
            var off = (alongX ? Vector3.right : Vector3.forward) * ((from + to) * 0.5f);
            var size = alongX ? new Vector3(to - from, WallHeight, 0.4f) : new Vector3(0.4f, WallHeight, to - from);
            Slab(parent, name + "a", center - off, size, material);
            Slab(parent, name + "b", center + off, size, material);
        }

        // Ground height under a world point: ray from high above against all colliders (terrain tiles are
        // built BEFORE the dungeon in Realize, so the cast is reliable at call time).
        private static float SampleGroundY(Vector3 world)
        {
            // TAVAN-SPAWN FIX: the plain raycast hit BUILDING/MINE ROOFS on the settlement ring,
            // inflating the crest and floating the whole interior metres above the plaza. Prefer
            // terrain hits; fall back to the LOWEST hit (never a roof) when no terrain is found.
            var hits = Physics.RaycastAll(world + Vector3.up * 90f, Vector3.down, 220f);
            if (hits == null || hits.Length == 0) return 0f;
            float lowest = float.MaxValue;
            foreach (var hit in hits)
            {
                if (hit.collider is TerrainCollider || hit.collider.name.StartsWith("TerrainTile", System.StringComparison.Ordinal))
                    return hit.point.y;
                if (hit.point.y < lowest) lowest = hit.point.y;
            }
            return lowest == float.MaxValue ? 0f : lowest;
        }

        private static void Torch(Transform parent, Vector3 localPosition, float range, Color color, float intensity)
        {
            var torch = Lamp(parent, localPosition, range, color, intensity);
            Slab(torch, "Flame", Vector3.zero, new Vector3(0.14f, 0.22f, 0.14f), RuntimeMaterialPalette.Solid(new Color(1f, 0.78f, 0.38f)), solid: false);
            Slab(torch, "Chain", new Vector3(0f, 0.35f, 0f), new Vector3(0.03f, 0.55f, 0.03f), RuntimeMaterialPalette.Solid(new Color(0.12f, 0.12f, 0.13f)), solid: false);
        }

        private static Transform Lamp(Transform parent, Vector3 localPosition, float range, Color color, float intensity)
        {
            var light = new GameObject("Torch").AddComponent<Light>();
            light.transform.SetParent(parent, worldPositionStays: false);
            light.transform.localPosition = localPosition;
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light.transform;
        }

        private static GameObject Slab(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material, bool solid = true)
        {
            var box = new RuntimeBoxBatch();
            box.Add(name, Vector3.zero, size, material, solid);
            var slab = box.Build(parent)[0];
            slab.transform.localPosition = localPosition;
            return slab;
        }
    }
}
