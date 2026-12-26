using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;

namespace EmberCrpg.Domain.World
{
    /// <summary>
    /// The ways through one big town, each worked out once from the place somebody goes to. A search from where they stand
    /// would look over half the town again with every step of every person, and give up on the far end of it. Derived from
    /// the blocked cells and never saved.
    /// </summary>
    public sealed class WayFields
    {
        private const int Most = 256; // goals remembered, the oldest goes first
        private static readonly int[] StepX = { 1, 0, -1, 0, 1, -1, -1, 1 }, StepY = { 0, 1, 0, -1, 1, 1, -1, -1 };

        private readonly int _side, _left, _low; // with a rim of blocked cells, so that no step ever leaves the grid
        private readonly bool[] _open;
        private readonly int[] _queue, _step = new int[8];
        private readonly Dictionary<(GridPosition Goal, int Radius), ushort[]> _steps = new Dictionary<(GridPosition, int), ushort[]>();
        private readonly Queue<(GridPosition, int)> _order = new Queue<(GridPosition, int)>();

        // The upper floor of a house lies in rows of its own behind the ground, with a rim as well. Its stair joins the two.
        private readonly struct Loft
        {
            public Loft(int minX, int maxX, int minY, int maxY, int row, int below, int above, GridPosition foot, GridPosition step)
                => (MinX, MaxX, MinY, MaxY, Row, Below, Above, Foot, Step) = (minX, maxX, minY, maxY, row, below, above, foot, step);

            public readonly int MinX, MaxX, MinY, MaxY, Row, Below, Above;
            public readonly GridPosition Foot, Step;
        }

        private readonly List<Loft> _lofts = new List<Loft>();

        public WayFields(BlockedCellSet blocked, GridPosition middle, int reach)
        {
            _side = reach * 2 + 3;
            _left = middle.X - reach - 1;
            _low = middle.Y - reach - 1;
            for (int i = 0; i < 8; i++) _step[i] = StepY[i] * _side + StepX[i];
            int rows = _side;
            var rooms = new List<HashSet<GridPosition>>();
            foreach (var (foot, step) in blocked.Stairs)
            {
                var room = Room(blocked, step);
                int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue;
                foreach (var cell in room) (minX, maxX, minY, maxY) = (Math.Min(minX, cell.X), Math.Max(maxX, cell.X), Math.Min(minY, cell.Y), Math.Max(maxY, cell.Y));
                if (room.Count == 0 || minX - 1 <= _left || maxX + 1 >= _left + _side - 1 || !IsIn(foot)) continue;
                rooms.Add(room);
                _lofts.Add(new Loft(minX, maxX, minY, maxY, rows + 1, At(foot), (rows + 1 + step.Y - minY) * _side + step.X - _left, foot, step));
                rows += maxY - minY + 3;
            }
            _open = new bool[_side * rows];
            _queue = new int[_side * rows];
            for (int y = 1; y < _side - 1; y++)
                for (int x = 1; x < _side - 1; x++) _open[y * _side + x] = !blocked.Contains(new GridPosition(_left + x, _low + y));
            foreach (var room in rooms) foreach (var cell in room) _open[At(cell)] = true;
        }

        // Everything one can walk to up there.
        private static HashSet<GridPosition> Room(BlockedCellSet blocked, GridPosition from)
        {
            var room = new HashSet<GridPosition>();
            var next = new Queue<GridPosition>();
            if (!blocked.Contains(from) && room.Add(from)) next.Enqueue(from);
            while (next.Count > 0 && room.Count < 4096)
            {
                var at = next.Dequeue();
                for (int i = 0; i < 4; i++)
                {
                    var cell = at.Translate(StepX[i], StepY[i]);
                    if (!blocked.Contains(cell) && room.Add(cell)) next.Enqueue(cell);
                }
            }
            return room;
        }

        /// <summary>Goals worked out so far, for whoever measures.</summary>
        public int Worked { get; private set; }

