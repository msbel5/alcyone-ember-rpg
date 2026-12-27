using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.World;

// V3 YOLDAŞ: companions are recruited CIVILIANS, not a new actor role — they keep their
// identity, their sprite, and crucially their ActorMemory, so the dialogue pipeline recalls
// the journey you shared ("witnessed_attack" beside you means something now). Membership
// lives on WorldState.CompanionIds; behavior splits into a per-tick FOLLOW (heel distance)
// and an hourly GUARD strike (an adjacent hostile near the player or the companion gets hit
// with the same deterministic dice predation uses). Stateless step instances (H1 lesson).
namespace EmberCrpg.Simulation.Living
{
    /// <summary>Recruit/dismiss rules — the party's front door.</summary>
    public static class CompanionService
    {
        public const int MaxCompanions = 2;
        public const int RecruitReachCells = 3;

        public static bool TryRecruit(WorldState world, ActorId actorId)
            => TryRecruit(world, actorId, null, out _);

        // Live first-person positions are projected into the same grid as the target.
        // Headless callers continue to use the simulated player's position.
        public static bool TryRecruit(WorldState world, ActorId actorId, GridPosition? livePlayer, out string reason,
            int reachCells = RecruitReachCells)
        {
            var player = FindPlayer(world);
            reason = "Your company is unavailable.";
            if (player == null || world.CompanionIds == null) return false;
            reason = "There is nobody here to recruit.";
            if (!world.Actors.TryGet(actorId, out var actor) || actor == null) return false;
            reason = $"{actor.Name} has fallen.";
            if (!actor.IsAlive) return false;
            reason = "You already travel together.";
            if (world.CompanionIds.Contains(actorId)) return false;
            reason = "You cannot invite yourself.";
            if (actor.Role == ActorRole.Player) return false;
            reason = $"{actor.Name} is hostile.";
            if (actor.Role == ActorRole.Enemy) return false;
            reason = $"Your party already has {MaxCompanions} companions. Part ways with one first.";
            if (world.CompanionIds.Count >= MaxCompanions) return false;
            reason = $"{actor.Name} has a wagon to bring home.";
            if (World.WagonDrivers.WagonOf(world, actorId) != null) return false;
            reason = $"Move closer to {actor.Name} and ask again.";
            if (actor.Position.ChebyshevDistanceTo(livePlayer ?? player.Position) > reachCells) return false;

            reason = string.Empty;
            world.CompanionIds.Add(actorId);
            world.Wayfarers?.RemoveAll(row => row.Who.Equals(actorId)); // the party's road is theirs now
            Overland.RoadEvents.Lapse(world);
            // They put down their job for someone else to take. Whatever they were doing right now ends
            // through its own failure gate (see DropsErrand), which gives back what it held.
            if (!actor.ScheduleState.IsIdle)
            {
                world.Jobs?.ReleaseClaim(actor.ScheduleState.CurrentJobId);
                actor.ApplyScheduleState(ActorScheduleState.Idle);
            }
            world.NpcMemory?.GetOrCreate(actorId).RecordEvent(new InteractionEvent(
                world.Time, "companion_joined", player.Id, player.Name, string.Empty, 0, actor.Position));
            world.Events?.Append(new WorldEvent(world.Time, WorldEventKind.ActorTalked, actorId, default,
                $"companion_joined name:{actor.Name}"));
            return true;
        }

        public static bool TryDismiss(WorldState world, ActorId actorId)
        {
            if (world?.CompanionIds == null || !world.CompanionIds.Remove(actorId)) return false;
            world.Actors.TryGet(actorId, out var actor);
            var player = FindPlayer(world);
            if (actor != null && player != null)
                world.NpcMemory?.GetOrCreate(actorId).RecordEvent(new InteractionEvent(
                    world.Time, "companion_left", player.Id, player.Name, string.Empty, 0, actor.Position));
            world.Events?.Append(new WorldEvent(world.Time, WorldEventKind.ActorTalked, actorId, default,
                $"companion_left name:{actor?.Name ?? "?"}"));
            return true;
        }

