using System.Collections.Generic;
using EmberCrpg.Domain.Actors;

// Design note:
// B10 §A2: sim-blocked-cell store. Backing = HashSet<long> keyed by ((long)y * PackStride) + x,
// packed as (y*Stride + x) so a future pathfinder can reuse the same encoding without re-scanning.
// DERIVED state — never serialized. Rebuilt after any load via a HydrateBlockedCells re-call on
// the same seam that runs EnsureInvariants (see WorldState). Revision bumps on any mutation so
// a future path cache can invalidate for free when buildings/blockers change.
namespace EmberCrpg.Domain.World
{
    /// <summary>Cheap O(1) blocker probe over packed (x,y) cells. Zero per-tick allocation.</summary>
    public sealed class BlockedCellSet
    {
        // 1e6 stride keeps a long key collision-free for any grid up to a million cells per axis
        // (settlement grids are ~30 cells wide; overland is single-tile). Long, not int, so packs
        // never wrap on the site-metre coords hydrated from settlement.TileX * 40000.
        private const long PackStride = 1_000_000L;

        private readonly HashSet<long> _cells = new HashSet<long>();
        private readonly HashSet<long> _low = new HashSet<long>(); // solid too, but one looks and strikes over it
        private readonly Dictionary<long, FixtureId> _doorways = new Dictionary<long, FixtureId>(); // one walks through, and looks through while the door is open
        private readonly HashSet<long> _upstairs = new HashSet<long>(); // the other way round: up there only what is floor carries anybody
        private readonly List<(GridPosition Below, GridPosition Above)> _stairs = new List<(GridPosition, GridPosition)>();
        private long _revision;
        private int _minX, _maxX, _minY, _maxY; // the ground all of them lie on

        public long Revision => _revision;

        /// <summary>The ways through these cells where a town is too big to search it at every step, else null.</summary>
        public WayFields Ways { get; set; }

        private System.Func<GridPosition, bool> _isTrunk; // null where nobody knows of any trees
        private GridPosition _wood;
        private int _woodReach;

        /// <summary>The trees of the land round the player: one walks round a trunk and looks past it. Farther off nobody asks.</summary>
        public void Plant(System.Func<GridPosition, bool> isTrunk, GridPosition middle, int reach) => (_isTrunk, _wood, _woodReach) = (isTrunk, middle, reach);

        /// <summary>The party has gone on, and the land round it is another. What people walk round follows from where the party is,
        /// the same after a load as before it.</summary>
        public void MoveWood(GridPosition middle) => _wood = middle;

        public bool HasTrees => _isTrunk != null;

        private bool IsTrunk(GridPosition cell) => _isTrunk != null && System.Math.Abs(cell.X - _wood.X) <= _woodReach && System.Math.Abs(cell.Y - _wood.Y) <= _woodReach && _isTrunk(cell);

        public int Count => _cells.Count;

        public bool Contains(GridPosition cell) => cell.Floor != 0 ? IsHere(cell) && !_upstairs.Contains(Pack(cell)) : _cells.Contains(Pack(cell)) || IsTrunk(cell);

        public bool IsWall(GridPosition cell) => cell.Floor != 0 ? Contains(cell) && !_low.Contains(Pack(cell)) : _cells.Contains(Pack(cell)) && !_low.Contains(Pack(cell));

        /// <summary>The door that hangs in this cell. Empty where none does.</summary>
        public FixtureId DoorAt(GridPosition cell) => _doorways.TryGetValue(Pack(cell), out var door) ? door : default;

        public void Hang(FixtureId door, GridPosition doorway) => _doorways[Pack(doorway)] = door;

        /// <summary>The stairs of the town: the cell before the lowest step, and the lowest step. Whoever stands on a step is upstairs.</summary>
        public IReadOnlyList<(GridPosition Below, GridPosition Above)> Stairs => _stairs;
        public void Join(GridPosition below, GridPosition above) => _stairs.Add((below, above));

        /// <summary>A cell of an upper floor.</summary>
        /// <param name="free">Nothing stands there. What does is as high as a table or a railing, and one looks over it.</param>
        public void AddUpstairs(GridPosition cell, bool free)
        {
            if (free) _upstairs.Add(Pack(cell)); else _low.Add(Pack(cell));
        }

        // In a town where the party is not, nobody knows the walls, and people are where they want to be.
        private bool IsHere(GridPosition cell) => _cells.Count > 0 && cell.X >= _minX && cell.X <= _maxX && cell.Y >= _minY && cell.Y <= _maxY;

        /// <param name="low">A table or a chest: in the way of the feet, not of the eye. A wall in the same cell wins.</param>
        public void Add(GridPosition cell, bool low = false)
        {
            long key = Pack(cell);
            if (!_cells.Add(key))
            {
                if (!low) _low.Remove(key);
                return;
            }
            if (low) _low.Add(key);
            _revision++;
            bool first = _cells.Count == 1;
            _minX = first ? cell.X : System.Math.Min(_minX, cell.X);
            _maxX = first ? cell.X : System.Math.Max(_maxX, cell.X);
            _minY = first ? cell.Y : System.Math.Min(_minY, cell.Y);
            _maxY = first ? cell.Y : System.Math.Max(_maxY, cell.Y);
        }

        /// <summary>True when the box between two cells lies clear of every blocked one.</summary>
        public bool IsClearBetween(GridPosition a, GridPosition b)
            => (_isTrunk == null || IsBeside(a, b, _wood.X - _woodReach, _wood.X + _woodReach, _wood.Y - _woodReach, _wood.Y + _woodReach))
                && (_cells.Count == 0 || IsBeside(a, b, _minX, _maxX, _minY, _maxY));

        private static bool IsBeside(GridPosition a, GridPosition b, int minX, int maxX, int minY, int maxY)
            => System.Math.Max(a.X, b.X) < minX || System.Math.Min(a.X, b.X) > maxX || System.Math.Max(a.Y, b.Y) < minY || System.Math.Min(a.Y, b.Y) > maxY;

        public void Clear()
        {
            _doorways.Clear();
            _upstairs.Clear();
            _stairs.Clear();
            Ways = null;
            _isTrunk = null;
            if (_cells.Count == 0) return;
            _cells.Clear();
            _low.Clear();
            _revision++;
        }

        public IEnumerable<long> PackedCells => _cells; // read-only enumeration for digest/inspection

        private static long Pack(GridPosition cell) => cell.Floor * 1_000_000_000_000_000L + ((long)cell.Y * PackStride) + cell.X;
    }
}
