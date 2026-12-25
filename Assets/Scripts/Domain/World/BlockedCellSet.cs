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
        private long _revision;
        private int _minX, _maxX, _minY, _maxY; // the ground all of them lie on

        public long Revision => _revision;

        /// <summary>The ways through these cells where a town is too big to search it at every step, else null.</summary>
        public WayFields Ways { get; set; }

        public int Count => _cells.Count;

        public bool Contains(GridPosition cell) => _cells.Contains(Pack(cell.X, cell.Y));

        public bool IsWall(GridPosition cell) => Contains(cell) && !_low.Contains(Pack(cell.X, cell.Y));

        /// <summary>The door that hangs in this cell. Empty where none does.</summary>
        public FixtureId DoorAt(GridPosition cell) => _doorways.TryGetValue(Pack(cell.X, cell.Y), out var door) ? door : default;

        public void Hang(FixtureId door, GridPosition doorway) => _doorways[Pack(doorway.X, doorway.Y)] = door;

        /// <param name="low">A table or a chest: in the way of the feet, not of the eye. A wall in the same cell wins.</param>
        public void Add(GridPosition cell, bool low = false)
        {
            long key = Pack(cell.X, cell.Y);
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
            => _cells.Count == 0
                || System.Math.Max(a.X, b.X) < _minX || System.Math.Min(a.X, b.X) > _maxX
                || System.Math.Max(a.Y, b.Y) < _minY || System.Math.Min(a.Y, b.Y) > _maxY;

        public void Clear()
        {
            _doorways.Clear();
            Ways = null;
            if (_cells.Count == 0) return;
            _cells.Clear();
            _low.Clear();
            _revision++;
        }

        public IEnumerable<long> PackedCells => _cells; // read-only enumeration for digest/inspection

        private static long Pack(int x, int y) => ((long)y * PackStride) + x;
    }
}