        public static bool IsCompanion(WorldState world, ActorId actorId)
            => world?.CompanionIds != null && world.CompanionIds.Count > 0 && world.CompanionIds.Contains(actorId);

        public static ActorRecord FindPlayer(WorldState world) // public: the proof surface in Presentation also needs it
        {
            if (world?.Actors?.Records == null) return null;
            foreach (var actor in world.Actors.RecordsByRole(ActorRole.Player))
                if (actor.IsAlive) return actor;
            return null;
        }

        /// <summary>Where the player really stands: the body in a running game, the actor in a headless one.</summary>
        public static GridPosition PlayerCell(WorldState world, ActorRecord player)
            => world.PlayerTrail.Count > 0 ? world.PlayerTrail[world.PlayerTrail.Count - 1] : player.Position;

        /// <summary>The player's body reached a cell. A gap means a door, a road or a load moved it: the old path is gone. A table
        /// or a wall one has jumped on is no ground for anybody else, so nobody follows onto it.</summary>
        public static void RecordPlayerCell(WorldState world, GridPosition cell)
        {
            if (!world.NavView.IsWalkable(cell)) return;
            var trail = world.PlayerTrail;
            if (trail.Count > 0)
            {
                if (trail[trail.Count - 1].Equals(cell)) return;
                if (trail[trail.Count - 1].ChebyshevDistanceTo(cell) > 3) trail.Clear();
            }
            trail.Add(cell);
            if (trail.Count > 256) trail.RemoveRange(0, 128);
        }

        /// <summary>False only when that place is known to be somewhere the party is not.</summary>
        public static bool IsWithParty(WorldState world, SiteId place)
        {
            var player = FindPlayer(world);
            if (player == null || place.IsEmpty || world.Sites == null) return true;
            foreach (var site in world.Sites.Records)
                if (player.Position.Equals(new GridPosition((site.MinBound.X + site.MaxBound.X) / 2, (site.MinBound.Y + site.MaxBound.Y) / 2)))
                    return site.Id.Equals(place);
            return true;
        }

        /// <summary>On the road a companion follows, fights and eats where the party is. Any other errand is dropped.</summary>
        public static bool DropsErrand(WorldState world, ActorRecord actor)
        {
            if (Overland.Wayfarers.IsAway(world, actor.Id)) return true; // out on the road there is no bench and no bed
            if (!IsCompanion(world, actor.Id)) return false;
            switch (actor.ActionState.CurrentIntent)
            {
                case ActorIntent.FollowPlayer: return false;
                case ActorIntent.GuardCompanion: return !CompanionSystem.InAFight(world, actor, FindPlayer(world));
                case ActorIntent.Eat: return !IsWithParty(world, actor.ActionState.TargetSiteId);
                default: return true;
            }
        }
    }

    /// <summary>
    /// Companion membership housekeeping and deterministic target selection.
    /// Movement and combat are owned by the action lifecycle, never by this policy helper.
    /// </summary>
    public sealed class CompanionSystem
    {
        public const int HeelCells = 1;       // at or inside heel range the companion stands easy
        public const int GuardReachCells = 2; // hostiles this close to player OR companion get struck
        public const int FightCells = 6;      // as far from the player as a fight may lead a companion
        public const int StrideCells = 6;     // behind a walking body, per game minute (about 7 m/s): it runs to keep up
        public const int CatchUpCells = 24;   // farther than this it rejoins on the path the player has just walked

        /// <summary>The cell of the player's path this companion stands on: two behind the player, the second one three.</summary>
        private static int HeelIndex(WorldState world, ActorId companion)
            => world.PlayerTrail.Count - 3 - System.Math.Max(0, world.CompanionIds.IndexOf(companion));

        /// <summary>A threat is near and so is the player. Once either is gone the companion comes along again.</summary>
        public static bool InAFight(WorldState world, ActorRecord companion, ActorRecord player)
        {
            if (player == null) return false;
            var body = CompanionService.PlayerCell(world, player);
            return companion.Position.ChebyshevDistanceTo(body) <= FightCells && Threat(world, body, companion.Position) != null;
        }

