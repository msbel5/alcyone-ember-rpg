using System;
using System.Collections.Generic;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>
    /// Who can read the old copper to the player: the nearest sage or scholar who is alive and can be reached. A shore without
    /// either has somebody else who reads for a living. The page that sends the player, the talk that offers it and the
    /// journal all ask here, so they mean the same person.
    /// </summary>
    public static class InscriptionReaders
    {
        private static readonly NpcRole[] Learned = { NpcRole.Sage, NpcRole.Scholar }, Lettered = { NpcRole.Mage, NpcRole.Priest, NpcRole.Noble };

        public static bool IsLearned(NpcRole role) => Array.IndexOf(Learned, role) >= 0;
        public static bool CanRead(NpcRole role) => IsLearned(role) || Array.IndexOf(Lettered, role) >= 0;

        /// <param name="near">Minutes to the places one can reach.</param>
        /// <returns>Null when nobody is left who could: then the player has to make it out alone.</returns>
        public static NpcSeedRecord Nearest(WorldState world, IReadOnlyDictionary<ulong, int> near)
        {
            NpcSeedRecord best = null;
            var least = (int.MaxValue, 0, 0UL);
            foreach (var person in world.NpcSeeds)
            {
                if (person == null || !CanRead(person.Role) || TownFolk.IsFolk(person.Id) || !near.TryGetValue(person.Home.Value, out int minutes)
                    || !world.Actors.TryGet(Residents.BodyOf(person.Id), out var body) || !body.IsAlive) continue;
                var far = (IsLearned(person.Role) ? 0 : 1, minutes, person.Id.Value);
                if (far.CompareTo(least) < 0) (best, least) = (person, far);
            }
            return best;
        }
    }
}
