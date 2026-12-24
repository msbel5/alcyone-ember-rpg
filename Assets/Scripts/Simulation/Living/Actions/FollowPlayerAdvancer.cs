using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Actors.Actions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Living.Actions
{
    /// <summary>
    /// Advances the persistent companion-follow action: one route step in a headless world, a run
    /// along the player's own path behind a walking body.
    /// Player position is deliberately re-read each tick; the action stores no stale cell.
    /// </summary>
    public sealed class FollowPlayerAdvancer : ActionAdvancer
    {
        public FollowPlayerAdvancer(ActionLogManager log) : base(log) { }

        public override ActorActionType Handles => ActorActionType.FollowPlayer;

        protected override void Step(WorldState world, ActorRecord actor, GameTime stamp)
        {
            var state = actor.ActionState;
            if (!CompanionService.IsCompanion(world, actor.Id))
            {
                Fail(world, actor, ActionFailureReason.Interrupted, stamp);
                return;
            }

            var player = CompanionService.FindPlayer(world);
            if (player == null)
            {
                Fail(world, actor, ActionFailureReason.Interrupted, stamp);
                return;
            }

            if (CompanionSystem.AtHeel(world, actor, player))
            {
                TransitionTo(world, actor, state.Succeeded(), ActionLogReason.Arrived, stamp);
                return;
            }

            var movement = CompanionSystem.NextStep(world, actor, player);
            if (!movement.Moved)
            {
                Fail(world, actor, ActionFailureReason.Unreachable, stamp);
                return;
            }

            actor.MoveTo(movement.Position);
            TransitionTo(world, actor, state.Advanced(), ActionLogReason.ProgressTicked, stamp);
        }
    }
}
