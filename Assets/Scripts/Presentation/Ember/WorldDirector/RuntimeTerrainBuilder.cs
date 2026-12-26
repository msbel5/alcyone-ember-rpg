using System.Collections.Generic;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// Builds ONE seamless terrain TILE for the streaming world. With a <see cref="WorldGround"/> the
    /// heightmap is the SAME continuous geography function the atlas map renders (bicubic world elevation +
    /// deterministic detail, sea/beach aware) — the walkable ground IS the map. Splat layers: biome ground,
    /// beach sand near/below the sea, rock on steep slopes, dirt on the roads; tiles that dip under sea level get a
    /// translucent water plane at the exact sea height. Without a ground (no geography registered, e.g. standalone
    /// scenes) it falls back to the legacy origin-flat Perlin hills so older scenes keep working.
    ///
    /// MEMORY: per-biome layer/material assets are cached; the per-tile TerrainData is freed by the streamer
    /// on unload (that explicit free is what stopped the "RAM grows as you walk" stutter).
    /// </summary>
    public static class RuntimeTerrainBuilder
    {
        private const int HeightmapRes = 129;   // must be 2^n + 1; keeps per-tile gen cheap for streaming
        private const float Gravel = 0.45f;     // in the earth of a road, so that it shows on sand as on grass
        private const int AlphamapRes = 129;    // the same points as the heights, two metres apart: a road is five wide
        private const float LegacyHeight = 26f; // vertical range of the old Perlin fallback
        private const float FlatRadius = 55f;
        private const float HillRampMetres = 220f;
        private const float Pattern = 250f / 28f, RockPattern = 250f / 18f; // whole patterns to a tile, or its border shows as a line
        private const float GeoRange = 700f;    // from the lowest ground of a tile up
        private const float GeoStep = GeoRange * 512f / 32766f; // tiles stand on multiples of it, so the steps of two heightmaps meet

        private static readonly Dictionary<BiomeKind, BiomeAssets> BiomeCache = new Dictionary<BiomeKind, BiomeAssets>();

        public static GameObject BuildTile(
            Transform parent, int tileX, int tileZ, float tileSize, BiomeKind biome, uint seed)
        {
            var data = new TerrainData
            {
                heightmapResolution = HeightmapRes,
                alphamapResolution = AlphamapRes,
                size = new Vector3(tileSize, LegacyHeight, tileSize),
            };
            data.SetHeights(0, 0, BuildLegacyHeights(tileX, tileZ, tileSize, seed));
            var assets = GetBiomeAssets(biome);
            data.terrainLayers = new[] { assets.Layer };
            data.SetAlphamaps(0, 0, FullCoverAlpha());

            var go = Terrain.CreateTerrainGameObject(data); // also adds a TerrainCollider
            // R2 probe/fix: force SPLAT rendering at all distances. The default 1000m basemap
            // path bakes a base map via a hidden blit shader that player builds can strip —
            // a corrupt/white basemap is the leading suspect for the albedo-independent
            // whitening (fog and ambient both acquitted by in-run A/B frames).
            go.GetComponent<Terrain>().basemapDistance = 20000f;
            go.name = $"TerrainTile_{tileX}_{tileZ}";
            go.transform.SetParent(parent, worldPositionStays: false);
            go.transform.localPosition = new Vector3(tileX * tileSize, 0f, tileZ * tileSize);
            if (assets.Material != null)
                go.GetComponent<Terrain>().materialTemplate = assets.Material;
            return go;
        }

        /// <summary>Pure-C# half of a geo tile (heights + splats + water level): NO Unity scene APIs, so the
        /// streamer can run it on a background thread and walking never pays the 129x129 sampling spike in a
        /// single frame ("oyun her tickte kasıyor" part 2).</summary>
        public sealed class TilePrecompute
        {
            public float[,] Heights;
            public float[,,] Alpha;
            public float WaterY, Base;
            public System.Collections.Generic.List<Woods.Tree> Trees;
        }

        /// <param name="corner">The spot of the world in the south-west corner of the tile.</param>
        /// <param name="zero">The height over the zero of the map on which the scene stands.</param>
        public static TilePrecompute Precompute(WorldGround ground, WorldSpot corner, float tileSize, double zero)
        {
            var samples = new GroundSample[HeightmapRes, HeightmapRes];
            var pre = new TilePrecompute { Heights = new float[HeightmapRes, HeightmapRes], Alpha = new float[AlphamapRes, AlphamapRes, 4], WaterY = float.NaN };
            double step = tileSize / (double)(HeightmapRes - 1), lowest = double.MaxValue;
            // The highest LOCAL water surface (sea or lake) under any wet sample is the tile's ONE water plane.
            for (int y = 0; y < HeightmapRes; y++)
                for (int x = 0; x < HeightmapRes; x++)
                {
                    var s = samples[y, x] = ground.At(corner.Moved(x * step, y * step, ground.Map));
                    float water = (float)(s.WaterHeight - zero);
                    if (s.IsWater && !(water <= pre.WaterY)) pre.WaterY = water;
                    lowest = System.Math.Min(lowest, s.Height - zero);
                }
            pre.Trees = Woods.In(ground, corner, tileSize);
            pre.Base = Mathf.Floor((float)lowest / GeoStep) * GeoStep;
            for (int y = 0; y < HeightmapRes; y++)
                for (int x = 0; x < HeightmapRes; x++)
                    pre.Heights[y, x] = Mathf.Clamp01((float)(samples[y, x].Height - zero - pre.Base) / GeoRange);

            // Splat weights: sand from the beach band, dirt on the road, rock from the slope, biome ground otherwise.
            for (int y = 0; y < AlphamapRes; y++)
                for (int x = 0; x < AlphamapRes; x++)
                {
                    var s = samples[y, x];
                    int x0 = Mathf.Min(x, HeightmapRes - 2), y0 = Mathf.Min(y, HeightmapRes - 2);
                    double dx = samples[y, x0 + 1].Height - samples[y, x0].Height, dz = samples[y0 + 1, x].Height - samples[y0, x].Height;
                    float slope = (float)(System.Math.Sqrt((dx * dx) + (dz * dz)) / step);

                    float track = (float)s.Track;
                    float sand = (float)s.Sand * (1f - track);
                    float rock = track * Gravel + Mathf.Clamp01((slope - 0.45f) / 0.30f) * (1f - sand - track);

                    // F5/ground variety (DFU recipe): flat ground was 100% base layer — break it with
                    // fBm-driven dirt patches (~50m features, 3 octaves). Own hash-lattice noise: pure C#,
                    // deterministic, and safe on the precompute worker thread.
                    float n = Fbm((float)((corner.East + x * step) * 0.02d), (float)((corner.North + y * step) * 0.02d));
                    float dirt = track * (1f - Gravel) + Mathf.Clamp01((n - 0.52f) / 0.18f) * 0.85f * Mathf.Max(0f, 1f - sand - rock - track * (1f - Gravel));

                    pre.Alpha[y, x, 1] = sand;
                    pre.Alpha[y, x, 2] = rock;
                    pre.Alpha[y, x, 3] = dirt;
                    pre.Alpha[y, x, 0] = Mathf.Max(0f, 1f - sand - rock - dirt);
                }
            return pre;
        }

        /// <summary>Main-thread half: turns a precompute into the live Terrain GameObject.</summary>
        public static GameObject BuildTileFromPrecompute(
            Transform parent, Vector2Int key, Vector3 offset, float tileSize, BiomeKind biome, TilePrecompute pre, WorldGround ground, WorldSpot corner)
        {
            var data = new TerrainData
            {
                heightmapResolution = HeightmapRes,
                alphamapResolution = AlphamapRes,
                size = new Vector3(tileSize, GeoRange, tileSize),
            };
            data.SetHeights(0, 0, pre.Heights);

            var assets = GetBiomeAssets(biome);
            data.terrainLayers = new[]
            {
                assets.Layer,
                GetBiomeAssets(BiomeKind.Coast).Layer,    // beach sand
                GetBiomeAssets(BiomeKind.Mountain).Layer, // steep rock
                DirtLayer(),                              // F5: noise-broken meadow patches (DFU recipe)
            };
            data.SetAlphamaps(0, 0, pre.Alpha);

            var go = Terrain.CreateTerrainGameObject(data); // also adds a TerrainCollider
            // R2 probe/fix: force SPLAT rendering at all distances. The default 1000m basemap
            // path bakes a base map via a hidden blit shader that player builds can strip —
            // a corrupt/white basemap is the leading suspect for the albedo-independent
            // whitening (fog and ambient both acquitted by in-run A/B frames).
            go.GetComponent<Terrain>().basemapDistance = 20000f;
            go.name = $"TerrainTile_{key.x}_{key.y}";
            go.transform.SetParent(parent, worldPositionStays: false);
            go.transform.localPosition = offset + new Vector3(key.x * tileSize, pre.Base, key.y * tileSize);
            Physics.SyncTransforms(); // or whoever feels for the ground in this frame finds it where the tile was made

            if (assets.Material != null)
                go.GetComponent<Terrain>().materialTemplate = assets.Material;

            if (!float.IsNaN(pre.WaterY))
            {
                AddWaterSurface(go.transform, tileSize, pre.WaterY - pre.Base); // sea OR lake level, per tile
                RuntimeWaterIndex.Register(key.x, key.y, pre.WaterY); // F3/swim: SwimView probes this
            }

            int trees = RuntimeVegetation.Plant(go.transform, go.GetComponent<Terrain>(), pre.Trees, corner);
            if (trees > 0)
                Debug.Log($"[Terrain] vegetation: {trees} trees on '{go.name}'.");
            return go;
        }

        // Deterministic 3-octave value-noise fBm (hash lattice + smoothstep) — thread-safe, no UnityEngine.
        private static float Fbm(float x, float z)
        {
            float sum = 0f, amp = 0.5f;
            for (int o = 0; o < 3; o++)
            {
                sum += amp * ValueNoise(x, z);
                x *= 2f; z *= 2f; amp *= 0.4f; // DFU persistence 0.4
            }
            return sum / 0.78f; // normalize (0.5+0.2+0.08)
        }

        private static float ValueNoise(float x, float z)
        {
            int x0 = Mathf.FloorToInt(x), z0 = Mathf.FloorToInt(z);
            float fx = x - x0, fz = z - z0;
            fx = fx * fx * (3f - 2f * fx);
            fz = fz * fz * (3f - 2f * fz);
            float a = Hash01(x0, z0), b = Hash01(x0 + 1, z0), c = Hash01(x0, z0 + 1), d = Hash01(x0 + 1, z0 + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
        }

        private static float Hash01(int x, int z)
        {
            unchecked
            {
                uint h = ((uint)x * 374761393u) ^ ((uint)z * 668265263u);
                h = (h ^ (h >> 13)) * 1274126177u;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        private static TerrainLayer _dirtLayer;
        // Deterministic 2-octave value-noise ground with per-biome palette + sparse speckle
        // highlights (blades/flowers/frost). 256px, tiled at 9m — nature at a glance, zero assets.
        private static readonly Dictionary<BiomeKind, Texture2D> NatureCache = new Dictionary<BiomeKind, Texture2D>();

        public static Texture2D NatureTexture(BiomeKind biome) // public: the settlement ground plane shares it
        {
            if (NatureCache.TryGetValue(biome, out var cached)) return cached;
            (Color dark, Color light, Color speckle) = biome switch
            {
                BiomeKind.Forest => (new Color(0.06f, 0.15f, 0.06f), new Color(0.13f, 0.24f, 0.09f), new Color(0.22f, 0.34f, 0.13f)),
                BiomeKind.Coast  => (new Color(0.55f, 0.48f, 0.33f), new Color(0.72f, 0.64f, 0.45f), new Color(0.30f, 0.42f, 0.20f)),
                BiomeKind.Desert => (new Color(0.62f, 0.50f, 0.30f), new Color(0.78f, 0.66f, 0.42f), new Color(0.54f, 0.42f, 0.26f)),
                BiomeKind.Tundra => (new Color(0.24f, 0.28f, 0.26f), new Color(0.38f, 0.43f, 0.39f), new Color(0.62f, 0.68f, 0.70f)),
                // ^ R2 CASE CLOSED: the session-long 'pale mint field' was THIS palette — the
                // start town borders TUNDRA tiles, and near-white frost + green ambient = mint.
                // Twelve render/geology probes chased the wrong layer; the pixel matched the
                // palette all along. Muted cold-steppe keeps frost speckles for the sparkle.
                BiomeKind.Swamp  => (new Color(0.14f, 0.20f, 0.12f), new Color(0.24f, 0.30f, 0.16f), new Color(0.34f, 0.38f, 0.22f)),
                _                => (new Color(0.10f, 0.20f, 0.07f), new Color(0.20f, 0.33f, 0.12f), new Color(0.33f, 0.46f, 0.16f)), // plains grass
            };

            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true)
            { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            uint seedBase = (uint)(1000 + (int)biome);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Three octaves: MACRO (64px ≈ 2.3m) survives mip-averaging at distance —
                // without it the ground collapsed to a flat pale wash past ~15m (R1 finding).
                float n = 0.45f * LatticeNoise(x, y, 64, seedBase ^ 0x51ED270Bu)
                        + 0.40f * LatticeNoise(x, y, 16, seedBase)
                        + 0.15f * LatticeNoise(x, y, 4, seedBase ^ 0x9E3779B9u);
                n = Mathf.Clamp01((n - 0.5f) * 1.6f + 0.5f); // contrast push — mips flatten, we pre-sharpen
                var color = Color.Lerp(dark, light, n);
                uint h = Hash((uint)x * 374761393u ^ (uint)y * 668265263u ^ seedBase);
                if ((h & 63u) == 0u) color = speckle; // sparse blades/flowers/frost
                // URP TerrainLitPasses.SplatmapMix uses alpha as smoothness when the
                // diffuse map has alpha, overriding TerrainLayer.smoothness.
                // Opaque grass used to reflect the sky like a sheet of water.
                color.a = 0f;
                pixels[y * size + x] = color;
            }
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            NatureCache[biome] = texture;
            return texture;
        }

        private static float LatticeNoise(int x, int y, int cell, uint seed)
        {
            int gx = x / cell, gy = y / cell;
            float fx = (x % cell) / (float)cell, fy = (y % cell) / (float)cell;
            int wrap = 256 / cell;
            float V(int cx, int cy) => (Hash((uint)(((cx % wrap + wrap) % wrap) * 2246822519L
                ^ ((cy % wrap + wrap) % wrap) * 3266489917L) ^ seed) & 0xFFFF) / 65536f;
            float top = Mathf.Lerp(V(gx, gy), V(gx + 1, gy), fx);
            float bottom = Mathf.Lerp(V(gx, gy + 1), V(gx + 1, gy + 1), fx);
            return Mathf.Lerp(top, bottom, fy);
        }

        private static uint Hash(uint value)
        {
            unchecked { value = (value ^ (value >> 15)) * 2654435761u; return value ^ (value >> 13); }
        }

        private static TerrainLayer DirtLayer()
        {
            if (_dirtLayer != null) return _dirtLayer;
            var texture = NatureTexture(BiomeKind.Desert); // earthy noise doubles as the meadow-break dirt
            _dirtLayer = new TerrainLayer { diffuseTexture = texture, tileSize = Vector2.one * Pattern, tileOffset = Vector2.one * Pattern / 2f, smoothness = 0f, metallic = 0f };
            return _dirtLayer;
        }

        // Translucent sea/lake plane at the exact sampler sea height (OpenMW recipe: flat quad, no collider).
        private static void AddWaterSurface(Transform tile, float tileSize, float localY)
        {
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane); // Unity Plane = 10m across at scale 1
            water.name = "Water";
            var collider = water.GetComponent<Collider>();
            if (collider != null) Object.Destroy(collider); // visual surface only; swimming is future work
            water.transform.SetParent(tile, worldPositionStays: false);
            water.transform.localPosition = new Vector3(tileSize * 0.5f, localY, tileSize * 0.5f);
            water.transform.localScale = new Vector3(tileSize / 10f, 1f, tileSize / 10f);
            var renderer = water.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = RuntimeMaterialPalette.Water();
                // One log per water sheet: lets a playtest log answer "was that black thing OUR water, and
                // with which shader?" instead of guessing from screenshots.
                Debug.Log($"[Terrain] water sheet under '{tile.name}' at local y={localY:0.#} shader='{renderer.sharedMaterial.shader?.name}'");
                // No shadows on the water sheet: at low sun angles the shore-bowl rim shadowed the ENTIRE
                // plane, which is exactly the "black area outside town" the playtest reported.
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        // Legacy continuous height function (origin-flat + Perlin hills) for scenes without world geography.
        private static float[,] BuildLegacyHeights(int tileX, int tileZ, float tileSize, uint seed)
        {
            var heights = new float[HeightmapRes, HeightmapRes];
            float metresPerSample = tileSize / (HeightmapRes - 1);
            float ox = seed % 619, oz = seed % 397;
            for (int y = 0; y < HeightmapRes; y++)
            {
                for (int x = 0; x < HeightmapRes; x++)
                {
                    float wx = (tileX * tileSize) + (x * metresPerSample);
                    float wz = (tileZ * tileSize) + (y * metresPerSample);
                    float dist = Mathf.Sqrt((wx * wx) + (wz * wz));
                    if (dist <= FlatRadius) { heights[y, x] = 0f; continue; }

                    float ramp = Mathf.Clamp01((dist - FlatRadius) / HillRampMetres);
                    float n = Mathf.PerlinNoise((wx * 0.012f) + ox, (wz * 0.012f) + oz);
                    heights[y, x] = ramp * ramp * (0.10f + (0.55f * n));
                }
            }
            return heights;
        }

        // Create (once) and cache the biome's terrain layer + URP material, so streamed tiles share them.
        private static BiomeAssets GetBiomeAssets(BiomeKind biome)
        {
            if (BiomeCache.TryGetValue(biome, out var cached)) return cached;

            // 10/10 R1: outdoor biomes wear PROCEDURAL NATURE, not recycled interior floor
            // plates — the env_* cobbles read as bathroom tile across whole landscapes (the
            // buyer-score's single loudest complaint). Rock biomes keep their stony plates.
            bool rocky = biome == BiomeKind.Mountain || biome == BiomeKind.Ash;
            var texture = rocky
                ? (RuntimeMaterialPalette.LoadGeneratedTexture(RuntimeMaterialPalette.GroundTextureId(biome))
                   ?? SolidTexture(RuntimeMaterialPalette.GroundColor(biome)))
                : NatureTexture(biome);
            var tint = RuntimeMaterialPalette.GroundColor(biome);
            var layer = new TerrainLayer
            {
                diffuseTexture = texture,
                tileSize = Vector2.one * (rocky ? RockPattern : Pattern),
                tileOffset = Vector2.one * (rocky ? RockPattern : Pattern) / 2f, // its edge shows, and roads run along the border of a tile
                // R2 ROOT CAUSE: TerrainLayer's DEFAULT smoothness (0.5) turns flat ground into
                // a grazing-angle SKY MIRROR — the albedo-independent pale wash that survived
                // fog/ambient/basemap acquittals. Ground is matte. Full stop.
                smoothness = 0f,
                metallic = 0f,
                diffuseRemapMin = Vector4.zero,
                // Nature textures carry their own palette — remap only the rocky plates.
                diffuseRemapMax = rocky
                    ? new Vector4(
                        Mathf.Lerp(1f, tint.r, 0.55f), Mathf.Lerp(1f, tint.g, 0.55f), Mathf.Lerp(1f, tint.b, 0.55f), 1f)
                    : Vector4.one,
            };

            // The terrain shader is force-included at build time (Windows64BuildMenu.EnsureRuntimeShadersIncluded),
            // but fall back robustly so the ground is NEVER the magenta "missing shader" colour.
            var shader = Shader.Find("Universal Render Pipeline/Terrain/Lit");
            Material material;
            if (shader != null)
            {
                material = new Material(shader);
            }
            else
            {
                var lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = lit != null ? new Material(lit) : null;
                if (material != null && texture != null)
                {
                    material.mainTexture = texture;
                    if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
                    if (material.HasProperty("_BaseMap_ST")) material.SetTextureScale("_BaseMap", new Vector2(18f, 18f));
                }
            }

            var assets = new BiomeAssets(layer, material);
            BiomeCache[biome] = assets;
            return assets;
        }

        private static float[,,] FullCoverAlpha()
        {
            var alpha = new float[AlphamapRes, AlphamapRes, 1];
            for (int y = 0; y < AlphamapRes; y++)
                for (int x = 0; x < AlphamapRes; x++)
                    alpha[y, x, 0] = 1f;
            return alpha;
        }

        private static Texture2D SolidTexture(Color color)
        {
            var t = new Texture2D(2, 2) { wrapMode = TextureWrapMode.Repeat };
            t.SetPixels(new[] { color, color, color, color });
            t.Apply();
            return t;
        }

        private readonly struct BiomeAssets
        {
            public BiomeAssets(TerrainLayer layer, Material material) { Layer = layer; Material = material; }
            public TerrainLayer Layer { get; }
            public Material Material { get; }
        }
    }
}
