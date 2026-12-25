using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Worldgen.History;

namespace EmberCrpg.Simulation.Worldgen
{
    /// <summary>
    /// How things stood when the told history ended: which powers still hold land, whose each place is and how old it is.
    /// A power that fell is remembered and rules nothing.
    /// </summary>
    public sealed class HistoryOutcome
    {
        public readonly HashSet<FactionId> Standing = new HashSet<FactionId>();
        public readonly Dictionary<SettlementId, FactionId> LordOf = new Dictionary<SettlementId, FactionId>();
        public readonly Dictionary<SettlementId, int> Founded = new Dictionary<SettlementId, int>();
        /// <summary>Places put on the map after the end, because it had room. They have no past, and none is made up for them.</summary>
        public readonly List<SettlementId> Late = new List<SettlementId>();

        internal static HistoryOutcome Of(HistoryState state)
        {
            var end = new HistoryOutcome();
            foreach (var place in state.Settlements)
            {
                if (!place.Founded) continue;
                end.Founded[place.Record.Id] = place.FoundedYear;
                if (place.IsLate)
                {
                    end.Late.Add(place.Record.Id); // nobody has claimed it yet
                    continue;
                }
                if (place.FactionIndex < 0 || !state.Factions[place.FactionIndex].Active) continue;
                var lord = state.Factions[place.FactionIndex].Record.Id;
                end.Standing.Add(lord);
                end.LordOf[place.Record.Id] = lord;
            }
            return end;
        }

        /// <summary>How the powers feel about each other after the last war and the last peace.</summary>
        internal static IReadOnlyList<FactionRelationSeed> Relations(HistoryState state)
        {
            var relations = new List<FactionRelationSeed>();
            for (int a = 0; a < state.Factions.Length; a++)
                for (int b = a + 1; b < state.Factions.Length; b++)
                    relations.Add(new FactionRelationSeed(state.Factions[a].Record.Id, state.Factions[b].Record.Id,
                        new FactionReputation((int)Math.Round(Math.Max(-1d, Math.Min(1d, state.Relations[a, b])) * 90d))));
            return relations;
        }

        /// <summary>The founding of the late places, told as what it was.</summary>
        internal static List<WorldHistoryEvent> WithLateFoundings(IReadOnlyList<WorldHistoryEvent> history, HistoryState state)
        {
            var told = new List<WorldHistoryEvent>(history);
            foreach (var place in state.Settlements)
                if (place.Founded && place.IsLate)
                    told.Add(new WorldHistoryEvent(place.FoundedYear, WorldHistoryKind.SettlementFounded, place.Record.Name,
                        place.Record.Name + " is settled by families who came for the empty land in " + state.Regions[place.RegionIndex].Record.Name + ".",
                        place.Record.Region, null, place.Record.Id));
            return told;
        }
    }
}
