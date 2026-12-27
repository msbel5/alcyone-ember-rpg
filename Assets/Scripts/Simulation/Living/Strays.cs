using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>
    /// Goats that did not come home. Now and then one leaves its pasture in the afternoon and stands at the edge of the land of the town.
    /// Its farmer counts them at dusk and misses it then. It walks behind whoever it trusts, or whoever holds out something to eat, and
    /// after some days it finds home by itself.
    /// </summary>
    public static class Strays
    {
        private const int OneDayIn = 5, LeavesAtHour = 15, CountedAtHour = 18, HomeByItselfAfter = 6 * GameTime.MinutesPerDay;
        private const int Behind = 3, LostAfterCells = 14, AtHomeWithin = 5;

        /// <summary>Once an hour, for every goat of a town that somebody has been to.</summary>
        public static void Hour(WorldState world, AmbientCritter goat, GameTime now)
        {
            if (goat.StrayedAt != 0L)
            {
                if (!goat.Led && now.TotalMinutes - goat.StrayedAt >= HomeByItselfAfter) GoHome(goat);
                return;
            }
            uint dice = unchecked((uint)(goat.Id * 2654435761UL) ^ (uint)(now.TotalMinutes / GameTime.MinutesPerDay) * 2246822519u);
            dice = unchecked((dice ^ dice >> 15) * 3266489917u);
            if (now.Hour == LeavesAtHour && (dice >> 8) % OneDayIn == 0u && OwnerOf(world, goat) != null) Leave(goat, now);
        }

        /// <summary>It is off, if there is anywhere to go to.</summary>
        public static bool Leave(AmbientCritter goat, GameTime now)
        {
            if (goat.StrayedAt != 0L || goat.Far.Equals(default)) return false;
            goat.StrayedAt = now.TotalMinutes;
            goat.Cell = goat.Far;
            return true;
        }

        private static void GoHome(AmbientCritter goat)
        {
            goat.StrayedAt = 0L;
            goat.Led = false;
            goat.Cell = goat.Home;
        }

        /// <summary>Nobody misses it before the evening it did not come home.</summary>
        public static bool IsMissed(AmbientCritter goat, GameTime now)
            => goat.StrayedAt != 0L && now.TotalMinutes >= goat.StrayedAt / GameTime.MinutesPerDay * GameTime.MinutesPerDay + CountedAtHour * GameTime.MinutesPerHour;

        /// <summary>The goats of a town belong to its farmers in turn. Null when it has none left.</summary>
        public static NpcSeedRecord OwnerOf(WorldState world, AmbientCritter goat)
        {
            if (goat.Kind != "goat" || !Residents.TryTownOf(goat.SiteId, out var town)) return null;
            var farmers = new List<NpcSeedRecord>();
            foreach (var seed in world.NpcSeeds)
                if (seed != null && seed.Role == NpcRole.Farmer && seed.Home.Equals(town) && !TownFolk.IsFolk(seed.Id)
                    && world.Actors.TryGet(Residents.BodyOf(seed.Id), out var body) && body.IsAlive) farmers.Add(seed);
            return farmers.Count == 0 ? null : farmers[TownAnimals.NumberOf(goat) % farmers.Count];
        }

        /// <summary>Which way it went, as somebody saw it who had other things to do: "north-east of the pasture".</summary>
        public static string Whereabouts(AmbientCritter goat)
        {
            int east = goat.Far.X - goat.Home.X, north = goat.Far.Y - goat.Home.Y;
            string way = Math.Abs(north) * 2 < Math.Abs(east) ? "" : north > 0 ? "north" : "south", side = Math.Abs(east) * 2 < Math.Abs(north) ? "" : east > 0 ? "east" : "west";
            return way + (way.Length > 0 && side.Length > 0 ? "-" : "") + side + " of the pasture";
        }

        /// <summary>With every step of the player in this town. Gives back a goat that has just come home, or null.</summary>
        public static AmbientCritter Follow(WorldState world, SiteId town)
        {
            var trail = world.PlayerTrail;
            if (trail.Count == 0) return null;
            foreach (var goat in world.Critters)
            {
                if (!goat.Led) continue;
                if (!goat.SiteId.Equals(town) || goat.Cell.ChebyshevDistanceTo(trail[trail.Count - 1]) > LostAfterCells)
                {
                    goat.Led = false; // the player has gone on without it
                    goat.Far = goat.Cell;
                    continue;
                }
                if (trail.Count <= Behind) continue; // it waits until there is a way to follow
                goat.Cell = trail[trail.Count - 1 - Behind];
                if (goat.Cell.ChebyshevDistanceTo(goat.Home) > AtHomeWithin) continue;
                GoHome(goat);
                return goat;
            }
            return null;
        }
    }
}
