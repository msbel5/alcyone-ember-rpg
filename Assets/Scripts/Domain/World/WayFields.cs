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

        public WayFields(BlockedCellSet blocked, GridPosition middle, int reach)
        {
            _side = reach * 2 + 3;
            _left = middle.X - reach - 1;
            _low = middle.Y - reach - 1;
            _open = new bool[_side * _side];
            _queue = new int[_side * _side];
            for (int i = 0; i < 8; i++) _step[i] = StepY[i] * _side + StepX[i];
            for (int y = 1; y < _side - 1; y++)
                for (int x = 1; x < _side - 1; x++) _open[y * _side + x] = !blocked.Contains(new GridPosition(_left + x, _low + y));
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
            var best = from;
            int nearest = int.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                if (steps[at + _step[i]] != left - 1 || i >= 4 && IsCorner(at, i)) continue;
                var next = new GridPosition(from.X + StepX[i], from.Y + StepY[i]);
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
            steps = _steps[(to, radius)] = new ushort[_side * _side];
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

        private bool IsIn(GridPosition cell) => cell.X > _left && cell.Y > _low && cell.X < _left + _side - 1 && cell.Y < _low + _side - 1;
        private int At(GridPosition cell) => (cell.Y - _low) * _side + cell.X - _left;
    }
}
