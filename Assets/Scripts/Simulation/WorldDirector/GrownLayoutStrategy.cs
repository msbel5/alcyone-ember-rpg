using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.Rng;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>
    /// Lays out a town from what is known of it: first its streets, then the houses its trades need, each where such a
    /// house belongs, and then a house for every family, from the square outward. Every plot lies at a street and keeps
    /// the way from its door to that street free. A plot that does not fit is named with its reason and left out.
    /// </summary>
    public sealed class GrownLayoutStrategy : ISettlementLayoutStrategy
    {
        private const float BetweenHouses = 2.2f; // one cell of ground stays free in every gap, so nobody is walled in
        private const float DoorWay = 0.9f, Step = 1.5f, Eaves = 0.25f, FieldHalf = 8.5f;

        private readonly struct Site
        {
            public Site(int lane, int hand, float along, float x, float z)
            {
                Lane = lane;
                Hand = hand;
                Along = along;
                X = x;
                Z = z;
            }

            public readonly int Lane, Hand;
            public readonly float Along, X, Z;
            public float FromSquare => Plot.Far(X, Z);
        }

        private const string Homeless = "no plot for a home";

        /// <summary>Where the ground asks for lanes too short for all its families, they are laid out with a cord instead. That is
        /// tried once, and whoever still finds no plot is counted.</summary>
        public SettlementLayout Plan(in SettlementContext context)
        {
            var layout = new Work(context, null).Do();
            if (!layout.Grown.Refused.TryGetValue(Homeless, out int without)) return layout;
            var straight = new Work(context, TownShape.Grid).Do();
            straight.Grown.Refused[layout.Grown.Shape + " had no room for"] = without;
            return straight;
        }

        private sealed class Work
        {
            private readonly TownFacts _facts;
            private readonly HouseLook _look;
            private readonly XorShiftRng _dice;
            private readonly GrownTown _town;
            private readonly SettlementContext _context;
            private readonly List<BuildingPlacement> _houses = new List<BuildingPlacement>();
            private readonly List<Plot> _taken = new List<Plot>(), _ways = new List<Plot>();
            private readonly float _edge, _green;
            private readonly List<Site> _sites;
            private readonly HashSet<int> _closed = new HashSet<int>(); // lanes the field lies across

            public Work(SettlementContext context, TownShape? shape)
            {
                _context = context;
                _facts = context.Facts;
                _dice = new XorShiftRng(context.Seed ^ 0x5EED0002u);
                _town = new GrownTown { Facts = _facts, Shape = shape ?? LaneLayer.ShapeOf(context.Biome, _facts, _dice) };
                _look = new HouseLook(context.Biome, context.Kind, _facts, _dice);
                _edge = _facts.Reach - 5f;
                _green = LaneLayer.Lay(_town, _dice, _edge);
                _sites = Sites();
            }

            public SettlementLayout Do()
            {
                float Water(Site site) => _facts.Water == 0 ? 0f : Toward(site, GrownTown.LowestSide(_facts.Water));
                int gate = GrownTown.LowestSide(_town.Gates);
                Serve(HouseUse.Temple, site => site.FromSquare + Toward(site, gate) * 0.4f);
                Serve(HouseUse.Inn, site => site.FromSquare - Toward(site, gate) * 0.3f + (OnMain(site) ? 0f : 40f));
                Serve(HouseUse.Shop, site => site.FromSquare + (OnMain(site) ? 0f : 6f));
                Serve(HouseUse.Market, site => site.FromSquare + (OnMain(site) ? 0f : 10f));
                Serve(HouseUse.Harbour, site => site.FromSquare * 0.3f - Water(site));
                LayTheField(Water);
                Serve(HouseUse.Granary, site => Plot.Far(site.X - _town.Field.X, site.Z - _town.Field.Z));
                Serve(HouseUse.Farm, site => Plot.Far(site.X - _town.Field.X, site.Z - _town.Field.Z));
                Serve(HouseUse.Study, site => Math.Abs(site.FromSquare - 34f) + (OnMain(site) ? 30f : 0f));
                float last = Built(_facts.Homes * 105f); // where the houses will end, roughly
                Serve(HouseUse.Watch, site => Math.Abs(Toward(site, gate) - last) + (OnMain(site) ? 0f : 60f));
                Settle();
                float far = _taken.Count == 0 ? 12f : _taken.Max(plot => plot.Reach);
                Trim(far);
                if (_facts.Homes >= 40 && (_context.Kind == SettlementKind.City || _facts.Sacks >= 2)) Fence();
                Adorn(gate);
                return new SettlementLayout(_houses, far + 6f, 0f, 0f, 0f, _town);
            }

            private static float Built(float squareMetres) => (float)Math.Sqrt(squareMetres / 3.14f);
            private static float Toward(Site site, int side) => site.X * GrownTown.Side(side).X + site.Z * GrownTown.Side(side).Z;
            private bool OnMain(Site site) => _town.Lanes[site.Lane].Kind == LaneKind.Main;

            // A house exists where somebody has the trade for it. The short adventure and every town have the first three.
            private void Serve(HouseUse use, Func<Site, float> wish)
            {
                bool wanted = use == HouseUse.Harbour ? _facts.Water != 0 && _facts.Homes >= 10
                    : use == HouseUse.Granary ? _facts.Homes >= 14 && Has(HouseUse.Farm)
                    : use == HouseUse.Watch ? Has(use) && _facts.Homes >= 14
                    : Has(use);
                if (!wanted) return;
                var size = HouseLook.SizeOf(use, _context.Stairs);
                foreach (var site in _sites.OrderBy(wish).ThenBy(site => site.Lane).ThenBy(site => site.Along).ThenBy(site => site.Hand))
                    if (Build(site, use, size.Wide, size.Deep, size.High, wing: HouseLook.HasWing(use))) return;
                Refuse("no plot for " + use);
            }

            private bool Has(HouseUse use) => (_facts.Trades >> (int)use & 1) != 0;

            // Families from the square outward, those who came last at the end. Where people left or were driven out a house
            // stands empty, never one of the first.
            private void Settle()
            {
                int homes = _facts.Homes, first = Math.Min(homes, 8), built = 0;
                var empty = new HashSet<int>();
                for (int i = 0; i < _facts.EmptyHomes && homes - _facts.NewHomes > first; i++)
                {
                    int at = first + _dice.NextInt(homes - _facts.NewHomes - first);
                    while (!empty.Add(at)) at = first + (at - first + 1) % (homes - _facts.NewHomes - first);
                    if (empty.Count >= homes - _facts.NewHomes - first) break;
                }
                bool sacked = _facts.IsFresh(_facts.Sacked, TownFacts.RuinYears);
                var order = _sites.Select(site => (Site: site, At: site.FromSquare + _dice.NextInt(700) / 100f)).OrderBy(row => row.At).ThenBy(row => row.Site.Lane)
                    .ThenBy(row => row.Site.Along).ThenBy(row => row.Site.Hand);
                foreach (var (site, _) in order)
                {
                    if (built >= homes) break;
                    bool young = built >= homes - _facts.NewHomes;
                    var use = !empty.Contains(built) ? HouseUse.Home : sacked && built % 2 == 0 ? HouseUse.Ruin : HouseUse.Empty;
                    float wide = young ? 3.6f + _dice.NextInt(60) / 100f : 4.1f + _dice.NextInt(170) / 100f, deep = young ? 3.6f + _dice.NextInt(60) / 100f : 4f + _dice.NextInt(150) / 100f;
                    float high = use == HouseUse.Ruin ? 1.3f + _dice.NextInt(50) / 100f : young ? 2.5f : 2.65f + _dice.NextInt(70) / 100f;
                    if (!Build(site, use, wide, deep, high, wing: use != HouseUse.Ruin && !young && _dice.NextInt(100) < 35)) continue;
                    if (young) _town.Newcomers.Add(_houses.Count - 1);
                    built++;
                }
                if (built < homes) Refuse(Homeless, homes - built);
            }

            private List<Site> Sites()
            {
                var sites = new List<Site>();
                for (int i = 0; i < _town.Lanes.Count; i++)
                {
                    var lane = _town.Lanes[i];
                    if (lane.Kind == LaneKind.Alley && _town.Shape != TownShape.Courts) continue;
                    for (float along = 1f; along < lane.Length - 1f; along += Step)
                    {
                        var (x, z) = lane.At(along);
                        if (Plot.Far(x, z) > _edge) continue;
                        if (lane.Hand >= 0) sites.Add(new Site(i, 1, along, x, z));
                        if (lane.Hand <= 0) sites.Add(new Site(i, -1, along, x, z));
                    }
                }
                return sites;
            }

            private bool Build(Site site, HouseUse use, float wide, float deep, float high, bool wing)
            {
                if (_closed.Contains(site.Lane)) return Refuse("behind the field");
                var lane = _town.Lanes[site.Lane];
                float outX = -lane.WayZ * site.Hand, outZ = lane.WayX * site.Hand; // from the lane to the house
                bool alongX = Math.Abs(outX) > Math.Abs(outZ) + 0.01f || Math.Abs(Math.Abs(outX) - Math.Abs(outZ)) <= 0.01f && (lane.Quarter & 1) == 0;
                int door = alongX ? outX > 0f ? 2 : 0 : outZ > 0f ? 3 : 1;
                float sizeX = alongX ? deep : wide, sizeZ = alongX ? wide : deep, set = 0.9f + _dice.NextInt(90) / 100f;
                float off = lane.HalfWidth + set + Math.Abs(outX) * sizeX / 2f + Math.Abs(outZ) * sizeZ / 2f;
                // Off the tenths, so that no wall ever lies exactly half way between two cells and lets a foot through.
                float x = Round(site.X + outX * off) + 0.033f, z = Round(site.Z + outZ * off) + 0.037f;
                var main = new Plot(x, z, sizeX / 2f + Eaves, sizeZ / 2f + Eaves);
                if (!Fits(main, out string why)) return Refuse(why);

                // The way from the door stays free as far as the street.
                float dirX = door == 0 ? 1f : door == 2 ? -1f : 0f, dirZ = door == 1 ? 1f : door == 3 ? -1f : 0f;
                float toLane = off / Math.Max(0.01f, Math.Abs(outX * dirX + outZ * dirZ));
                float from = (alongX ? sizeX : sizeZ) / 2f, middle = (from + toLane) / 2f, half = Math.Max(0.5f, (toLane - from) / 2f);
                var way = new Plot(x + dirX * middle, z + dirZ * middle, alongX ? half : DoorWay, alongX ? DoorWay : half);
                foreach (var other in _taken) if (other.Meets(way, 0.2f)) return Refuse("its door would open on a wall");

                int side = 0;
                Plot room = default;
                for (int hand = 0; wing && side == 0 && hand < 2; hand++)
                {
                    int to = (_dice.NextInt(2) == 0) == (hand == 0) ? 1 : -1;
                    float reach = wide * TownPlan.WingReach, span = deep / 2f * TownPlan.WingSpan + 0.4f, mid = (wide / 2f + reach) / 2f * to, halfSide = (reach - wide / 2f) / 2f + 0.4f;
                    room = alongX ? new Plot(x, z + mid, span, halfSide) : new Plot(x + mid, z, halfSide, span);
                    if (Fits(room, out _)) side = to;
                }

                int stair = !_context.Stairs || !HouseLook.HasStairs(use) ? 0 : side != 0 ? -side : _dice.NextInt(2) == 0 ? 1 : -1;
                _houses.Add(new BuildingPlacement(x, z, Round(sizeX), Round(sizeZ), high, _look.Wall(use), new HouseStyle(door, side, _look.Roof(use), _look.Roofing(use)), stair));
                _town.Uses.Add(use);
                _town.LaneOf.Add(site.Lane);
                _taken.Add(main);
                if (side != 0) _taken.Add(room);
                _ways.Add(way);
                return true;
            }

            private bool Fits(Plot plot, out string why)
            {
                why = plot.Near < _green ? "on the square" : plot.Reach > _edge ? "beyond the edge" : null;
                foreach (var other in _taken) if (why == null && other.Meets(plot, BetweenHouses)) why = "on a neighbour";
                foreach (var way in _ways) if (why == null && way.Meets(plot, 0.2f)) why = "before a door";
                for (int i = 0; i < _town.Lanes.Count && why == null; i++) if (_town.Lanes[i].Meets(plot, 0.3f) && !_closed.Contains(i)) why = "on a street";
                return why == null;
            }

            private bool Refuse(string why, int times = 1)
            {
                _town.Refused[why] = (_town.Refused.TryGetValue(why, out int before) ? before : 0) + times;
                return false;
            }

            // Bread grows at the edge, away from the water and off the streets.
            private void LayTheField(Func<Site, float> water)
            {
                (float Score, float X, float Z) best = (float.NegativeInfinity, 0f, _edge);
                float far = Math.Min(_edge - FieldHalf * 1.45f, Built(_facts.Homes * 105f) * 0.8f + 12f);
                for (int side = 0; side < 16; side++)
                {
                    var (ax, az) = GrownTown.Side(side / 2);
                    var (bx, bz) = GrownTown.Side((side + 1) / 2);
                    for (float out_ = Math.Max(far, _green + FieldHalf * 1.45f); out_ <= _edge - FieldHalf * 1.42f; out_ += 4f)
                    {
                        float x = (float)Math.Round((ax + bx) / 2f * out_), z = (float)Math.Round((az + bz) / 2f * out_);
                        var plot = new Plot(x, z, FieldHalf, FieldHalf);
                        if (_town.Lanes.Exists(lane => lane.Kind == LaneKind.Main && lane.Meets(plot, 0.5f)) || _taken.Exists(other => other.Meets(plot, 1.5f)) || _ways.Exists(way => way.Meets(plot, 0f))) continue;
                        float score = -out_ - water(new Site(0, 1, 0f, x, z)) + _dice.NextInt(900) / 100f;
                        if (score > best.Score) best = (score, x, z);
                    }
                }
                _town.Field = (best.X, best.Z);
                if (float.IsNegativeInfinity(best.Score))
                {
                    Refuse("no ground for a field");
                    return;
                }
                var field = new Plot(best.X, best.Z, FieldHalf, FieldHalf);
                _taken.Add(field);
                for (int i = 0; i < _town.Lanes.Count; i++)
                    if (_town.Lanes[i].Kind != LaneKind.Main && _town.Lanes[i].Meets(field, 0f)) _closed.Add(i);
            }

            // A city keeps a wall of stone, a town that was overrun more than once one of stakes. It has eight sides, each as
            // near as the houses let it, and a gate wherever a road leaves.
            private void Fence()
            {
                var off = new float[8];
                for (int side = 0; side < 8; side++)
                {
                    var (x, z) = GrownTown.Side(side);
                    foreach (var plot in _taken) off[side] = Math.Max(off[side], x * plot.X + z * plot.Z + Math.Abs(x) * plot.HalfX + Math.Abs(z) * plot.HalfZ + 4.5f);
                }
                const float half = 0.70710678f; // a side its neighbours meet before is drawn in until it shows
                for (int round = 0; round < 3; round++)
                    for (int side = 0; side < 8; side++) off[side] = Math.Min(off[side], (off[side + 7 & 7] + off[side + 1 & 7]) * half - 2f);
                _town.WallOfStone = _context.Kind == SettlementKind.City;
                for (int side = 0; side < 8; side++)
                {
                    var (fromX, fromZ) = Corner(side + 7 & 7);
                    var (toX, toZ) = Corner(side);
                    var whole = new Lane(fromX, fromZ, toX, toZ, GrownTown.WallHalf, LaneKind.Main, side);
                    var gates = new List<float>();
                    for (int way = 0; way < 8; way++)
                    {
                        var (x, z) = GrownTown.Side(way);
                        var (outX, outZ) = GrownTown.Side(side);
                        float ahead = x * outX + z * outZ;
                        if ((_town.Gates >> way & 1) == 0 || ahead < 0.1f) continue;
                        float at = off[side] / ahead, along = (x * at - whole.FromX) * whole.WayX + (z * at - whole.FromZ) * whole.WayZ;
                        if (along > -GrownTown.GateHalf && along < whole.Length + GrownTown.GateHalf) gates.Add(along);
                    }
                    gates.Sort();
                    float begin = 0f;
                    foreach (float gate in gates)
                    {
                        Piece(begin, gate - GrownTown.GateHalf);
                        begin = gate + GrownTown.GateHalf;
                    }
                    Piece(begin, whole.Length);

                    void Piece(float from, float to)
                    {
                        if (to - from < 0.5f) return;
                        var (startX, startZ) = whole.At(from);
                        var (endX, endZ) = whole.At(to);
                        _town.Wall.Add(new Lane(startX, startZ, endX, endZ, GrownTown.WallHalf, LaneKind.Main, side));
                    }
                }

                (float X, float Z) Corner(int side)
                {
                    var (x, z) = GrownTown.Side(side);
                    var (nextX, nextZ) = GrownTown.Side(side + 1);
                    return ((off[side] * nextZ - off[side + 1 & 7] * z) / half, (off[side + 1 & 7] * x - off[side] * nextX) / half);
                }
            }

            // Streets nobody lives at were only drawn to see whether somebody would, and the others end at their last house.
            // The way to it from the next street stays.
            private void Trim(float far)
            {
                var kept = new List<Lane>();
                var now = new Dictionary<int, int>();
                for (int i = 0; i < _town.Lanes.Count; i++)
                {
                    var lane = _town.Lanes[i];
                    var (midX, midZ) = lane.At(lane.Length / 2f);
                    bool lived = _town.LaneOf.Contains(i);
                    if (lane.Kind != LaneKind.Main && lane.Length > 24f && (lived || lane.Kind == LaneKind.Alley))
                    {
                        float first = lane.Length, last = 0f;
                        void Reaches(float along) => (first, last) = (Math.Min(first, along - 4f), Math.Max(last, along + 4f));
                        for (float along = 0f; along <= lane.Length && lane.Kind == LaneKind.Alley; along += 1f)
                        {
                            var (x, z) = lane.At(along);
                            if (_houses.Exists(house => Plot.Far(house.OriginX - x, house.OriginZ - z) < 13f)) Reaches(along);
                        }
                        for (int house = 0; house < _houses.Count; house++)
                            if (_town.LaneOf[house] == i) Reaches((_houses[house].OriginX - lane.FromX) * lane.WayX + (_houses[house].OriginZ - lane.FromZ) * lane.WayZ);
                        for (float along = 0f; along <= lane.Length; along += 1f)
                        {
                            var (x, z) = lane.At(along);
                            foreach (var other in _town.Lanes)
                                if (other.Quarter != lane.Quarter && other.Kind == LaneKind.Main && Plot.Far(x, z) < far && other.MetresTo(x, z) < 0.8f) Reaches(along);
                        }
                        if (last - first < 6f) continue;
                        var (fromX, fromZ) = lane.At(Math.Max(0f, first));
                        var (toX, toZ) = lane.At(Math.Min(lane.Length, last));
                        lane = new Lane(fromX, fromZ, toX, toZ, lane.HalfWidth, lane.Kind, lane.Quarter, lane.Hand);
                    }
                    if (lane.Kind != LaneKind.Main && !lived && !(lane.Kind == LaneKind.Alley && Plot.Far(midX, midZ) < far * 0.8f)) continue;
                    now[i] = kept.Count;
                    kept.Add(lane);
                }
                _town.Lanes = kept;
                for (int i = 0; i < _town.LaneOf.Count; i++) _town.LaneOf[i] = now[_town.LaneOf[i]];
            }

            private void Adorn(int gate)
            {
                _town.SquareTurn = (gate / 2 + _dice.NextInt(2)) & 3;
                var biome = _context.Biome;
                _town.Landmark = _facts.Water != 0 ? Landmark.Anchor : biome == BiomeKind.Desert ? Landmark.Obelisk : biome == BiomeKind.Tundra || biome == BiomeKind.Ash ? Landmark.Brazier
                    : _town.Shape == TownShape.Ring ? Landmark.Tree : (Has(HouseUse.Temple) && _dice.NextInt(2) == 0) ? Landmark.Cross : _town.Shape == TownShape.Row ? Landmark.Trough : Landmark.Tree;
            }

            private static float Round(float metres) => (float)Math.Round(metres * 10f) / 10f;
        }
    }
}
