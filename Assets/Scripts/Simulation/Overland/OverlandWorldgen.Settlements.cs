using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Worldgen;
// Domain.Worldgen also declares a (climate) BiomeKind; the overland map uses the PRD 8-biome set.
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.Overland
{
    public static partial class OverlandWorldgen
    {
        private static IReadOnlyList<OverlandSettlement> ProjectSettlements(
            IReadOnlyList<SettlementRecord> settlements,
            WorldGeography geography,
            bool shortAdventure,
            bool ownDelves)
        {
            if (settlements == null) throw new ArgumentNullException(nameof(settlements));
            if (geography == null) throw new ArgumentNullException(nameof(geography));

            var placements = new List<OverlandSettlement>(settlements.Count);
            for (int i = 0; i < settlements.Count; i++)
            {
                var record = settlements[i];
                if (!record.HasTilePosition)
                    throw new InvalidOperationException("Generated settlement " + record.Name + " has no authoritative geography tile.");
                if (record.TileX < 0 || record.TileY < 0 || record.TileX >= geography.Width || record.TileY >= geography.Height)
                    throw new InvalidOperationException("Generated settlement " + record.Name + " has an out-of-bounds geography tile.");
                if (!geography.IsLandAt(record.TileX, record.TileY))
                    throw new InvalidOperationException("Generated settlement " + record.Name + " is not on a land tile.");

                var biome = geography.OverlandBiomeAt(record.TileX, record.TileY);
                // The short campaign has an explicit inhabited town and a single
                // uninhabited ruin. Don't let a village roll turn both into delves.
                var kind = shortAdventure
                    ? (record.Size == SettlementSize.Town ? SettlementKind.Town : SettlementKind.Dungeon)
                    : ClassifySettlementKind(record.Size, biome, StableKindRoll(record.Id));
                if (ownDelves && kind == SettlementKind.Dungeon) kind = SettlementKind.Hamlet; // people live there
                placements.Add(new OverlandSettlement(record.Id, kind, new GridPosition(record.TileX, record.TileY), record.Name, TemplatePackTag(kind)));
            }

            if (!ownDelves) EnsureMinimumDungeons(placements);
            return placements;
        }

        /// <summary>Of two places on one tile the later one moves to the nearest free land, first in its own region. Roads, past and
        /// people know it by its id, so all of them come along.</summary>
        private static IReadOnlyList<OverlandSettlement> OnTilesOfTheirOwn(IReadOnlyList<OverlandSettlement> settlements, WorldGeography geography, Func<int, int, bool> isWet)
        {
            var regions = geography.CopyRegionIds();
            var taken = new HashSet<GridPosition>();
            var placed = new List<OverlandSettlement>(settlements.Count);
            foreach (var place in settlements)
            {
                var tile = place.TilePosition;
                if (taken.Contains(tile) || isWet(tile.X, tile.Y)) tile = NearestFree(tile, geography, regions, taken, isWet);
                taken.Add(tile);
                placed.Add(tile.Equals(place.TilePosition) ? place : new OverlandSettlement(place.Id, place.Kind, tile, place.Name, place.TemplatePackTag));
            }
            return placed;
        }

        private static GridPosition NearestFree(GridPosition from, WorldGeography geography, RegionId[] regions, HashSet<GridPosition> taken, Func<int, int, bool> isWet)
        {
            var home = regions[from.Y * geography.Width + from.X];
            foreach (bool abroad in new[] { false, true })
                for (int ring = 1; ring < geography.Width; ring++)
                    for (int dy = -ring; dy <= ring; dy++)
                        for (int dx = -ring; dx <= ring; dx += Math.Abs(dy) == ring ? 1 : ring * 2)
                        {
                            int x = ((from.X + dx) % geography.Width + geography.Width) % geography.Width, y = from.Y + dy;
                            if (y < 0 || y >= geography.Height || !geography.IsLandAt(x, y) || taken.Contains(new GridPosition(x, y))) continue;
                            if ((abroad || regions[y * geography.Width + x].Equals(home)) && !isWet(x, y)) return new GridPosition(x, y);
                            if (ring > 6) break; // the own region is not that far any more
                        }
            throw new InvalidOperationException("There is no free land left for a settlement.");
        }

        // DISCOVERABILITY INVARIANT (v0.3 F9 "zindanı bulamadım" root; v0.5 F19 raised the floor):
        // Dungeon kind only emerges from SMALL settlements in Mountain/Ash/Swamp biomes, so a temperate
        // planet can legitimately roll ZERO delves — and ONE delve starves the dungeon game (no variety
        // to travel between). Every world now guarantees THREE where the map affords them:
        // deterministically, the LAST small placements (never City/Town) become delves.
        private const int MinimumDungeons = 3;

        private static void EnsureMinimumDungeons(List<OverlandSettlement> placements)
        {
            int dungeons = 0;
            for (int i = 0; i < placements.Count; i++)
                if (placements[i].Kind == SettlementKind.Dungeon)
                    dungeons++;

            for (int i = placements.Count - 1; i >= 0 && dungeons < MinimumDungeons; i--)
            {
                var p = placements[i];
                if (p.Kind == SettlementKind.City || p.Kind == SettlementKind.Town
                    || p.Kind == SettlementKind.Dungeon)
                    continue; // never demote a population centre into a delve
                placements[i] = new OverlandSettlement(
                    p.Id, SettlementKind.Dungeon, p.TilePosition, p.Name, TemplatePackTag(SettlementKind.Dungeon));
                dungeons++;
            }
        }

        private static int StableKindRoll(SettlementId id)
        {
            unchecked
            {
                uint hash = 2166136261u;
                hash = (hash ^ (uint)id.Value) * 16777619u;
                hash = (hash ^ (uint)(id.Value >> 32)) * 16777619u;
                return (int)(hash % 100u);
            }
        }

        private static SettlementKind ClassifySettlementKind(SettlementSize size, BiomeKind biome, int roll)
        {
            if (size.IsUrban())
                return SettlementKind.City;
            if (size == SettlementSize.Town)
                return roll < 70 ? SettlementKind.Town : SettlementKind.Village;

            switch (biome)
            {
                case BiomeKind.Mountain:
                case BiomeKind.Ash:
                    if (roll < 35) return SettlementKind.Hamlet;
                    if (roll < 68) return SettlementKind.Shrine;
                    return SettlementKind.Dungeon;
                case BiomeKind.Desert:
                case BiomeKind.Tundra:
                    if (roll < 40) return SettlementKind.Hamlet;
                    if (roll < 72) return SettlementKind.Inn;
                    return SettlementKind.Shrine;
                case BiomeKind.Swamp:
                    if (roll < 45) return SettlementKind.Hamlet;
                    if (roll < 75) return SettlementKind.Shrine;
                    return SettlementKind.Dungeon;
                default:
                    if (roll < 50) return SettlementKind.Village;
                    if (roll < 72) return SettlementKind.Hamlet;
                    if (roll < 88) return SettlementKind.Inn;
                    return SettlementKind.Shrine;
            }
        }

        private static string TemplatePackTag(SettlementKind kind)
        {
            switch (kind)
            {
                case SettlementKind.City: return "city";
                case SettlementKind.Town: return "town";
                case SettlementKind.Village:
                case SettlementKind.Hamlet: return "village";
                case SettlementKind.Inn: return "inn";
                case SettlementKind.Shrine: return "shrine";
                default: return "dungeon";
            }
        }
    }
}