        /// <summary>The next step of the shortest way. False when either end lies outside the town.</summary>
        public bool TryStep(GridPosition from, GridPosition to, int goalRadius, out MovementStepResult step)
        {
            step = default;
            if (!IsIn(from) || !IsIn(to)) return false;
            var steps = StepsTo(to, goalRadius);
            int at = At(from), left = steps[at];
            if (left == 0 && !_open[at]) // somebody pressed against a wall begins from the nearest cell that is none
                for (int i = 0; i < 8; i++) if (steps[at + _step[i]] is var beside && beside > 0 && (left == 0 || beside < left - 1)) left = beside + 1;
            if (left <= 1)
            {
                step = new MovementStepResult(left == 0 ? MovementStepOutcome.NoRoute : MovementStepOutcome.Arrived, from);
                return true;
            }
            foreach (var loft in _lofts)
                if (at == loft.Below && steps[loft.Above] == left - 1 || at == loft.Above && steps[loft.Below] == left - 1)
                {
                    step = new MovementStepResult(MovementStepOutcome.Moved, at == loft.Below ? loft.Step : loft.Foot);
                    return true;
                }
            var best = from;
            int nearest = int.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                if (steps[at + _step[i]] != left - 1 || i >= 4 && _open[at] && IsCorner(at, i)) continue; // out of a wall one comes any way
                var next = from.Translate(StepX[i], StepY[i]);
                int off = Math.Abs(next.X - to.X) + Math.Abs(next.Y - to.Y);
                if (off >= nearest) continue;
                nearest = off;
                best = next;
            }
            step = new MovementStepResult(MovementStepOutcome.Moved, best);
            return true;
        }

        // Steps to go from each cell and one more, 0 where no way leads.
        private ushort[] StepsTo(GridPosition to, int radius)
        {
            if (_steps.TryGetValue((to, radius), out var steps)) return steps;
            if (_order.Count >= Most) _steps.Remove(_order.Dequeue());
            Worked++;
            steps = _steps[(to, radius)] = new ushort[_open.Length];
            _order.Enqueue((to, radius));
            int first = 0, last = 0;
            for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    var cell = to.Translate(x, y);
                    if (!IsIn(cell) || !_open[At(cell)]) continue;
                    steps[At(cell)] = 1;
                    _queue[last++] = At(cell);
                }
            while (first < last)
            {
                int cell = _queue[first++];
                ushort more = (ushort)(steps[cell] + 1);
                foreach (var loft in _lofts)
                {
                    int across = cell == loft.Below ? loft.Above : cell == loft.Above ? loft.Below : -1;
                    if (across < 0 || steps[across] != 0 || !_open[across]) continue;
                    steps[across] = more;
                    _queue[last++] = across;
                }
                for (int i = 0; i < 8; i++)
                {
                    int next = cell + _step[i];
                    if (steps[next] != 0 || !_open[next] || i >= 4 && IsCorner(cell, i)) continue;
                    steps[next] = more;
                    _queue[last++] = next;
                }
            }
            return steps;
        }

        // Nobody squeezes through between two walls that touch.
        private bool IsCorner(int cell, int diagonal) => !_open[cell + StepX[diagonal]] && !_open[cell + StepY[diagonal] * _side];

        private bool IsIn(GridPosition cell) => cell.Floor != 0 ? LoftOf(cell) >= 0 : cell.X > _left && cell.Y > _low && cell.X < _left + _side - 1 && cell.Y < _low + _side - 1;
        private int At(GridPosition cell)
        {
            if (cell.Floor == 0) return (cell.Y - _low) * _side + cell.X - _left;
            var loft = _lofts[LoftOf(cell)];
            return (loft.Row + cell.Y - loft.MinY) * _side + cell.X - _left;
        }

        private int LoftOf(GridPosition cell)
        {
            for (int i = 0; i < _lofts.Count; i++)
                if (cell.X >= _lofts[i].MinX && cell.X <= _lofts[i].MaxX && cell.Y >= _lofts[i].MinY && cell.Y <= _lofts[i].MaxY) return i;
            return -1;
        }
    }
}
