using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.Rng;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>
    /// The streets come first. The roads of the land run into the square as main streets, and between them the lanes lie as
    /// the ground asks for: along a shore, up a slope, round a green, from yard to yard.
    /// </summary>
    internal sealed class LaneLayer
    {
        private const float Row = 23f; // from lane to lane with houses back to back between them

        private readonly GrownTown _town;
        private readonly XorShiftRng _dice;
        private readonly float _edge, _main, _side;
        private int _quarter;

        /// <summary>Nothing stands nearer to the middle than this.</summary>
        public float Green { get; private set; } = 9.5f;

        private LaneLayer(GrownTown town, XorShiftRng dice, float edge)
        {
            _town = town;
            _dice = dice;
            _edge = edge;
            int homes = town.Facts.Homes;
            _main = homes >= 100 ? 3.4f : homes >= 40 ? 2.9f : homes >= 12 ? 2.4f : 1.9f;
            _side = homes >= 40 ? 1.9f : 1.6f;
        }

        /// <summary>A place strings itself along a road that goes through. Where the road bends, ends or never came, people
        /// built round a green, and where many meet, or many people live, streets run between the roads: as they grew, or
        /// straight where the place was burnt down more than once and laid out anew.</summary>
        public static TownShape ShapeOf(BiomeKind biome, TownFacts facts, XorShiftRng dice)
        {
            var roads = Enumerable.Range(0, 8).Where(side => (facts.Roads >> side & 1) != 0).ToList();
            int bend = roads.Count == 2 ? Math.Min(roads[1] - roads[0], 8 - roads[1] + roads[0]) : 0;
            return facts.Water != 0 && biome != BiomeKind.Desert ? TownShape.Shore
                : biome == BiomeKind.Desert || facts.IsHotAndDry && facts.Homes >= 12 ? TownShape.Courts
                : biome == BiomeKind.Mountain || biome == BiomeKind.Tundra || biome == BiomeKind.Ash || facts.Hills >= 4 ? TownShape.Terraces
                : roads.Count >= 3 || facts.Homes > (bend < 4 ? 75 : 110) ? facts.Sacks >= 2 ? TownShape.Grid : dice.NextInt(2) == 0 ? TownShape.Web : TownShape.Branches
                : bend >= 3 && biome != BiomeKind.Swamp ? TownShape.Row
                : TownShape.Ring;
        }

        /// <returns>How near to the middle a house may stand.</returns>
        public static float Lay(GrownTown town, XorShiftRng dice, float edge)
        {
            var layer = new LaneLayer(town, dice, edge);
            var ways = Enumerable.Range(0, 8).Where(side => (town.Facts.Roads >> side & 1) != 0).ToList();
            if (ways.Count == 0) ways.Add(town.Facts.Water != 0 ? GrownTown.LowestSide(town.Facts.Water) + 4 & 7 : dice.NextInt(8));
            // Of a big town the ways to its fields have become streets too.
            for (int out_ = ways[0] + 3; (town.Shape == TownShape.Web || town.Shape == TownShape.Branches || town.Shape == TownShape.Grid) && ways.Count < 3; out_ += 2) if (!ways.Contains(out_ & 7)) ways.Add(out_ & 7);
            ways.Sort();
            if (town.Shape == TownShape.Ring) layer.Green = 15f + dice.NextInt(5);
            foreach (int way in ways) layer.Street(way, layer._main, LaneKind.Main, 0f, edge + 14f);
            foreach (int way in ways) town.Gates |= 1 << way;
            switch (town.Shape)
            {
                case TownShape.Row: layer.Rows(ways); break;
                case TownShape.Shore: layer.Shore(GrownTown.LowestSide(town.Facts.Water)); break;
                case TownShape.Terraces: layer.Terraces(ways); break;
                case TownShape.Courts: layer.Courts(); break;
                case TownShape.Ring: layer.Rings(layer.Green + 2.5f, 25f); break;
                case TownShape.Grid: layer.Grid(ways[0]); break;
                case TownShape.Branches: foreach (int way in ways) layer.Branches(way); break;
                default: layer.Between(ways); break;
            }
            return layer.Green;
        }

        private void Street(int way, float half, LaneKind kind, float from, float to)
        {
            var (x, z) = GrownTown.Side(way);
            Add(x * from, z * from, x * to, z * to, half, kind, _quarter++);
        }

        private void Add(float fromX, float fromZ, float toX, float toZ, float half, LaneKind kind, int quarter, int hand = 0)
            => _town.Lanes.Add(new Lane(fromX, fromZ, toX, toZ, half, kind, quarter, hand));

        // One long street, and where it is full a lane behind it on either side.
        private void Rows(List<int> ways)
        {
            if (ways.Count == 1) Street(ways[0] + 4, _main, LaneKind.Main, 0f, _edge * 0.8f);
            foreach (int way in ways.Count == 1 ? new List<int> { ways[0], ways[0] + 4 } : ways)
            {
                var (x, z) = GrownTown.Side(way);
                for (int hand = -1; hand <= 1; hand += 2)
                    for (int row = 1; row <= (_town.Facts.Homes > 60 ? 2 : 1); row++)
                    {
                        float asideX = -z * Row * hand, asideZ = x * Row * hand;
                        Add(x * 6f + asideX * row, z * 6f + asideZ * row, x * _edge * 0.85f + asideX * row, z * _edge * 0.85f + asideZ * row, _side, LaneKind.Side, _quarter++);
                        for (float along = 18f; along < _edge * 0.8f; along += 36f)
                            Add(x * along + asideX * (row - 1), z * along + asideZ * (row - 1), x * along + asideX * row, z * along + asideZ * row, 1.3f, LaneKind.Alley, _quarter - 1);
                    }
            }
        }

        // Streets from road to road, each round farther out than the one before.
        private void Between(List<int> ways)
        {
            for (float far = 25f + _dice.NextInt(4); far < _edge - 6f; far += Row)
                for (int i = 0; i < ways.Count; i++)
                {
                    int from = ways[i], steps = i + 1 < ways.Count ? ways[i + 1] - from : ways[0] + 8 - from;
                    if (steps > 3 && far > _edge * 0.62f) continue; // where no road goes the town ends sooner
                    Bow(from, steps, far, _side, 0);
                }
        }

        // Laid out with a cord, after a fire that left nothing to keep.
        private void Grid(int way)
        {
            var (x, z) = GrownTown.Side(way);
            float far = _edge * 0.9f;
            for (int row = -5; row <= 5; row++)
                foreach (bool across in new[] { false, true })
                {
                    float off = across ? row * 41f + (row >= 0 ? 21f : 20f) : row * (Row + 0.5f);
                    if (row == 0 && !across || Math.Abs(off) > far - 8f) continue;
                    float half = (float)Math.Sqrt(far * far - off * off), dirX = across ? -z : x, dirZ = across ? x : z, asideX = across ? x : -z, asideZ = across ? z : x;
                    Add(asideX * off - dirX * half, asideZ * off - dirZ * half, asideX * off + dirX * half, asideZ * off + dirZ * half, across ? 1.6f : _side, across ? LaneKind.Alley : LaneKind.Side, _quarter++);
                }
        }

        // Lanes leave the street now to one hand and now to the other, and end where the last house was built.
        private void Branches(int way)
        {
            var (x, z) = GrownTown.Side(way);
            int hand = _dice.NextInt(2) == 0 ? 1 : -1;
            for (float along = 21f + _dice.NextInt(5); along < _edge - 12f; along += 13f + _dice.NextInt(5), hand = -hand)
            {
                var (toX, toZ) = GrownTown.Side(way + hand * (_dice.NextInt(3) == 0 ? 1 : 2) + 8);
                float long_ = Math.Min(along * 0.75f, 26f + _dice.NextInt(26)), startX = x * along, startZ = z * along;
                int quarter = _quarter++;
                Add(startX, startZ, startX + toX * long_, startZ + toZ * long_, _side, LaneKind.Side, quarter);
                if (long_ < 34f) continue;
                float on = long_ - 9f;
                Add(startX + toX * on, startZ + toZ * on, startX + toX * on + x * 24f, startZ + toZ * on + z * 24f, _side, LaneKind.Side, quarter);
            }
        }

        // Along eight ways out in straight pieces, so that it runs round the middle.
        private void Bow(int from, int steps, float far, float half, int hand)
        {
            int quarter = _quarter++;
            for (int i = 0; i < steps; i++)
            {
                var (x, z) = GrownTown.Side(from + i);
                var (toX, toZ) = GrownTown.Side(from + i + 1);
                Add(x * far, z * far, toX * far, toZ * far, half, LaneKind.Side, quarter, hand);
            }
        }

        private void Rings(float first, float step)
        {
            for (float far = first; far < _edge - 5f; far += step) Bow(0, 8, far, _side, far > first ? 0 : -1);
        }

        // The square looks out over the water. A wide street leads down to the strand, and the lanes lie along it.
        private void Shore(int water)
        {
            var (x, z) = GrownTown.Side(water);
            float strand = Math.Min(_edge * 0.6f, 44f);
            Street(water, 4.2f, LaneKind.Main, 0f, strand);
            for (float off = strand; off > -_edge * 0.85f; off -= Row + 1f)
            {
                float at = Math.Abs(off) < 13f ? off < 0f ? -13f : 13f : off, half = (float)Math.Sqrt(Math.Max(1f, _edge * _edge - at * at)) - 6f;
                Add(x * at + z * half, z * at - x * half, x * at - z * half, z * at + x * half, off == strand ? _main : _side, LaneKind.Side, _quarter++, off == strand ? 1 : 0);
            }
        }

        // All of it lies on the side that rises, row over row, and every house looks down over the one before it.
        private void Terraces(List<int> ways)
        {
            var free = Enumerable.Range(0, 8).Where(side => !ways.Contains(side)).ToList();
            int up = _town.Facts.Water != 0 ? GrownTown.LowestSide(_town.Facts.Water) + 4 & 7 : free.Count > 0 ? free[_dice.NextInt(free.Count)] : _dice.NextInt(8);
            if (!ways.Contains(up)) Street(up, _side, LaneKind.Alley, 0f, _edge - 4f);
            int wide = _town.Facts.Homes > 90 ? 3 : 2;
            for (float far = 17f; far < _edge - 8f; far += 14.5f) Bow(up + 8 - wide, wide * 2, far, _side, -1);
        }

        // Yards with their houses round them, and narrow ways in the shade from one to the next.
        private void Courts()
        {
            float pitch = 32f + _dice.NextInt(8), yard = 5f + _dice.NextInt(5);
            bool shifted = _dice.NextInt(2) == 0; // every second row of yards lies between those of the first
            int most = (int)(_edge / pitch) + 1;
            for (int row = -most; row <= most; row++)
                for (int column = -most; column <= most; column++)
                {
                    float x = (column + (shifted && (row & 1) != 0 ? 0.5f : 0f)) * pitch, z = row * pitch;
                    if (Plot.Far(x, z) > _edge - 9f) continue;
                    int quarter = _quarter++;
                    if (row != 0 || column != 0) Add(x - yard, z, x + yard, z, 5f, LaneKind.Side, quarter);
                    if (Plot.Far(x + pitch, z) <= _edge - 9f) Add(x + yard, z, x + pitch - yard, z, 1.4f, LaneKind.Alley, quarter);
                    if (Plot.Far(x, z + pitch) <= _edge - 9f) Add(x, z + 5f, x, z + pitch - 5f, 1.4f, LaneKind.Alley, quarter);
                }
        }
    }
}
