using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Actors.Actions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Living.Actions
{
    /// <summary>Who could not get where, read from the saved action log. After three blocked tries within the hour
    /// a person picks another place, or waits until the hour has passed.</summary>
    // shortcut: the log keeps 1024 rows, so a very busy large world forgets sooner and tries again sooner
    public static class BlockedRoutes
    {
        public const int MaxTries = 3;
        public const int MemoryMinutes = 60;

        public static bool GaveUp(WorldState world, ActorId actor, ActorIntent intent, SiteId site, GameTime now)
            => Tries(world, actor, intent, site, now) >= MaxTries;

        public static int Tries(WorldState world, ActorId actor, ActorIntent intent, SiteId site, GameTime now)
        {
            int tries = 0;
            foreach (var row in Recent(world, now))
                if (row.ActorId == actor.Value && row.Intent == intent && row.TargetId == site.Value) tries++;
            return tries;
        }

        /// <summary>What this person last failed to reach, or None.</summary>
        public static ActorIntent Last(WorldState world, ActorId actor, GameTime now)
        {
            foreach (var row in Recent(world, now))
                if (row.ActorId == actor.Value) return row.Intent;
            return ActorIntent.None;
        }

        /// <summary>Everyone whose workplace could not be reached, so their job goes to someone else first.</summary>
        public static HashSet<ActorId> Workers(WorldState world, GameTime now)
        {
            var stuck = new HashSet<ActorId>();
            foreach (var row in Recent(world, now))
                if (row.Intent == ActorIntent.Work) stuck.Add(new ActorId(row.ActorId));
            return stuck;
        }

        private static IEnumerable<ActionLogEntry> Recent(WorldState world, GameTime now)
        {
            var log = world?.ActionLog;
            for (int i = (log?.Count ?? 0) - 1; i >= 0; i--)
            {
                var row = log.At(i);
                if (row.TickMinutes <= now.TotalMinutes - MemoryMinutes) yield break;
                if (row.Reason == ActionLogReason.PathBlocked && row.ToPhase == ActionPhase.Failed) yield return row;
            }
        }
    }
}
