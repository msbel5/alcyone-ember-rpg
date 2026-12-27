using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.WorldDirector;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>
    /// The animals of a town that somebody can meet. Rats and cats live there already (see AmbientLifeSystem). Goats come
    /// with farmers and stay on their pasture, deer come out of the woods and keep away from the houses. How many there are
    /// follows from the land and the fields, and they are put there once: afterwards they are where the world has them.
    /// </summary>
    public static class TownAnimals
    {
        private const ulong FirstId = 900_000_000UL, PerSite = 64UL, FirstGoat = 24UL, FirstDeer = 40UL;
        private const int PastureCells = 4, CoverCells = 7;

        /// <summary>Its number among the animals of its town. It is part of its address, see FixtureId.</summary>
        public static int NumberOf(AmbientCritter animal) => (int)((animal.Id - FirstId) % PerSite);

        /// <param name="isDry">Whether one can stand there: no water. Metres from the middle of the town.</param>
        public static void Settle(WorldState world, TownPlan plan, SettlementId town, GridPosition centre, int farmers, Func<int, int, bool> isDry)
        {
            if (world?.Critters == null || plan == null || plan.Kind == SettlementKind.Dungeon) return;
            var site = Residents.SiteOf(town);
            uint dice = unchecked(plan.Seed * 2654435761u) | 1u;
            int Roll(int sides)
            {
                unchecked { dice ^= dice << 13; dice ^= dice >> 17; dice ^= dice << 5; }
                return (int)(dice % (uint)sides);
            }

            int goats = farmers == 0 || plan.Tile.Biome == BiomeKind.Swamp || plan.Tile.Biome == BiomeKind.Tundra ? 0 : 1 + Roll(Math.Min(3, 1 + farmers));
            int deer = plan.Tile.Biome == BiomeKind.Forest ? 2 + Roll(2) : plan.Tile.Biome == BiomeKind.Plains ? 1 + Roll(2) : plan.Tile.Biome == BiomeKind.Tundra || plan.Tile.Biome == BiomeKind.Mountain ? Roll(2) : 0;
            var field = plan.FieldCorner.Translate(-6, 6);
            for (ulong i = 0; i < (ulong)goats; i++) Put("goat", FirstGoat + i, field.Translate(Roll(7) - 3, Roll(7) - 3));
            for (ulong i = 0; i < (ulong)deer; i++)
            {
                double angle = Roll(628) / 100d, far = plan.Layout.GroundRadius + 6 + Roll(10);
                Put("deer", FirstDeer + i, new GridPosition((int)(Math.Cos(angle) * far), (int)(Math.Sin(angle) * far)));
            }

            void Put(string kind, ulong number, GridPosition wish)
            {
                ulong id = FirstId + site.Value * PerSite + number;
                if (world.Critters.Exists(known => known.Id == id)) return;
                for (int ring = 0; ring < 12; ring++)
                    for (int side = 0; side < 8; side++)
                    {
                        var spot = wish.Translate((int)Math.Round(Math.Cos(side * Math.PI / 4) * ring * 2), (int)Math.Round(Math.Sin(side * Math.PI / 4) * ring * 2));
                        if (!plan.Free(spot).Equals(spot) || isDry != null && !isDry(spot.X, spot.Y)) continue;
                        var cell = centre.Translate(spot.X, spot.Y);
                        world.Critters.Add(new AmbientCritter { Id = id, SiteId = site, Kind = kind, Cell = cell, Home = cell, Far = kind == "goat" ? FarOff() : default });
                        return;
                    }
                // Nowhere to stand: then this one never came.
            }

            // Where one of them goes that strays: past the last houses, on dry ground. Nowhere, when there is none.
            GridPosition FarOff()
            {
                int first = Roll(16), far = (int)plan.Layout.GroundRadius + 4 + Roll(8);
                for (int i = 0; i < 16; i++)
                {
                    double angle = (first + i * 5) % 16 * Math.PI / 8;
                    var spot = new GridPosition((int)(Math.Cos(angle) * far), (int)(Math.Sin(angle) * far));
                    if (plan.Free(spot).Equals(spot) && (isDry == null || isDry(spot.X, spot.Y))) return centre.Translate(spot.X, spot.Y);
                }
                return default;
            }
        }

        /// <summary>None of them lives in a wall. One that was born or chased into one is beside it an hour later.</summary>
        public static GridPosition OutOfTheWall(WorldState world, GridPosition cell)
        {
            for (int ring = 0; ring <= 6; ring++)
                for (int z = -ring; z <= ring; z++)
                    for (int x = -ring; x <= ring; x += Math.Abs(z) == ring ? 1 : Math.Max(1, ring * 2))
                        if (world.NavView.IsWalkable(cell.Translate(x, z))) return cell.Translate(x, z);
            return cell;
        }

        /// <summary>One hour of grazing. The next step follows from the hour and the animal, so a waited night is the same as a
        /// lived one.</summary>
        public static void Graze(WorldState world, AmbientCritter animal, GameTime now)
        {
            if (animal.Led) return;
            int reach = animal.Kind == "goat" ? PastureCells : CoverCells;
            uint mixed = unchecked((uint)(animal.Id * 2654435761UL) ^ (uint)(now.TotalMinutes / GameTime.MinutesPerHour) * 40503u);
            mixed = unchecked((mixed ^ mixed >> 15) * 2246822519u);
            var goal = (animal.StrayedAt != 0L ? animal.Far : animal.Home).Translate((int)(mixed >> 4 & 0xFF) % (reach * 2 + 1) - reach, (int)(mixed >> 12 & 0xFF) % (reach * 2 + 1) - reach);
            for (int i = 0; i < 3; i++) animal.Cell = MovementService.StepToward(animal.Cell, goal, world.NavView);
        }
    }
}
