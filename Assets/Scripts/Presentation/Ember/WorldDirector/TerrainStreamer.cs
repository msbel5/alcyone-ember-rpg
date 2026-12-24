using System.Collections.Generic;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// Daggerfall-style streaming world: keeps a bubble of live terrain chunks around the player and loads/unloads them as
    /// the player walks, so the ground "renders as you go" and the world has no hard edge. With a <see cref="WorldGround"/>
    /// every chunk shows the real land of the world where it lies; without one it falls back to single-biome Perlin hills.
    /// The chunks count from where the scene began and keep their numbers when the whole scene is moved back to the middle
    /// (<see cref="OpenLandView"/>), so nothing is built twice for that.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TerrainStreamer : MonoBehaviour
    {
        private const float PerlinTile = 256f;
        private float _tileSize = PerlinTile;
        private int _viewRadius = 2; // (2r+1)^2 live tiles around the player
        private uint _seed;
        private BiomeKind _biome;
        private WorldGround _ground;
        private WorldSpot _corner; // of chunk 0,0, on the grid that all chunks of the world lie on
        private Vector3 _offset;   // from there to the chunk's place in the scene
        private double _zero;

        private Transform _player;
        private readonly Dictionary<Vector2Int, GameObject> _tiles = new Dictionary<Vector2Int, GameObject>();
        private Vector2Int _current = new Vector2Int(int.MinValue, int.MinValue);

        public void Initialize(uint seed, BiomeKind biome)
        {
            _seed = seed;
            _biome = biome;
            Begin();
        }

        /// <param name="origin">The spot of the world in the middle of the scene.</param>
        /// <param name="zero">Its height over the zero of the map. The scene stands on that.</param>
        public void Initialize(WorldGround ground, WorldSpot origin, double zero)
        {
            _ground = ground;
            _zero = zero;
            _tileSize = (float)WorldGround.ChunkMetres;
            double east = Mod(origin.East + WorldSpot.TileMetres / 2d), north = Mod(origin.North + WorldSpot.TileMetres / 2d);
            _corner = origin.Moved(-east, -north, ground.Map);
            _offset = new Vector3(-(float)east, 0f, -(float)north);
            Begin();

            static double Mod(double metres) => metres - System.Math.Floor(metres / WorldGround.ChunkMetres) * WorldGround.ChunkMetres;
        }

        private void Begin()
        {
            RuntimeWaterIndex.Begin(transform, _tileSize, _offset);
            // Build the initial bubble around the scene's middle NOW, so the player has ground the instant it
            // spawns (rather than one frame later when Update would first run).
            _current = new Vector2Int(0, 0);
            Refresh(_current);
            Debug.Log($"[WorldDirector] terrain streaming online (tile {_tileSize:0}m, {(_viewRadius * 2) + 1}x{(_viewRadius * 2) + 1} bubble, {(_ground != null ? "geography-bound" : "Perlin fallback")})");
        }

        // ASYNC STREAMING ("oyun her tickte kasıyor" part 2): the pure-C# sampling half of a tile runs on a
        // background task (one in flight), only the Unity object assembly happens on the main thread. The
        // initial bubble stays synchronous so the player always spawns on solid ground. Thread-safety note:
        // the ground may be asked from both sides at once, it holds nothing that changes an answer.
        private readonly Queue<Vector2Int> _pendingBuilds = new Queue<Vector2Int>();
        private readonly HashSet<Vector2Int> _queued = new HashSet<Vector2Int>();
        private System.Threading.Tasks.Task<RuntimeTerrainBuilder.TilePrecompute> _buildJob;
        private Vector2Int _buildJobKey;
        private bool _initialBubbleBuilt;

        private void Update()
        {
            if (_player == null)
            {
                var rig = GameObject.Find("PlayerRig");
                if (rig == null) return;
                _player = rig.transform;
            }

            PumpStreaming();

            var at = transform.InverseTransformPoint(_player.position) - _offset;
            var tile = new Vector2Int(Mathf.FloorToInt(at.x / _tileSize), Mathf.FloorToInt(at.z / _tileSize));
            if (tile == _current) return;
            _current = tile;
            Refresh(tile);
        }

        private bool InBubble(Vector2Int key)
            => Mathf.Abs(key.x - _current.x) <= _viewRadius && Mathf.Abs(key.y - _current.y) <= _viewRadius;

        private WorldSpot Corner(Vector2Int key) => _corner.Moved(key.x * WorldGround.ChunkMetres, key.y * WorldGround.ChunkMetres, _ground.Map);

        private GameObject Assemble(Vector2Int key, RuntimeTerrainBuilder.TilePrecompute pre)
        {
            var corner = Corner(key);
            var biome = _ground.BiomeAt(corner.Moved(_tileSize / 2f, _tileSize / 2f, _ground.Map));
            return RuntimeTerrainBuilder.BuildTileFromPrecompute(transform, key, _offset, _tileSize, biome, pre, _ground, corner);
        }

        private void PumpStreaming()
        {
            if (_buildJob != null && _buildJob.IsCompleted)
            {
                try
                {
                    var pre = _buildJob.Result;
                    if (!_tiles.ContainsKey(_buildJobKey) && InBubble(_buildJobKey))
                        _tiles[_buildJobKey] = Assemble(_buildJobKey, pre);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[WorldDirector] tile precompute failed for {_buildJobKey}: {ex.Message}");
                }
                _buildJob = null;
            }

            while (_buildJob == null && _pendingBuilds.Count > 0)
            {
                var key = _pendingBuilds.Dequeue();
                _queued.Remove(key);
                if (_tiles.ContainsKey(key) || !InBubble(key)) continue;
                _buildJobKey = key;
                var ground = _ground;
                var corner = Corner(key);
                float size = _tileSize;
                double zero = _zero;
                _buildJob = System.Threading.Tasks.Task.Run(() => RuntimeTerrainBuilder.Precompute(ground, corner, size, zero));
            }
        }

        // The FIRST bubble has to be there when the player spawns, or they would fall through a not-yet-streamed tile. The
        // land of its tiles is worked out on all cores at once, only putting it together is left to this one.
        private void FirstBubble(Vector2Int centre)
        {
            int side = _viewRadius * 2 + 1;
            var made = new RuntimeTerrainBuilder.TilePrecompute[side * side];
            Vector2Int Key(int i) => new Vector2Int(centre.x - _viewRadius + i / side, centre.y - _viewRadius + i % side);
            System.Threading.Tasks.Parallel.For(0, made.Length, i => made[i] = RuntimeTerrainBuilder.Precompute(_ground, Corner(Key(i)), _tileSize, _zero));
            for (int i = 0; i < made.Length; i++) _tiles[Key(i)] = Assemble(Key(i), made[i]);
        }

        // Schedule missing tiles in the bubble (async on the geo path after the first bubble; sync legacy);
        // destroy tiles that fell outside it.
        private void Refresh(Vector2Int centre)
        {
            if (_ground != null && !_initialBubbleBuilt) FirstBubble(centre);
            for (int dx = -_viewRadius; dx <= _viewRadius; dx++)
            {
                for (int dz = -_viewRadius; dz <= _viewRadius; dz++)
                {
                    var key = new Vector2Int(centre.x + dx, centre.y + dz);
                    if (_tiles.ContainsKey(key) || _queued.Contains(key)) continue;
                    if (_ground == null)
                    {
                        _tiles[key] = RuntimeTerrainBuilder.BuildTile(transform, key.x, key.y, _tileSize, _biome, _seed); // cheap
                        continue;
                    }
                    _pendingBuilds.Enqueue(key);
                    _queued.Add(key);
                }
            }
            _initialBubbleBuilt = true;

            var stale = new List<Vector2Int>();
            foreach (var kv in _tiles)
            {
                if (Mathf.Abs(kv.Key.x - centre.x) > _viewRadius || Mathf.Abs(kv.Key.y - centre.y) > _viewRadius)
                    stale.Add(kv.Key);
            }
            for (int i = 0; i < stale.Count; i++)
            {
                var go = _tiles[stale[i]];
                if (go != null)
                {
                    // Destroying the GameObject does NOT free the heightmap TerrainData — that leak is what
                    // made RAM grow (and the game stutter) the longer you walked. Free it explicitly. The
                    // shared per-biome material/layer are cached in RuntimeTerrainBuilder, so leave them.
                    var terrain = go.GetComponent<Terrain>();
                    if (terrain != null && terrain.terrainData != null) Destroy(terrain.terrainData);
                    Destroy(go);
                }
                _tiles.Remove(stale[i]);
            }
        }

        private void OnDestroy()
        {
            // SCENE-RELOAD LEAK ("her fast travelde kasma artıyor"): tiles that fall out of the bubble free
            // their TerrainData explicitly, but on fast travel the whole streamer dies with the scene and the
            // ~25 LIVE tiles' TerrainData (heightmap + alphamaps, several MB each) survived as orphan assets —
            // hundreds of MB leaked per journey, degrading every subsequent run. Free them all here.
            int freed = 0;
            foreach (var kv in _tiles)
            {
                var go = kv.Value;
                if (go == null) continue;
                var terrain = go.GetComponent<Terrain>();
                if (terrain != null && terrain.terrainData != null)
                {
                    Destroy(terrain.terrainData);
                    freed++;
                }
            }
            _tiles.Clear();
            _pendingBuilds.Clear();
            _queued.Clear();
            Debug.Log($"[WorldDirector] streamer shutdown: freed {freed} live TerrainData assets.");
        }
    }
}
