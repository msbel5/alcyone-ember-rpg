using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Actors.Actions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;

// Design note:
// W34-01 §5.3: the multi-hour Running action that owns night recovery. Fatigue drops ONLY
// here, ONLY while Running — the fiat's positionless hourly subtraction is dead, so an actor
// who never reached its bed stays tired (RUH_TESHIS §10 acceptance). The template's pursuit
// probe runs before every Step: a hunted sleeper WAKES as Failed(Interrupted) for free.
namespace EmberCrpg.Simulation.Living.Actions
{
    /// <summary>Sleeps in place until dawn, recovering fatigue on a fixed tick ladder.</summary>
    public sealed class SleepAdvancer : ActionAdvancer
    {
        // The retired fiat rate kept verbatim: NightSleepFatigueRecovery(40)/hour spread over
        // ticks. 40/60 = 2/3 -> 2 points every 3rd Running tick. Integer-only (determinism
        // constitution — no floats); ProgressTicks lives on ActorActionState, so the ladder is
        // independent of chunk boundaries (stateless-advancer rule).
        public const int RecoveryPerStep = 2;
        public const int TicksPerRecoveryStep = 3;
        private const int HealthANightIn = 12;

        private readonly NeedMoodEvaluator _mood = new NeedMoodEvaluator(); // stateless helper

        public SleepAdvancer(ActionLogManager log) : base(log) { }

        public override ActorActionType Handles => ActorActionType.Sleep;

        /// <summary>One more minute for a sleeper in their own bed whom nobody hunts. From then on every minute is like it, so
        /// nobody looks at them again before something stirs them. False when anything is not in order; then the step below
        /// looks into it.</summary>
        public bool SleepsOn(WorldState world, ActorRecord actor, GameTime stamp)
        {
            var state = actor.ActionState;
            if (SleepOperations.IsRoused(world, actor, stamp)) return false;
            if (state.Phase != ActionPhase.Running || CompanionService.IsCompanion(world, actor.Id)
                || FarmOperations.Chebyshev(actor.Position, actor.Home) > SleepOperations.BedReachCells || !HasTheBed(world, actor, state)) return false;
            TransitionTo(world, actor, OneMoreMinute(actor, state), ActionLogReason.ProgressTicked, stamp);
            world.Actors.Night = Night;
            actor.SleepsUndisturbed();
            return true;
        }

        // Same validation triple as MoveToBed: row exists + matches + still names MY home.
        private static bool HasTheBed(WorldState world, ActorRecord actor, in ActorActionState state)
            => world.Reservations != null && world.Reservations.TryGetByActor(actor.Id.Value, out var row)
                && row.Id == state.ReservationId.Value && SleepOperations.IsBedOf(row.ItemTag, actor.Home);

        protected override void Step(WorldState world, ActorRecord actor, GameTime stamp)
        {
            var state = actor.ActionState;
            if (SleepOperations.IsRoused(world, actor, stamp))
            {
                Fail(world, actor, ActionFailureReason.Interrupted, stamp);
                return;
            }
            if (!HasTheBed(world, actor, state))
            {
                Fail(world, actor, ActionFailureReason.ReservationLost, stamp);
                return;
            }
            // Pushed out of bed (witness-nudge class): the ConsumeFood displaced-diner
            // precedent applied to the bedroom — remote sleeping is refused by the OP.
            if (FarmOperations.Chebyshev(actor.Position, actor.Home) > SleepOperations.BedReachCells)
            {
                Fail(world, actor, ActionFailureReason.Unreachable, stamp);
                return;
            }
            // Dawn completes the night. CONSTRAINT (§11 risk 5): the SAME IsNightHour predicate
            // MoveToBed's TimedOut reads — two hour comparisons would fork off-by-one at 06:00.
            if (!SleepOperations.IsNightHour(stamp.Hour))
            {
                world.Reservations.Release(state.ReservationId.Value);
                var health = actor.Vitals.Health; // a night's sleep mends a little of what is left of a wound
                if (health.Current < health.Max) actor.ApplyVitals(actor.Vitals.WithHealth(health.Restore(System.Math.Max(1, health.Max / HealthANightIn))));
                TransitionTo(world, actor, state.Succeeded(), ActionLogReason.Completed, stamp);
                return;
            }

            // Phase BOUNDARIES are the log grammar (B21): one Started/one Completed per night —
            // in-phase ticks pass through TransitionTo unlogged. No WorldEvent is published
            // (unlike meal_eaten, sleep has no counter reader; least LOC).
            TransitionTo(world, actor, OneMoreMinute(actor, state), ActionLogReason.ProgressTicked, stamp);
        }

        private ActorActionState OneMoreMinute(ActorRecord actor, in ActorActionState state)
        {
            var (progressed, needs, mood) = Night(state, actor.Needs, actor.Mood, 1);
            actor.ApplyNeeds(needs);
            actor.ApplyMood(mood);
            return progressed;
        }

        // Every 3rd Running tick recovers 2 points (fiat parity; NeedValue clamps at 0, as
        // the fiat did). Fatigue 0 does NOT end the night: the actor stays abed until dawn —
        // the fiat-era picture kept, and no aimless 03:00 wanderers are minted. Hunger and thirst
        // stand still meanwhile, so many minutes at once are the same as one after the other.
        private (ActorActionState, ActorNeeds, ActorMood) Night(ActorActionState state, ActorNeeds needs, ActorMood mood, int minutes)
        {
            int steps = (state.ProgressTicks + minutes) / TicksPerRecoveryStep - state.ProgressTicks / TicksPerRecoveryStep;
            if (steps > 0)
            {
                needs = needs.WithFatigue(new NeedValue(needs.Fatigue.Value - steps * RecoveryPerStep));
                mood = _mood.Evaluate(needs);
            }
            return (state.Advanced(minutes), needs, mood);
        }
    }
}