        public static bool AtHeel(WorldState world, ActorRecord companion, ActorRecord player)
        {
            if (InAFight(world, companion, player)) return true; // nobody is called to heel out of one
            var trail = world.PlayerTrail;
            if (trail.Count == 0) return companion.Position.ChebyshevDistanceTo(player.Position) <= HeelCells;
            int heel = HeelIndex(world, companion.Id);
            int at = trail.LastIndexOf(companion.Position);
            return at >= 0 ? at >= heel
                : heel < 0 && companion.Position.ChebyshevDistanceTo(trail[trail.Count - 1]) <= 3;
        }

        /// <summary>The next cell on the way to the player. Behind a body it steps only on cells the player
        /// has crossed, so no wall or shut door can hold it.</summary>
        public static MovementStepResult NextStep(WorldState world, ActorRecord companion, ActorRecord player)
        {
            var trail = world.PlayerTrail;
            if (trail.Count == 0)
                return MovementService.RouteToward(companion.Position, player.Position, world.NavView, HeelCells);
            int heel = System.Math.Max(0, HeelIndex(world, companion.Id));
            int at = trail.LastIndexOf(companion.Position);
            if (at >= 0) return new MovementStepResult(MovementStepOutcome.Moved, trail[System.Math.Min(heel, at + StrideCells)]);

            var goal = trail[heel];
            var next = companion.Position;
            if (next.ChebyshevDistanceTo(goal) <= CatchUpCells)
                for (int i = 0; i < StrideCells && !next.Equals(goal); i++)
                {
                    var step = MovementService.RouteToward(next, goal, world.NavView);
                    if (!step.Moved) break;
                    next = step.Position;
                }
            return new MovementStepResult(MovementStepOutcome.Moved, next.Equals(companion.Position) ? goal : next);
        }

        /// <summary>Decision-slot cleanup: fallen companions leave the roster loudly.</summary>
        public int SweepFallen(WorldState world)
        {
            if (world?.CompanionIds == null || world.CompanionIds.Count == 0) return 0;

            var removed = 0;
            for (int i = world.CompanionIds.Count - 1; i >= 0; i--)
            {
                if (world.Actors.TryGet(world.CompanionIds[i], out var member)
                    && member != null && member.IsAlive)
                    continue;
                var fallenId = world.CompanionIds[i];
                world.CompanionIds.RemoveAt(i);
                if (world.HuntTargets != null)
                    for (var row = world.HuntTargets.Count - 1; row >= 0; row--)
                        if (world.HuntTargets[row].HunterId == fallenId.Value)
                            world.HuntTargets.RemoveAt(row);
                world.Actors.TryGet(fallenId, out var fallen);
                world.Events?.Append(new WorldEvent(world.Time, WorldEventKind.ActorTalked,
                    fallenId, default, $"companion_fell name:{fallen?.Name ?? "?"}"));
                removed++;
            }
            return removed;
        }

        /// <summary>
        /// First deterministic live enemy within guard reach of either the player or companion.
        /// Selection is read-only; the lifecycle records the relationship in HuntTargets.
        /// </summary>
        public ActorRecord FindGuardThreat(
            WorldState world,
            GridPosition player,
            GridPosition companion)
            => Threat(world, player, companion);

        private static ActorRecord Threat(WorldState world, GridPosition player, GridPosition companion)
        {
            if (world?.Actors?.Records == null) return null;
            ActorRecord best = null;
            int bestDist = int.MaxValue;
            foreach (var actor in world.Actors.Records)
            {
                if (actor == null || !actor.IsAlive || actor.Role != ActorRole.Enemy) continue;
                int dist = System.Math.Min(
                    actor.Position.ChebyshevDistanceTo(player),
                    actor.Position.ChebyshevDistanceTo(companion));
                if (dist <= GuardReachCells && dist < bestDist) { bestDist = dist; best = actor; }
            }
            return best;
        }
    }
}
