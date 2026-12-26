using System.Collections.Generic;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Overland;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>
    /// How far every place is from here, by road and by ship. The map, the tracker, the journal and people's talk count by
    /// this one table, so they never name two numbers for the same road. It is looked up anew when the party has moved or an
    /// hour has gone by, not with every picture.
    /// </summary>
    public sealed partial class DomainSimulationAdapter
    {
        private const double SameSpotMetres = 250d;
        private Dictionary<ulong, int> _near;
        private readonly HashSet<ulong> _overseas = new HashSet<ulong>();
        private RoadNetwork _nearRoads;
        private WorldSpot _nearSpot;
        private long _nearMinute;

        /// <summary>Minutes from here to every place one can reach, as a journey that begins now would take them.</summary>
        public IReadOnlyDictionary<ulong, int> MinutesToPlaces(bool byLand = false)
            => byLand && Roads is { } roads ? roads.Reach(PlayerSpot, _world.Time.TotalMinutes, byLand: true) : Near(exact: true);

        private Dictionary<ulong, int> Near(bool exact = false)
        {
            var roads = Roads;
            if (roads == null) return new Dictionary<ulong, int>();
            var spot = PlayerSpot;
            long now = _world.Time.TotalMinutes;
            bool same = _near != null && ReferenceEquals(roads, _nearRoads) && (exact ? spot.Equals(_nearSpot) && now == _nearMinute
                : spot.MetresTo(_nearSpot, _world.Overland) < SameSpotMetres && now / 60L == _nearMinute / 60L);
            if (same) return _near;
            _overseas.Clear();
            (_nearRoads, _nearSpot, _nearMinute) = (roads, spot, now);
            return _near = roads.Reach(spot, now, overseas: _overseas);
        }

        /// <summary>Minutes on the way there, or -1 when no way leads there.</summary>
        private int MinutesTo(ulong place)
        {
            var near = Near(exact: _overseas.Contains(place)); // a ship has its day, a road does not
            return near.TryGetValue(place, out int minutes) ? minutes : -1;
        }

        /// <summary>Where a place lies, as the bird flies. The road may set out another way.</summary>
        public string DirectionTo(ulong place)
        {
            if (_world.Overland == null || !_world.Overland.TryGetSettlement(new SettlementId(place), out var goal)) return string.Empty;
            var (east, north) = PlayerSpot.To(new WorldSpot(goal.TilePosition.X, goal.TilePosition.Y), _world.Overland);
            return east * east + north * north < 1d ? "here" : Compass(UnityEngine.Mathf.Atan2((float)east, (float)north) * UnityEngine.Mathf.Rad2Deg);
        }
    }
}
