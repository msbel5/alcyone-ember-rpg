using System.Collections.Generic;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>
    /// Dijkstra's search over the tiles of a map. Of two ways that take equally long the one with fewer ships wins, then the
    /// lower tile, so the same question has the same answer on every machine.
    /// </summary>
    internal sealed class WaySearch
    {
        public readonly long[] Cost;
        public readonly int[] Boardings, From, Dir;
        public readonly RoadNetwork.Line[] By;
        private readonly bool[] _done, _first;
        private readonly List<(long Cost, int Boardings, int At)> _heap = new List<(long, int, int)>();

        public WaySearch(int tiles)
        {
            Cost = new long[tiles];
            Boardings = new int[tiles];
            From = new int[tiles];
            Dir = new int[tiles];
            By = new RoadNetwork.Line[tiles];
            _done = new bool[tiles];
            _first = new bool[tiles];
            for (int i = 0; i < tiles; i++) From[i] = -1;
        }

        public bool Knows(int at) => From[at] >= 0;
        /// <summary>Reached straight from where the party stands, not through the middle of its tile.</summary>
        public bool First(int at) => _first[at];

        public void Reach(int at, long cost, int boardings, int from, RoadNetwork.Line by, int dir)
        {
            if (_done[at] || Knows(at) && Compare((cost, boardings, from), (Cost[at], Boardings[at], From[at])) >= 0) return;
            _first[at] = !_done[from];
            Cost[at] = cost;
            Boardings[at] = boardings;
            From[at] = from;
            By[at] = by;
            Dir[at] = dir;
            _heap.Add((cost, boardings, at));
            for (int i = _heap.Count - 1; i > 0 && Compare(_heap[i], _heap[(i - 1) / 2]) < 0; i = (i - 1) / 2) (_heap[i], _heap[(i - 1) / 2]) = (_heap[(i - 1) / 2], _heap[i]);
        }

        public bool Next(out int at)
        {
            while (_heap.Count > 0)
            {
                at = _heap[0].At;
                _heap[0] = _heap[_heap.Count - 1];
                _heap.RemoveAt(_heap.Count - 1);
                for (int i = 0; ;)
                {
                    int least = i;
                    for (int child = 2 * i + 1; child <= 2 * i + 2; child++)
                        if (child < _heap.Count && Compare(_heap[child], _heap[least]) < 0) least = child;
                    if (least == i) break;
                    (_heap[i], _heap[least]) = (_heap[least], _heap[i]);
                    i = least;
                }
                if (_done[at]) continue;
                return _done[at] = true;
            }
            at = -1;
            return false;
        }

        private static int Compare((long Cost, int Boardings, int At) a, (long Cost, int Boardings, int At) b)
            => a.Cost != b.Cost ? a.Cost.CompareTo(b.Cost) : a.Boardings != b.Boardings ? a.Boardings.CompareTo(b.Boardings) : a.At.CompareTo(b.At);
    }
}
