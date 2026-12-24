using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>Which places the world's history joined by a road, kept beside the map like its geography.</summary>
    internal static class OverlandMapRoadStore
    {
        private static readonly ConditionalWeakTable<OverlandMap, IReadOnlyList<(SettlementId From, SettlementId To)>> Built =
            new ConditionalWeakTable<OverlandMap, IReadOnlyList<(SettlementId, SettlementId)>>();

        public static void Register(OverlandMap map, IReadOnlyList<WorldHistoryEvent> history)
        {
            Built.Remove(map);
            Built.Add(map, history.Where(e => e.Kind == WorldHistoryKind.RoadBuilt && e.PrimarySettlement.HasValue && e.SecondarySettlement.HasValue)
                .Select(e => (e.PrimarySettlement.Value, e.SecondarySettlement.Value)).Distinct().ToList());
        }

        public static IReadOnlyList<(SettlementId From, SettlementId To)> Of(OverlandMap map)
            => Built.TryGetValue(map, out var pairs) ? pairs : Array.Empty<(SettlementId, SettlementId)>();
    }
}
