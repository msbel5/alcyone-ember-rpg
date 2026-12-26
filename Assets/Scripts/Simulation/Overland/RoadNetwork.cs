using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>A way to a place, or the reason why there is none.</summary>
    public sealed class RoutePlan
    {
        public string Refusal;
        public List<JourneyLeg> Legs = new List<JourneyLeg>();
        public bool Found => Refusal == null;
        public int Minutes => Legs.Sum(leg => leg.Wait + leg.Minutes);
        public int Fare => Legs.Sum(leg => leg.Fare);
        public int Boardings => Legs.Count(leg => leg.Fare > 0);
        public int Days => RoadNetwork.DaysOf(Minutes);

        /// <summary>The same way for somebody who has no gold and pays with their hands. No captain is short of crew every day, so
        /// each passage waits three days longer. Nobody is held on a shore by an empty purse.</summary>
        public RoutePlan ForWork()
        {
            var way = new RoutePlan { Refusal = Refusal };
            foreach (var leg in Legs)
            {
                var copy = leg.Copy();
                if (copy.Fare > 0) (copy.Fare, copy.Wait) = (0, copy.Wait + 3 * RoadNetwork.DayMinutes);
                way.Legs.Add(copy);
            }
            return way;
        }
    }

    /// <summary>
    /// The roads and the ships of one world and the one service that finds a way over them. The map asks it, and the
    /// journey walks what it answered. Roads follow what the world's history built, are laid tile by tile over passable
    /// land, and join every settlement of a landmass. A mountain is crossed only where a road does. Ships sail between
    /// harbours on fixed days. Everything follows from the map, so the same world always has the same ways.
    /// </summary>
    public sealed class RoadNetwork
    {
        /// <summary>Raised when the same map would give other ways. A journey keeps the way it was agreed to.</summary>
        public const int Rules = 1;
        /// <summary>One day for a tile of level road, 40 km.</summary>
        public const int DayMinutes = 1440;
        public const int ShipMinutes = 360; // for a tile: 160 km from morning to morning
        /// <summary>How long that is in days, as every page writes it: a day that has begun counts.</summary>
        public static int DaysOf(int minutes) => (minutes + DayMinutes - 1) / DayMinutes;
        private const int DepartureHour = 7, SmallestSea = 12, LinesOfAHarbour = 3;

        // North, east, south and west, then the four slanting ones with the two straight steps each lies between.
        private static readonly (int X, int Y)[] Steps = { (0, -1), (1, 0), (0, 1), (-1, 0), (1, -1), (1, 1), (-1, 1), (-1, -1) };
        private static readonly int[] Beside = { 0, 0, 0, 0, 1, 1, 3, 3 }, Ahead = { 0, 0, 0, 0, 0, 2, 2, 0 };
        private static int Back(int dir) => dir < 4 ? (dir + 2) % 4 : 4 + (dir - 2) % 4;

        private enum Ground { Open, Land, Water }
        private static readonly ConditionalWeakTable<OverlandMap, RoadNetwork> Known = new ConditionalWeakTable<OverlandMap, RoadNetwork>();

        /// <summary>A ship that goes back and forth between two harbours.</summary>
        public sealed class Line
        {
            public int From, To; // tiles of the two harbours
            public int[] Tiles;  // from the first water after From to To itself
            public int Minutes, EveryDays, Phase, Seat; // gold for one traveller
            /// <summary>The shore of a ferry on which one boards without paying, or -1. The way out has paid for it.</summary>
            public int PaidBackAt = -1;
            public int SeatFrom(int quay) => quay == PaidBackAt ? 0 : Seat;
        }

        private readonly OverlandMap _map;
        private readonly int _width, _height;
        private readonly bool[] _land, _mountain;
        private readonly double[] _rough, _metres;
        private readonly byte[] _road;
        private readonly bool _level; // two neighbours and the road between them
        private readonly IReadOnlyList<Ferry> _ferries;
        private readonly List<Line> _lines = new List<Line>();
        private readonly Dictionary<int, List<Line>> _linesAt = new Dictionary<int, List<Line>>();

        /// <summary>The network of a map, laid the first time somebody asks. Safe to ask for beside the game.</summary>
        public static RoadNetwork Of(OverlandMap map)
        {
            if (map == null) return null;
            var known = Known.GetValue(map, Lay);
            if (ReferenceEquals(known._ferries, map.Ferries)) return known;
            Known.Remove(map); // a boat has been launched since, or another game of the same world was loaded
            return Known.GetValue(map, Lay);
        }

        private static RoadNetwork Lay(OverlandMap map)
        {
            OverlandMapGeographyStore.TryGet(map, out var geography);
            return new RoadNetwork(map, (x, y) => geography == null || geography.IsLand(x, y),
                (x, y) => geography == null ? 0d : geography.Elevation(x, y) * WorldDirector.WorldGeoSampler.HeightScaleMeters, OverlandMapRoadStore.Of(map));
        }

        public RoadNetwork(OverlandMap map, Func<int, int, bool> isLand, Func<int, int, double> metres, IReadOnlyList<(SettlementId From, SettlementId To)> built)
        {
            _map = map;
            _width = map.Width;
            _height = map.Height;
            int count = _width * _height;
            _land = new bool[count];
            _mountain = new bool[count];
            _rough = new double[count];
            _metres = new double[count];
            _road = new byte[count];
            _level = map.Settlements.Count <= 2;
            for (int i = 0; i < count; i++)
            {
                int x = i % _width, y = i / _width;
                _land[i] = isLand(x, y) || map.TileAt(x, y).SettlementIds.Count > 0; // a settlement stands on land, whatever the coarse map says
                _mountain[i] = map.TileAt(x, y).Biome == BiomeKind.Mountain && map.TileAt(x, y).SettlementIds.Count == 0;
                _rough[i] = Roughness(map.TileAt(x, y).Biome);
                _metres[i] = metres(x, y);
            }
            LayRoads(built ?? Array.Empty<(SettlementId, SettlementId)>());
            if (!_level) OpenLines();
            _ferries = map.Ferries;
            foreach (var ferry in _ferries) Launch(Index(ferry.FromX, ferry.FromY), Index(ferry.ToX, ferry.ToY));
        }

        public IReadOnlyList<Line> Lines => _lines;
        public bool IsLand(int x, int y) => _land[Index(x, y)];
        public bool HasRoad(int x, int y) => _road[Index(x, y)] != 0;
        public bool HasRoad(int x, int y, int toX, int toY)
        {
            for (int dir = 0; dir < 8; dir++)
                if ((_road[Index(x, y)] & 1 << dir) != 0 && Step(Index(x, y), dir) == Index(toX, toY)) return true;
            return false;
        }

        // What history's own table says about the same land, brought to a scale on which one walks it.
        private static double Roughness(BiomeKind biome) => biome switch
        {
            BiomeKind.Forest => 1.3, BiomeKind.Coast => 1.1, BiomeKind.Swamp => 1.6, BiomeKind.Desert => 2.2, BiomeKind.Tundra => 2.1,
            BiomeKind.Ash => 1.8, BiomeKind.Mountain => 6.8, _ => 1d,
        };

        // ----- finding a way

        /// <param name="from">Where the party stands. Off the middle of a tile the first leg is only as long as it really is.</param>
        /// <param name="now">Minutes of the world's clock. Ships leave on their days.</param>
        /// <param name="travellers">How many want a seat on board.</param>
        public RoutePlan Plan(WorldSpot from, SettlementId to, long now, int travellers = 1, bool byLand = false)
        {
            if (!_map.TryGetSettlement(to, out var goal)) return new RoutePlan { Refusal = "That place is not on your map." };
            int start = Index(from.X, from.Y), end = Index(goal.TilePosition.X, goal.TilePosition.Y);
            var search = new WaySearch(_width * _height);
            if (Explore(search, from, now, byLand, end)) return Told(search, start, end, now, from.MetresTo(new WorldSpot(from.X, from.Y), _map), travellers);
            var mass = Masses();
            bool harbour = _linesAt.Keys.Any(at => mass[at] == mass[end]);
            return new RoutePlan { Refusal = mass[start] == mass[end] ? $"The mountains shut every way to {goal.Name}."
                : harbour ? byLand ? $"No road leads to {goal.Name}, only ships do." : $"Ships sail to {goal.Name}, but none leaves from this shore."
                : $"{goal.Name} lies across the water and no ship sails there." };
        }

        // Spreads from where the party stands until it comes to the goal, or over all that can be reached.
        private bool Explore(WaySearch search, WorldSpot from, long now, bool byLand, int end)
        {
            int start = Index(from.X, from.Y);
            // The middle of the tile, or straight on to a neighbour the tile opens to.
            double off = Math.Sqrt(from.East * from.East + from.North * from.North);
            if (_land[start]) search.Reach(start, now + Pace(off, HasRoad(from.X, from.Y) ? 1d : _rough[start]), 0, start, null, -1);
            for (int dir = 0; off > 1d && dir < 8; dir++)
            {
                int next = Step(start, dir), whole = LandMinutes(start, dir);
                if (whole <= 0) continue;
                double metres = from.MetresTo(new WorldSpot(next % _width, next / _width), _map);
                search.Reach(next, now + (long)Math.Round(whole * metres / (WorldSpot.TileMetres * Length(dir))), 0, start, null, dir);
            }
            while (search.Next(out int at))
            {
                if (at == end) return true;
                for (int dir = 0; dir < 8; dir++)
                {
                    int minutes = LandMinutes(at, dir);
                    if (minutes > 0) search.Reach(Step(at, dir), search.Cost[at] + minutes, search.Boardings[at], at, null, dir);
                }
                if (byLand || !_linesAt.TryGetValue(at, out var lines)) continue;
                foreach (var line in lines)
                    search.Reach(line.From == at ? line.To : line.From, search.Cost[at] + WaitFor(line, search.Cost[at]) + line.Minutes, search.Boardings[at] + 1, at, line, -1);
            }
            return false;
        }

        /// <summary>Minutes to every place that can be reached, in one search.</summary>
        /// <param name="overseas">Takes the places one comes to on board. Their minutes change with the days on which ships leave.</param>
        public Dictionary<ulong, int> Reach(WorldSpot from, long now, bool byLand = false, ICollection<ulong> overseas = null)
        {
            var search = new WaySearch(_width * _height);
            Explore(search, from, now, byLand, -1);
            var minutes = new Dictionary<ulong, int>();
            foreach (var place in _map.Settlements)
            {
                int at = Index(place.TilePosition.X, place.TilePosition.Y);
                if (!search.Knows(at)) continue;
                minutes[place.Id.Value] = (int)(search.Cost[at] - now);
                if (search.Boardings[at] > 0) overseas?.Add(place.Id.Value);
            }
            return minutes;
        }

        /// <summary>Minutes to every tile one can come to, by index, and -1 for the others.</summary>
        public int[] MinutesToTiles(WorldSpot from, bool byLand)
        {
            var search = new WaySearch(_width * _height);
            Explore(search, from, 0, byLand, -1);
            var minutes = new int[_width * _height];
            for (int at = 0; at < minutes.Length; at++) minutes[at] = search.Knows(at) ? (int)search.Cost[at] : -1;
            return minutes;
        }

        /// <summary>
        /// The shortest passage between a shore one can come to from here and a shore from which that place can be reached.
        /// A quay with houses is worth a detour of two days. Null when there is a way already, or no water between them.
        /// </summary>
        public Ferry ShortestFerry(WorldSpot from, SettlementId to)
        {
            if (!_map.TryGetSettlement(to, out var goal)) return null;
            var near = new WaySearch(_width * _height);
            var far = new WaySearch(_width * _height);
            Explore(near, from, 0, byLand: false, -1);
            Explore(far, new WorldSpot(goal.TilePosition.X, goal.TilePosition.Y), 0, byLand: false, -1);
            if (near.Knows(Index(goal.TilePosition.X, goal.TilePosition.Y))) return null;
            int Bare(int shore) => _map.TileAt(shore % _width, shore / _width).SettlementIds.Count > 0 ? 0 : 2 * DayMinutes;

            var sail = new WaySearch(_width * _height);
            for (int shore = 0; shore < _land.Length; shore++)
                for (int dir = 0; near.Knows(shore) && dir < 4; dir++)
                    if (Step(shore, dir) is var first && first >= 0 && !_land[first]) sail.Reach(first, ShipMinutes + Bare(shore), 0, shore, null, dir);
            while (sail.Next(out int at))
            {
                if (_land[at])
                {
                    int quay = sail.From[at];
                    while (!_land[quay]) quay = sail.From[quay];
                    return new Ferry { FromX = quay % _width, FromY = quay / _width, ToX = at % _width, ToY = at / _width };
                }
                for (int dir = 0; dir < 8; dir++)
                {
                    int next = Step(at, dir);
                    if (next < 0 || Squeezes(at, dir, Ground.Water)) continue;
                    if (!_land[next]) sail.Reach(next, sail.Cost[at] + (int)Math.Round(ShipMinutes * Length(dir)), 0, at, null, dir);
                    else if (dir < 4 && far.Knows(next)) sail.Reach(next, sail.Cost[at] + ShipMinutes + Bare(next), 0, at, null, dir);
                }
            }
            return null;
        }

        /// <summary>Every single step from a tile at that minute. The searches do nothing else.</summary>
        public IEnumerable<(int To, int Minutes)> StepsFrom(int x, int y, long now)
        {
            int at = Index(x, y);
            for (int dir = 0; dir < 8; dir++)
                if (LandMinutes(at, dir) is var minutes && minutes > 0) yield return (Step(at, dir), minutes);
            if (_linesAt.TryGetValue(at, out var lines))
                foreach (var line in lines) yield return (line.From == at ? line.To : line.From, WaitFor(line, now) + line.Minutes);
        }

        /// <summary>Minutes until the ship of this line leaves. It goes in the morning of every second, third or fourth day.</summary>
        public static int WaitFor(Line line, long now)
        {
            long day = now / DayMinutes;
            for (long ahead = 0; ; ahead++)
            {
                long leaves = (day + ahead) * DayMinutes + DepartureHour * 60;
                if (leaves >= now && (day + ahead) % line.EveryDays == line.Phase) return (int)(leaves - now);
            }
        }

        /// <summary>The line a boarding leg belongs to, or null.</summary>
        public Line LineFrom(int x, int y, IReadOnlyList<JourneyLeg> legs, int leg)
        {
            if (!_linesAt.TryGetValue(Index(x, y), out var lines)) return null;
            foreach (var line in lines)
            {
                var tiles = Tiles(line, Index(x, y));
                bool same = leg + tiles.Count <= legs.Count;
                for (int i = 0; same && i < tiles.Count; i++) same = Index(legs[leg + i].X, legs[leg + i].Y) == tiles[i];
                if (same) return line;
            }
            return null;
        }

        private RoutePlan Told(WaySearch search, int start, int end, long now, double off, int travellers)
        {
            var plan = new RoutePlan();
            var stops = new List<int>();
            for (int at = end; ; at = search.From[at])
            {
                stops.Add(at);
                if (at == start || search.From[at] == start && search.First(at)) break;
            }
            stops.Reverse();
            long clock = now;
            foreach (int stop in stops)
            {
                int before = search.From[stop];
                var line = search.By[stop];
                if (stop == start && off <= 1d) { clock = search.Cost[stop]; continue; }
                if (line == null)
                {
                    int dir = search.Dir[stop];
                    plan.Legs.Add(new JourneyLeg { X = stop % _width, Y = stop / _width, Minutes = (int)(search.Cost[stop] - clock),
                        Kind = dir >= 0 ? (_road[before] & 1 << dir) != 0 ? WayKind.Road : WayKind.OpenLand : _road[stop] != 0 ? WayKind.Road : WayKind.OpenLand });
                }
                else
                {
                    int wait = WaitFor(line, clock), from = before;
                    foreach (int tile in Tiles(line, before))
                    {
                        plan.Legs.Add(new JourneyLeg { X = tile % _width, Y = tile / _width, Kind = WayKind.Ship, Minutes = SailMinutes(from, tile), Wait = wait,
                            Fare = from == before ? line.SeatFrom(before) * travellers : 0 });
                        wait = 0;
                        from = tile;
                    }
                }
                clock = search.Cost[stop];
            }
            return plan;
        }

        private IReadOnlyList<int> Tiles(Line line, int from)
        {
            if (line.From == from) return line.Tiles;
            var back = line.Tiles.Take(line.Tiles.Length - 1).Reverse().ToList();
            back.Add(line.From);
            return back;
        }

        // ----- the land

        private static double Length(int dir) => dir < 4 ? 1d : 1.4142135623730951d;
        private int Index(int x, int y) => y * _width + x;

        private int Step(int from, int dir)
        {
            int y = from / _width + Steps[dir].Y;
            return y < 0 || y >= _height ? -1 : Index(WorldSpot.Wrap(from % _width + Steps[dir].X, _width), y);
        }

        // A slanting step may not slip past a corner that nobody can enter.
        private bool Squeezes(int from, int dir, Ground ground)
        {
            if (dir < 4) return false;
            int side = Step(from, Beside[dir]), ahead = Step(from, Ahead[dir]);
            return side < 0 || ahead < 0 || !Is(side, ground) || !Is(ahead, ground);
        }

        private bool Is(int tile, Ground ground) => ground == Ground.Water ? !_land[tile] : _land[tile] && (ground == Ground.Land || !_mountain[tile]);

        /// <summary>Minutes over land to that neighbour, or 0 when nobody can go there.</summary>
        private int LandMinutes(int from, int dir)
        {
            int to = Step(from, dir);
            if (to < 0 || !_land[from] || !_land[to]) return 0;
            bool road = (_road[from] & 1 << dir) != 0;
            if (!road && (_mountain[from] || _mountain[to] || Squeezes(from, dir, Ground.Open))) return 0;
            if (_level) return DayMinutes;
            double rough = (_rough[from] + _rough[to]) * 0.5, climb = Math.Min(1d, Math.Abs(_metres[from] - _metres[to]) / 400d);
            return Math.Max(1, (int)Math.Round(DayMinutes * Length(dir) * (road ? 1d + (rough - 1d) * 0.3 + climb * 0.25 : rough * (1d + climb))));
        }

        private static long Pace(double metres, double rough) => (long)Math.Round(metres / WorldSpot.TileMetres * DayMinutes * rough);

        private void LayRoads(IReadOnlyList<(SettlementId From, SettlementId To)> built)
        {
            var places = _map.Settlements.OrderBy(place => place.Id.Value).ToList();
            var tile = places.ToDictionary(place => place.Id, place => Index(place.TilePosition.X, place.TilePosition.Y));
            var joined = places.Select(place => tile[place.Id]).Distinct().ToDictionary(at => at, at => at);
            int Root(int at) { while (joined[at] != at) at = joined[at]; return at; }

            foreach (var pair in built.Where(pair => tile.ContainsKey(pair.From) && tile.ContainsKey(pair.To)).GroupBy(pair => tile[pair.From]))
            {
                var goals = new HashSet<int>(pair.Select(p => tile[p.To]));
                goals.Remove(pair.Key);
                foreach (int found in Dig(pair.Key, at => goals.Remove(at), () => goals.Count == 0)) joined[Root(found)] = Root(pair.Key);
            }
            // Whoever history left alone on a landmass gets a road to the nearest place there that is not yet joined.
            var mass = Masses();
            foreach (var land in places.Select(place => tile[place.Id]).Distinct().GroupBy(at => mass[at]))
                for (int first = land.First(); land.Any(at => Root(at) != Root(first));)
                    foreach (int found in Dig(first, at => joined.ContainsKey(at) && Root(at) != Root(first), null)) joined[Root(found)] = Root(first);
        }

        // Which landmass a tile belongs to, by the steps a road can take.
        private int[] Masses()
        {
            var mass = new int[_land.Length];
            int name = 0;
            for (int first = 0; first < mass.Length; first++)
            {
                if (!_land[first] || mass[first] != 0) continue;
                mass[first] = ++name;
                var tiles = new List<int> { first };
                for (int i = 0; i < tiles.Count; i++)
                    for (int dir = 0; dir < 8; dir++)
                    {
                        int next = Step(tiles[i], dir);
                        if (next < 0 || !_land[next] || mass[next] != 0 || Squeezes(tiles[i], dir, Ground.Land)) continue;
                        mass[next] = name;
                        tiles.Add(next);
                    }
            }
            return mass;
        }

        // Looks from one place for others and lays the road to each it finds. Mountains cost a pass, old roads are used again.
        private List<int> Dig(int start, Func<int, bool> isGoal, Func<bool> enough)
        {
            var found = new List<int>();
            var search = new WaySearch(_width * _height);
            search.Reach(start, 0, 0, start, null, -1);
            while (search.Next(out int at))
            {
                if (at != start && isGoal(at))
                {
                    found.Add(at);
                    if (enough == null || enough()) break;
                }
                for (int dir = 0; dir < 8; dir++)
                {
                    int to = Step(at, dir);
                    if (to < 0 || !_land[at] || !_land[to] || Squeezes(at, dir, Ground.Land)) continue;
                    bool road = (_road[at] & 1 << dir) != 0;
                    search.Reach(to, search.Cost[at] + (long)(1000 * Length(dir) * (_rough[at] + _rough[to]) * 0.5 * (road ? 0.4 : 1d)), 0, at, null, dir);
                }
            }
            foreach (int end in found)
                for (int at = end; at != start; at = search.From[at])
                {
                    int dir = search.Dir[at];
                    _road[search.From[at]] |= (byte)(1 << dir);
                    _road[at] |= (byte)(1 << Back(dir));
                }
            return found;
        }

        // ----- the water

        private int SailMinutes(int from, int to)
        {
            for (int dir = 0; dir < 8; dir++)
                if (Step(from, dir) == to) return (int)Math.Round(ShipMinutes * Length(dir));
            return ShipMinutes;
        }

        private void OpenLines()
        {
            var sea = Seas();
            var harbours = _map.Settlements.Where(place => place.Kind != SettlementKind.Dungeon && place.Kind != SettlementKind.Shrine)
                .Select(place => Index(place.TilePosition.X, place.TilePosition.Y)).Distinct().OrderBy(at => at)
                .Where(at => Enumerable.Range(0, 4).Any(dir => Step(at, dir) >= 0 && sea[Step(at, dir)] > 0)).ToList();
            var candidates = new List<(long Cost, int From, int To, int[] Tiles)>();
            foreach (int harbour in harbours)
            {
                var search = Sail(harbour, at => sea[at] > 0, at => harbours.BinarySearch(at) >= 0);
                foreach (int other in harbours)
                    if (other > harbour && search.Knows(other)) candidates.Add((search.Cost[other], harbour, other, Passage(search, harbour, other)));
            }
            // The nearest harbours of each, and whatever else it takes to reach every harbour of a sea.
            var served = harbours.ToDictionary(at => at, at => 0);
            var joined = harbours.ToDictionary(at => at, at => at);
            int Root(int at) { while (joined[at] != at) at = joined[at]; return at; }
            foreach (var (cost, from, to, tiles) in candidates.OrderBy(c => c.Cost).ThenBy(c => c.From).ThenBy(c => c.To))
            {
                bool needed = Root(from) != Root(to);
                if (!needed && (served[from] >= LinesOfAHarbour || served[to] >= LinesOfAHarbour)) continue;
                joined[Root(from)] = Root(to);
                served[from]++;
                served[to]++;
                Open(from, to, tiles, (int)cost, 4 + tiles.Length, -1);
            }
        }

        // The shortest ways over the water from one shore to every other on which a ship may end.
        private WaySearch Sail(int shore, Func<int, bool> water, Func<int, bool> quay)
        {
            var search = new WaySearch(_width * _height);
            for (int dir = 0; dir < 4; dir++)
                if (Step(shore, dir) is var first && first >= 0 && !_land[first] && water(first)) search.Reach(first, ShipMinutes, 0, shore, null, dir);
            while (search.Next(out int at))
            {
                if (_land[at]) continue; // the other side: the ship ends here
                for (int dir = 0; dir < 8; dir++)
                {
                    int to = Step(at, dir);
                    if (to < 0 || to == shore || Squeezes(at, dir, Ground.Water)) continue;
                    if (!_land[to] || dir < 4 && quay(to)) search.Reach(to, search.Cost[at] + (int)Math.Round(ShipMinutes * Length(dir)), 0, at, null, dir);
                }
            }
            return search;
        }

        private static int[] Passage(WaySearch search, int from, int to)
        {
            var tiles = new List<int>();
            for (int at = to; at != from; at = search.From[at]) tiles.Add(at);
            tiles.Reverse();
            return tiles.ToArray();
        }

        private void Open(int from, int to, int[] tiles, int minutes, int seat, int paidBackAt)
        {
            int every = 2 + (from * 31 + to * 17) % 3;
            var line = new Line { From = from, To = to, Tiles = tiles, Minutes = minutes, EveryDays = every, Phase = (from + to) % every, Seat = seat, PaidBackAt = paidBackAt };
            _lines.Add(line);
            foreach (int end in new[] { from, to })
            {
                if (!_linesAt.TryGetValue(end, out var at)) _linesAt[end] = at = new List<Line>();
                at.Add(line);
            }
        }

        // The fare of a ferry is for both ways: see Ferry.
        private void Launch(int from, int to)
        {
            var search = Sail(from, _ => true, at => at == to);
            if (!search.Knows(to)) return; // a damaged save, or another world
            var tiles = Passage(search, from, to);
            Open(from, to, tiles, (int)search.Cost[to], 2 * (4 + tiles.Length), to);
        }

        // Which sea a tile of water belongs to. Ponds have no harbours.
        private int[] Seas()
        {
            var sea = new int[_land.Length];
            int name = 0;
            for (int first = 0; first < sea.Length; first++)
            {
                if (_land[first] || sea[first] != 0) continue;
                name++;
                var tiles = new List<int> { first };
                sea[first] = name;
                for (int i = 0; i < tiles.Count; i++)
                    for (int dir = 0; dir < 4; dir++)
                    {
                        int next = Step(tiles[i], dir);
                        if (next < 0 || _land[next] || sea[next] != 0) continue;
                        sea[next] = name;
                        tiles.Add(next);
                    }
                if (tiles.Count < SmallestSea) foreach (int tile in tiles) sea[tile] = -1;
            }
            return sea;
        }
    }
}
