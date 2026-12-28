using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>
    /// P1 RumorMill (DFU pattern, reader-only): distills NEW world events into one-line town
    /// talk. Deterministic, no LLM: the mill is a formatter over the event log. 3-day life, cursor
    /// persists in the save so loads never re-mill old news. Every town keeps its own few: a cat that
    /// catches a rat in a hundred towns does not drown what happened in this one.
    /// </summary>
    public sealed class RumorMillSystem
    {
        public const int PerTown = 6;
        public const long LifeMinutes = 3L * 24L * 60L;
        private const int ScanCap = 256;

        public int Tick(WorldState world, GameTime stamp)
        {
            var log = world?.Events;
            var events = log?.Events;
            if (events == null) return 0;
            world.Rumors ??= new List<RumorEntry>();

            // prune the stale
            world.Rumors.RemoveAll(r => stamp.TotalMinutes - r.BornMinutes > LifeMinutes);

            // B21: seq-based cursor tolerates event-log TrimOldest. Clamp bad/legacy values into
            // the retained window, cap backfill depth at ScanCap, then walk from the mapped index.
            if (world.RumorEventCursorSeq < log.FirstRetainedSeq)
                world.RumorEventCursorSeq = log.FirstRetainedSeq;
            if (world.RumorEventCursorSeq > log.TotalAppended)
                world.RumorEventCursorSeq = log.TotalAppended;
            long unconsumed = log.TotalAppended - world.RumorEventCursorSeq;
            if (unconsumed > ScanCap)
                world.RumorEventCursorSeq = log.TotalAppended - ScanCap;
            log.TryIndexForSeq(world.RumorEventCursorSeq, out int start);
            int born = 0;
            for (int i = start; i < events.Count; i++)
            {
                var text = Distill(events[i]);
                if (text == null) continue;
                var site = events[i].SiteId;
                world.Rumors.RemoveAll(old => old.SiteId.Equals(site) && old.Text == text); // the same again is still one rumour
                world.Rumors.Add(new RumorEntry { BornMinutes = stamp.TotalMinutes, SiteId = site, Text = text });
                if (world.Rumors.FindAll(old => old.SiteId.Equals(site)).Count > PerTown) world.Rumors.RemoveAt(world.Rumors.FindIndex(old => old.SiteId.Equals(site)));
                born++;
            }
            world.RumorEventCursorSeq = log.TotalAppended;
            return born;
        }

        /// <summary>Event -> one line of talk; null = not worth talking about.</summary>
        public static string Distill(WorldEvent evt)
        {
            var reason = evt.Reason ?? string.Empty;
            switch (evt.Kind)
            {
                case WorldEventKind.GuardResponded:
                    return "The watch crossed blades with a beast prowling the streets.";
                case WorldEventKind.WitnessRecorded:
                    return reason.StartsWith("reported", System.StringComparison.Ordinal)
                        ? "Someone ran to the watch about an attack - they say the guards took up the chase."
                        : "There was an attack in the streets; folk saw it happen.";
                case WorldEventKind.PlantHarvested:
                    return "The fields came in - fresh grain reached the larder.";
                case WorldEventKind.TradeCompleted:
                    return "A trade caravan moved goods between the towns.";
                case WorldEventKind.ChronicleEvent:
                    return evt.SiteId.IsEmpty || reason.StartsWith("journey_", System.StringComparison.Ordinal) ? null // the player's own way
                        : reason == Quest.Homecoming.News ? Quest.Homecoming.NewsLine
                        : Quest.LastWatch.NewsLine(reason) is { } end ? end
                        : reason == PropertyCrimeRules.News ? PropertyCrimeRules.NewsLine
                        : FamilyStores.Told(reason) is { } told ? told
                        : "The chroniclers wrote a new page this month, so the elders say.";
                case WorldEventKind.VerminTheft:
                    return "Rats got into the larder again - the stores are lighter for it.";
                case WorldEventKind.CritterCaught:
                    return "The tavern cat caught another rat. Good beast.";
                case WorldEventKind.MaulSurvived:
                    return "Someone was mauled near the edge of town - alive, but barely.";
                case WorldEventKind.NeedChanged:
                    return null;
                default:
                    return null;
            }
        }

        /// <summary>Deterministic pick for one asker: site-local first, newest bucket, hashed by asker+day.</summary>
        public static string PickFor(WorldState world, ulong askerId, SiteId siteId, GameTime now)
        {
            var rumors = world?.Rumors;
            if (rumors == null || rumors.Count == 0) return null;
            var local = rumors.FindAll(r => r.SiteId.Equals(siteId));
            var pool = local.Count > 0 ? local : rumors;
            ulong hash = (askerId * 2654435761UL) ^ (ulong)(now.TotalMinutes / 1440L) * 40503UL;
            return pool[(int)(hash % (ulong)pool.Count)].Text;
        }
    }
}
