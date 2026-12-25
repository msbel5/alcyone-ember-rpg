using System;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Living.Actions;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>
    /// The people the party meets on the road. Each is somebody of this world, taken from their town for as long as they are
    /// out: no bench, bed or counter has them meanwhile. When their matter is settled they go where they were going, and are
    /// at home once the way has taken its time.
    /// </summary>
    public static class Wayfarers
    {
        /// <summary>Minutes they stay on the spot after the last word.</summary>
        public const int Lingers = 60;
        private const double WalksAnHour = 4500d;
        private const int Ahead = 11;

        public static Wayfarer Find(WorldState world, ActorId who)
        {
            var rows = world?.Wayfarers; // a plain loop: everybody of a town is asked for this every minute
            for (int i = 0; rows != null && i < rows.Count; i++) if (rows[i].Who.Equals(who)) return rows[i];
            return null;
        }

        public static bool IsAway(WorldState world, ActorId who) => Find(world, who) != null;

        /// <summary>Whether one finds them where they stand: in this settlement, or in open land when it is 0.</summary>
        public static bool IsMetIn(WorldState world, ActorId who, ulong town)
            => Find(world, who) is { } row && row.Town == town && world.Time.TotalMinutes < row.LeavesAt;

        /// <summary>They are on this spot now, and stay until somebody has settled with them.</summary>
        public static Wayfarer Stand(WorldState world, ActorRecord who, GridPosition cell, ulong town)
        {
            var row = Find(world, who.Id);
            if (row == null) world.Wayfarers.Add(row = new Wayfarer { Who = who.Id });
            (row.Town, row.LeavesAt, row.HomeAt) = (town, Wayfarer.Open, Wayfarer.Open);
            if (!who.ScheduleState.IsIdle) // somebody else takes over the job, as when a friend joins the party
            {
                world.Jobs?.ReleaseClaim(who.ScheduleState.CurrentJobId);
                who.ApplyScheduleState(ActorScheduleState.Idle);
            }
            who.MoveTo(cell);
            return row;
        }

        /// <summary>Nothing is open any more. They stay a little while and go home.</summary>
        /// <param name="later">Minutes more than the way itself takes.</param>
        public static void GoOn(WorldState world, ActorRecord who, int later = 0)
        {
            var row = Find(world, who.Id);
            if (row == null || WagonDrivers.WagonOf(world, who.Id) != null) return; // who drives a wagon goes with it
            long now = world.Time.TotalMinutes + (world.Journey?.Delay ?? 0); // what was just done takes its time first
            row.LeavesAt = now + Lingers;
            row.HomeAt = now + Math.Max(Lingers, MinutesHome(world, who)) + later;
        }

        private static int MinutesHome(WorldState world, ActorRecord who)
        {
            var here = WorldSpot.At(who.Position);
            var seed = Residents.SeedOf(world, who.Id);
            if (seed != null && seed.Role != NpcRole.Outlaw && RoadNetwork.Of(world.Overland)?.Plan(here, seed.Home, world.Time.TotalMinutes) is { Found: true } way) return way.Minutes;
            return (int)Math.Min(30 * RoadNetwork.DayMinutes, here.MetresTo(WorldSpot.At(who.Home), world.Overland) / WalksAnHour * 60d);
        }

        /// <summary>Those whose way is over are at home, or with the watch if they have something to tell it. Called every minute.</summary>
        public static void ComeHome(WorldState world, GameTime now)
        {
            for (int i = (world.Wayfarers?.Count ?? 0) - 1; i >= 0; i--)
            {
                var row = world.Wayfarers[i];
                bool there = world.Actors.TryGet(row.Who, out var who);
                if (there && now.TotalMinutes < row.HomeAt) continue;
                world.Wayfarers.RemoveAt(i);
                if (row.Wagon != 0UL) world.Shops.RemoveAll(left => left.Town == WagonDrivers.Road && left.Keeper.Equals(row.Who)); // whoever came by has taken the rest
                if (!there || !who.IsAlive || CompanionService.IsCompanion(world, who.Id)) continue;
                var seed = Residents.SeedOf(world, who.Id);
                if (seed != null && seed.Home.Value == row.Town) continue; // met in their own town: they walk
                var home = who.Home;
                if (seed != null && PlayerCrimeRules.TryPending(world, who.Id, out _)
                    && CombatOperations.Nearest(world, home, TownMetres, ActorRole.Guard) is { } watch) home = watch.Position;
                who.MoveTo(home);
                TellAtHome(world, who, now);
                JourneyRules.Note(world, "came_home who:" + who.Id.Value);
            }
        }

        // A day after something has happened it is no news any more. What a stranger did for them on a long road is news in
        // their town on the day they are back.
        private static void TellAtHome(WorldState world, ActorRecord who, GameTime now)
        {
            if (!world.NpcMemory.TryGet(who.Id, out var diary)) return;
            for (int i = diary.Events.Count - 1; i >= 0; i--)
            {
                var help = diary.Events[i];
                if (help.EventType != "player_action_succeeded" || help.ItemTemplateId != nameof(AiDm.PlayerAttempt.FirstAid)) continue;
                if (now.TotalMinutes - help.Timestamp.TotalMinutes > GameTime.MinutesPerDay)
                    diary.RecordEvent(new Domain.Memory.InteractionEvent(now, help.EventType, help.ActorSeen, help.SubjectId, help.ItemTemplateId, help.Amount, who.Position));
                return;
            }
        }

        private const int TownMetres = 200;

        /// <summary>A dry and level spot in sight of the party and a few steps ahead of it, to which one can walk.</summary>
        /// <param name="ground">Null in a world without a geography.</param>
        /// <param name="bearing">Clockwise from north, in radians.</param>
        public static GridPosition SpotAhead(WorldGround ground, OverlandMap map, WorldSpot party, double bearing)
        {
            GridPosition best = default;
            double flattest = double.MaxValue;
            for (int turn = 0; turn < 12; turn++)
            {
                double angle = bearing + (turn + 1) / 2 * (turn % 2 == 0 ? -1 : 1) * Math.PI / 6d, east = Math.Sin(angle), north = Math.Cos(angle);
                var spot = party.Moved(east * Ahead + north * 2.5d, north * Ahead - east * 2.5d, map); // beside the road, not on it
                double steepest = 0d;
                var (dx, dy) = party.To(spot, map);
                var last = ground?.At(party);
                for (int step = 1; ground != null && step <= Ahead + 3; step++) // and round the spot itself
                {
                    var under = ground.At(party.Moved(dx * step / Ahead, dy * step / Ahead, map));
                    steepest = Math.Max(steepest, under.IsWater ? 100d : Math.Abs(under.Height - last.Value.Height));
                    last = under;
                }
                if (steepest < flattest) (best, flattest) = (spot.Cell, steepest);
                if (steepest <= 0.45d) break; // a slope one does not notice
            }
            return best;
        }
    }
}
