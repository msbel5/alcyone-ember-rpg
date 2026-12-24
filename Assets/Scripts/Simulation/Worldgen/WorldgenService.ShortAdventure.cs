using System;
using System.Collections.Generic;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Rng;

namespace EmberCrpg.Simulation.Worldgen
{
    public static partial class WorldgenService
    {
        // Keep jobs needed by the quest and the local economy staffed on every seed.
        // Names, ages and loyalties still come from the regular NPC generator.
        private static readonly NpcRole[] TownRoles =
        {
            NpcRole.Blacksmith, NpcRole.Sage, NpcRole.Innkeeper, NpcRole.Guard,
            NpcRole.Merchant, NpcRole.Farmer, NpcRole.Healer, NpcRole.Bard,
            NpcRole.Rogue, NpcRole.Farmer, NpcRole.Beggar, NpcRole.Artisan,
            NpcRole.Priest, NpcRole.Farmer, NpcRole.Scholar, NpcRole.Merchant,
        };

        private static GeneratedWorld BuildShortAdventure(
            uint seed, IDeterministicRng rng, WorldgenParameters parameters,
            WorldGeography geography, IReadOnlyList<RegionRecord> regions,
            IReadOnlyList<SettlementRecord> sites, IReadOnlyList<FactionRecord> factions,
            IReadOnlyList<FactionRelationSeed> relations)
        {
            // A neighbouring tile is the shortest possible overland journey.
            // Prefer two inland tiles close to the centre of the map.
            int step = rng.NextInt(2) == 0 ? 1 : -1;
            int townX = geography.Width / 2, townY = geography.Height / 2;
            int best = int.MaxValue;
            for (int y = 1; y < geography.Height - 1; y++)
            for (int x = 1; x < geography.Width - 1; x++)
            {
                if (!geography.IsLandAt(x, y) || !geography.IsLandAt(x + step, y)) continue;
                int distance = Math.Abs(x - geography.Width / 2) + Math.Abs(y - geography.Height / 2);
                if (distance >= best) continue;
                townX = x;
                townY = y;
                best = distance;
            }
            // Even a seed with no suitable mainland pair gets a walkable causeway.
            if (best == int.MaxValue)
            {
                var land = geography.CopyLandMask();
                var biomes = geography.CopyOverlandBiomes();
                var worldBiomes = new List<BiomeKind>(geography.WorldBiomes);
                int tile = townY * geography.Width + townX;
                land[tile] = land[tile + step] = true;
                biomes[tile] = biomes[tile + step] = Domain.Overland.BiomeKind.Plains;
                worldBiomes[tile] = worldBiomes[tile + step] = BiomeKind.TemperatePlain;
                geography = new WorldGeography(geography.Width, geography.Height, geography.Elevation,
                    geography.Temperature, geography.Moisture, land, biomes, worldBiomes, geography.RegionIds);
            }

            var town = new SettlementRecord(sites[0].Id, regions[0].Id, sites[0].Name,
                parameters.NpcCount, SettlementSize.Town, townX, townY);
            string ruin = parameters.Style switch
            {
                WorldStyle.DarkFantasyGrim => "Ossuary",
                WorldStyle.HighFantasy => "Star Vault",
                WorldStyle.AncientMythology => "Oracle's Tomb",
                WorldStyle.SteampunkRevolution => "Deep Foundry",
                _ => "Sunken Keep"
            };
            var delve = new SettlementRecord(sites[1].Id, regions[0].Id, sites[1].Name + " " + ruin,
                1, SettlementSize.Hamlet, townX + step, townY);
            var settlements = new[] { town, delve };
            var residents = GenerateNpcs(rng, parameters, settlements, factions);
            var charter = factions[(int)parameters.Genre % factions.Count];
            string token = Quest.MissingStory.Token(parameters.Genre);
            var history = new[]
            {
                new WorldHistoryEvent(parameters.WorldStartYear - parameters.HistoryYears,
                    WorldHistoryKind.SettlementFounded, town.Name,
                    $"{charter.Name} raised the first roof over a spring in the {regions[0].Name}.",
                    town.Region, primarySettlement: town.Id, primaryFaction: charter.Id),
                new WorldHistoryEvent(-35, WorldHistoryKind.RoadBuilt, delve.Name,
                    $"Workers struck a stair in the rock while cutting a road from {town.Name}.",
                    town.Region, primarySettlement: town.Id, secondarySettlement: delve.Id),
                new WorldHistoryEvent(-1, WorldHistoryKind.Calamity, town.Name,
                    $"A search party returned from {delve.Name} one short. {residents[1].Name} kept the only clue, {token}.",
                    town.Region, primarySettlement: town.Id, secondarySettlement: delve.Id)
            };
            return new GeneratedWorld(seed, regions, settlements, factions, relations, residents, history,
                Array.Empty<NotableFigureRecord>(), geography) { IsShortAdventure = true };
        }
    }
}
