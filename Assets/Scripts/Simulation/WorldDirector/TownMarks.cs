using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using EmberCrpg.Domain.Overland;
using SettlementId = EmberCrpg.Domain.Worldgen.SettlementId;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>The one big thing on a square that is seen from its far side.</summary>
    public enum Landmark { None, Tree, Cross, Obelisk, Brazier, Anchor, Statue, Bell, Fountain, Stones, Maypole, Arch, Ribs, Spheres }

    /// <summary>What stands on a square, by where it stands: in which of its corners.</summary>
    public enum SquareThing { Table, Well, Banner, Cart, Landmark }

    /// <summary>What one knows a town by.</summary>
    public readonly struct TownMark
    {
        public TownMark(Landmark landmark, int cut, int well, int flag, int order)
            => (Landmark, Cut, Well, Flag, Order) = (landmark, cut, well, flag, order);

        public Landmark Landmark { get; }
        /// <summary>Each landmark comes in two kinds.</summary>
        public int Cut { get; }
        public int Well { get; }
        public int Flag { get; }
        /// <summary>Which corners the well, the cart and the landmark have. 0 is the order of every older town.</summary>
        public int Order { get; }

        // Well, cart and landmark: by how many quarter turns each stands from its corner in an older town. The fourth corner stays open for the road.
        private static readonly int[][] Orders = { new[] { 0, 0, 0 }, new[] { 0, 1, 3 }, new[] { 1, 3, 0 }, new[] { 1, 1, 2 }, new[] { 2, 0, 2 }, new[] { 2, 3, 3 } };
        public const int OrderCount = 12;

        /// <summary>By how many quarter turns this thing stands elsewhere than in an older town.</summary>
        public int TurnOf(SquareThing thing)
        {
            var order = Orders[Order % Orders.Length];
            return thing switch
            {
                SquareThing.Well => order[0],
                SquareThing.Cart => order[1],
                SquareThing.Landmark => order[2],
                SquareThing.Banner => Order < Orders.Length ? order[0] : order[1] + 1, // beside the well, or beside the cart
                _ => 0,
            };
        }
    }

    /// <summary>
    /// CITY-06: hands the towns of a world their marks, so that those near each other never share one. What fits its ground and its
    /// past comes first, and of that whatever stands farthest away from here. It follows from the map alone and is never saved.
    /// </summary>
    public static class TownMarks
    {
        private const int Cuts = 2, Wells = 4, Flags = 4;
        private static readonly ConditionalWeakTable<OverlandMap, Dictionary<SettlementId, TownMark>> Known = new ConditionalWeakTable<OverlandMap, Dictionary<SettlementId, TownMark>>();

        public static TownMark Of(OverlandMap map, SettlementId town) => map != null && Known.GetValue(map, Choose).TryGetValue(town, out var mark) ? mark : default;

        private static Dictionary<SettlementId, TownMark> Choose(OverlandMap map)
        {
            var marks = new Dictionary<SettlementId, TownMark>();
            var done = new List<(Domain.Actors.GridPosition At, TownMark Mark)>();
            // The big ones choose first, for one comes there most.
            foreach (var place in map.Settlements.Where(place => place.Kind != SettlementKind.Dungeon && map.FactsOf(place.Id) != null).OrderByDescending(place => map.FactsOf(place.Id).People).ThenBy(place => place.Id.Value))
            {
                var facts = map.FactsOf(place.Id);
                var biome = map.TileAt(place.TilePosition.X, place.TilePosition.Y).Biome;
                uint own = unchecked((uint)place.Id.Value * 2654435761u ^ (uint)(place.TilePosition.X * 73856093) ^ (uint)(place.TilePosition.Y * 19349663));
                int Far(Func<TownMark, bool> same)
                {
                    int nearest = 1000;
                    foreach (var other in done) if (same(other.Mark)) nearest = Math.Min(nearest, other.At.ChebyshevDistanceTo(place.TilePosition));
                    return nearest;
                }
                int Dice(int salt) => (int)(unchecked((own ^ (uint)salt * 0x9E3779B9u) * 2246822519u) >> 16 & 0x3FF);
                var (landmark, cut) = Enumerable.Range(1, Enum.GetValues(typeof(Landmark)).Length - 1).Select(kind => (Landmark)kind).Where(kind => Fits(kind, place.Kind, biome, facts))
                    .SelectMany(kind => Enumerable.Range(0, Cuts).Select(cut => (Kind: kind, Cut: cut)))
                    // The same thing in the other cut is half as easily mixed up.
                    .OrderByDescending(look => Math.Min(Far(mark => mark.Landmark == look.Kind && mark.Cut == look.Cut), 2 * Far(mark => mark.Landmark == look.Kind)))
                    .ThenBy(look => Dice((int)look.Kind * 2 + look.Cut)).First();
                int Rarest(int count, int salt, Func<TownMark, int> of) => Enumerable.Range(0, count).OrderByDescending(kind => Far(mark => of(mark) == kind)).ThenBy(kind => Dice(salt + kind)).First();
                var chosen = new TownMark(landmark, cut, Rarest(Wells, 100, mark => mark.Well), Rarest(Flags, 200, mark => mark.Flag),
                    map.Rules >= OverlandMap.DryTowns ? Rarest(TownMark.OrderCount, 300, mark => mark.Order) : 0); // in an older world everything stays in its place
                marks[place.Id] = chosen;
                done.Add((place.TilePosition, chosen));
            }
            return marks;
        }

        private static bool Fits(Landmark kind, SettlementKind size, BiomeKind biome, TownFacts facts)
        {
            bool bare = biome == BiomeKind.Desert || biome == BiomeKind.Tundra || biome == BiomeKind.Ash;
            return kind switch
            {
                Landmark.Anchor => facts.Water != 0,
                Landmark.Tree => !bare,
                Landmark.Maypole => !bare && facts.Sacked < facts.Now - TownFacts.RuinYears,
                Landmark.Fountain => size == SettlementKind.Town || size == SettlementKind.City,
                Landmark.Spheres => size == SettlementKind.Town || size == SettlementKind.City,
                Landmark.Ribs => bare || facts.Water != 0,
                Landmark.Arch => facts.Sacks > 0 || facts.Now - facts.Founded > 200,
                _ => true,
            };
        }
    }
}
