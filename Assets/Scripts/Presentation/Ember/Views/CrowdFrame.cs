using System;
using System.Collections.Generic;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    // Positions are sampled once, before separation. Buckets hold indices only and retain no scene objects.
    public sealed class CrowdFrame
    {
        private readonly struct Neighbour : IComparable<Neighbour>
        {
            public readonly ulong Id;
            public readonly int Instance, Next;
            public readonly Vector3 At, Pace;

            public Neighbour(ulong id, int instance, Vector3 at, Vector3 pace, int next)
                => (Id, Instance, At, Pace, Next) = (id, instance, at, pace, next);
            public int CompareTo(Neighbour other)
                => Id != other.Id ? Id.CompareTo(other.Id) : Instance.CompareTo(other.Instance);
        }

        private const float Cell = 3f;
        private readonly Dictionary<Vector2Int, int> _heads = new();
        private readonly List<Neighbour> _people = new(), _near = new();
        private float _fastest;
        public int Candidates => _near.Count;

        public void Clear()
        {
            _people.Clear();
            _heads.Clear();
            _fastest = 0;
        }

        public void Add(ulong id, int instance, Vector3 at, Vector3 pace)
        {
            var key = Bucket(at);
            _people.Add(new Neighbour(id, instance, at, pace, _heads.TryGetValue(key, out int i) ? i : -1));
            _heads[key] = _people.Count - 1;
            _fastest = Mathf.Max(_fastest, pace.magnitude);
        }

        private static Vector2Int Bucket(Vector3 at)
            => new Vector2Int(Mathf.FloorToInt(at.x / Cell), Mathf.FloorToInt(at.z / Cell));

        public Vector3 Apart(int instance, float y, Vector3 feet, Vector3 aside, Vector3 pace)
        {
            _near.Clear();
            // Include both actors' possible travel and the whole lateral allowance across cell boundaries.
            float radius = PersonalSpace.Farthest + PersonalSpace.Shoulders + PersonalSpace.Ahead * (_fastest + pace.magnitude);
            var low = Bucket(feet - Vector3.one * radius);
            var high = Bucket(feet + Vector3.one * radius);
            if (radius > 24f || _people.Count < 12)
            {
                foreach (var person in _people) Consider(person);
            }
            else
            {
                for (int x = low.x; x <= high.x; x++)
                for (int z = low.y; z <= high.y; z++)
                    if (_heads.TryGetValue(new Vector2Int(x, z), out int index))
                        for (; index >= 0; index = _people[index].Next) Consider(_people[index]);
            }
            // A few neighbours, usually already ordered. List.Sort allocates a comparer on some players.
            for (int i = 1; i < _near.Count; i++)
            {
                var value = _near[i];
                int slot = i;
                while (slot > 0 && value.CompareTo(_near[slot - 1]) < 0)
                {
                    _near[slot] = _near[slot - 1];
                    slot--;
                }
                _near[slot] = value;
            }
            var at = feet + Vector3.MoveTowards(aside, Vector3.zero, .25f);
            if (Yield(ref at, 0f)) at = feet + aside;
            for (int i = 0; i < 2; i++) Yield(ref at, .5f);
            return Vector3.ClampMagnitude(at - feet, PersonalSpace.Farthest);

            void Consider(Neighbour other)
            {
                if (other.Instance != instance && Mathf.Abs(y - other.At.y) <= 1f) _near.Add(other);
            }

            bool Yield(ref Vector3 spot, float share)
            {
                bool met = false;
                foreach (var other in _near)
                {
                    var step = PersonalSpace.Step(spot - other.At, pace, other.Pace, instance, other.Instance);
                    if (step == Vector3.zero) continue;
                    if (share == 0) return true;
                    met = true;
                    spot += step * share;
                }
                return met;
            }
        }
    }
}
