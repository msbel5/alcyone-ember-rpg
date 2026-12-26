using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living.Actions;

// Design note:
// ScheduleSystem (SOUL-03 → CAN SUYU H2) is the living mover. V1 was a clock-anchor router with
// a HARDCODED 12:00-13:59 lunch window — choreography, not behavior (the audit's canonical
// example). H2 replaced it with a UTILITY SELECTOR over the actor's OWN needs and the clock.
// W32 EAT: the eat option moved to ActionLifecycleSystem (decision + persistent EatAction);
// this system routes only ACTIONLESS actors between rest / work / idle.
// Pure Domain/Simulation: deterministic, no Unity, no I/O.
namespace EmberCrpg.Simulation.Living
{
    /// <summary>Steps living actors one tile toward the behavior their needs currently choose.</summary>
    public sealed class ScheduleSystem
    {
        /// <summary>First game-hour (inclusive) of the working day.</summary>
        public const int WorkStartHour = 6;

        /// <summary>End game-hour (exclusive) of the working day.</summary>
        public const int WorkEndHour = 20;

        // Utility weights: work is a steady pull (55); eating wins once hunger climbs past it
        // (the +20/h ratchet crosses 55 around midday when fed at dawn); resting wins in the
        // evening as fatigue + the night bonus overtake everything.
        public const int WorkScore = 55;
        public const int IdleScore = 35;
        public const int NightRestBonus = 25;

        public void Advance(ActorStore actors, GameTime time)
        {
            Advance(actors, time, world: null);
        }

        /// <summary>B10 §A5: nav-aware overload — the composer path passes `world` so StepToward can
        /// consult world.NavView. Older overloads and tests keep the wall-blind primitive.</summary>
        public void Advance(ActorStore actors, GameTime time, WorldState world)
        {
            if (actors == null)
                return;

            long hour = OnWatchAdvancer.HourOf(time); // where one belongs changes with the hour and with oneself
            actors.EnterHour(hour);
            for (int place = -1; actors.NextIdle(ref place) is { } actor;) // W32 EAT: the action layer owns the legs of the others, see below
            {
                if (actor.StandsIn(hour) || !actor.IsAlive) continue;
                // The player's record waits where they last arrived. A load reads the place from it, so walking it
                // back to the first town's bed would open the wrong place.
                if (actor.Role == ActorRole.Player) continue;

                // W32 EAT: an active (or terminal, not yet consumed) action means the schedule may not touch
                // this actor's cell this tick.
                if (CompanionService.IsCompanion(world, actor.Id)) continue; // at heel, not off to work
                if (TalkRules.Waits(world, actor)) continue;

                // F18 lair guards: a pinned Enemy (home == dayAnchor, the F10 dungeon-dweller contract)
                // has no daily rhythm — its only mover is the hostile-pursuit AI. Stepping it back home
                // every tick rubber-bands an active chase (proof: 1.8m closed instead of ~5.7m over 2.6s).
                if (actor.Role == ActorRole.Enemy && actor.Home.Equals(actor.DayAnchor))
                    continue;

                var target = ChooseTarget(actor, time);
                if (target.Equals(actor.Position))
                {
                    actor.HasNowhereToGo(hour);
                    continue;
                }
                if ((time.Hour == WorkStartHour || time.Hour == WorkEndHour) && TownFolk.IsFolk(actor.Id) && !TownFolk.SetsOut(actor.Id, time)) continue;
                // Round the houses and through the doors; the plain step only when there is no way at all.
                var route = MovementService.RouteToward(actor.Position, target, world?.NavView);
                var next = route.Outcome == MovementStepOutcome.NoRoute
                    ? MovementService.StepToward(actor.Position, target, world?.NavView) : route.Position;
                if (!next.Equals(actor.Position))
                    actor.MoveTo(next);
            }
        }

        /// <summary>True when the supplied timestamp falls within the working day.</summary>
        public static bool IsWorkHour(GameTime time)
        {
            var hour = time.Hour;
            return hour >= WorkStartHour && hour < WorkEndHour;
        }

        /// <summary>H2 UTILITY CORE: the highest-scoring behavior wins; needs drive the score.
        /// W32 EAT: the eat score left for ActionLifecycleSystem (living.decision) — hungry
        /// civilians carry an EatAction and never reach this table. Public so tests can pin
        /// the decision table without simulating movement.</summary>
        public static GridPosition ChooseTarget(ActorRecord actor, GameTime time)
        {
            bool workHour = IsWorkHour(time);

            // The watch holds its post between meals: a hungry guard eats via the action layer
            // (ActionLifecycleSystem.Decide grants EatIntent when no chase is live — pursuit
            // outranks lunch), so guards reaching this table are fed or mid-chase. Enemies
            // keep the curfew commute: classic routing for both.
            if (actor.Role == ActorRole.Guard || actor.Role == ActorRole.Enemy)
                return ClassicTarget(actor, workHour);
            // Whoever lives over their work is there for the guests till the town goes to bed, tired or not.
            if (time.Hour >= WorkStartHour && time.Hour < NeedConsumptionSystem.NightStartHour && actor.Home.Floor != actor.DayAnchor.Floor)
                return ClassicTarget(actor, workHour: true);

            int rest = actor.Needs.Fatigue.Value + (workHour ? 0 : NightRestBonus);
            int work = workHour && !actor.ScheduleState.IsIdle ? WorkScore : 0;
            int idle = workHour ? IdleScore : 0;

            // Deterministic tie order: rest > work > idle.
            if (rest >= work && rest >= idle)
                return actor.Home;
            if (work >= idle)
                return actor.ScheduleState.TargetWorksitePosition;
            return actor.DayAnchor;
        }

        private static GridPosition ClassicTarget(ActorRecord actor, bool workHour)
        {
            if (!workHour)
                return actor.Home;
            var schedule = actor.ScheduleState;
            return schedule.IsIdle ? actor.DayAnchor : schedule.TargetWorksitePosition;
        }

    }
}
