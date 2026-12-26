using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>
    /// Whether the main story of a game can still be walked to its end. Older games could begin with a delve that neither a
    /// road nor a ship leads to. Such a game gets a boat to it and nothing else: the delve keeps its name, its rooms and what
    /// was taken from it, and nothing is found, paid or finished. Asked again, it finds the boat and does nothing.
    /// </summary>
    public static class StoryWays
    {
        /// <summary>The delves the story still leads to: as many as pieces are missing, and the last one.</summary>
        /// <param name="near">Minutes to the places one can reach. Of several delves those count first.</param>
        public static List<OverlandSettlement> Ahead(WorldState world, IReadOnlyDictionary<ulong, int> near)
        {
            var quest = world.MainQuest;
            if (world.IsShortAdventure || world.Overland == null || quest.IsComplete || quest.FinalDelveId == 0UL) return new List<OverlandSettlement>();
            int missing = quest.Act == 1 ? quest.RequiredInscriptions - quest.InscriptionsFound : 0;
            return world.Overland.Settlements
                .Where(place => place.Kind == SettlementKind.Dungeon && !quest.ClaimedDelveIds.Contains(place.Id.Value))
                .OrderBy(place => near.TryGetValue(place.Id.Value, out int minutes) ? minutes : int.MaxValue).ThenBy(place => place.Id.Value).Take(missing)
                .Concat(world.Overland.Settlements.Where(place => place.Id.Value == quest.FinalDelveId)).Distinct().ToList();
        }

        /// <summary>Launches the boats that are missing. Returns the delves they were launched for.</summary>
        /// <param name="from">Where the party is, on dry land.</param>
        public static List<OverlandSettlement> Mend(WorldState world, WorldSpot from)
        {
            var mended = new List<OverlandSettlement>();
            var map = world.Overland;
            if (map == null) return mended;
            map.Launch(world.MainQuest.Ferries); // those of this game, whichever was played before
            // Each boat can bring others within reach, so one is looked for at a time.
            for (int i = 0; i < DelveSites.Pieces + 1; i++)
            {
                var near = RoadNetwork.Of(map).Reach(from, world.Time.TotalMinutes);
                var shut = Ahead(world, near).FirstOrDefault(place => !near.ContainsKey(place.Id.Value));
                if (shut == null || RoadNetwork.Of(map).ShortestFerry(from, shut.Id) is not { } ferry) break;
                world.MainQuest.Ferries.Add(ferry);
                map.Launch(world.MainQuest.Ferries);
                mended.Add(shut);
            }
            return mended;
        }
    }
}
