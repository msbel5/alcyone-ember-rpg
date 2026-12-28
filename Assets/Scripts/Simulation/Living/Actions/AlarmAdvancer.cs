using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Actors.Actions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Interaction;

namespace EmberCrpg.Simulation.Living.Actions
{
    /// <summary>Walks somebody who was startled to where they want to be, step by step round whatever is in the way, and keeps them there
    /// until it is over. What they want is settled in FirstReaction.</summary>
    public sealed class AlarmAdvancer : ActionAdvancer
    {
        public AlarmAdvancer(ActionLogManager log, ActorActionType handles) : base(log) => Handles = handles;

        public override ActorActionType Handles { get; }

        public static AlarmRecord Of(WorldState world, ActorRecord actor, GameTime stamp)
            => world.Alarms.Count == 0 ? null : world.Alarms.Find(alarm => alarm.Person.Equals(actor.Id) && alarm.Until > stamp.TotalMinutes);

        public static ActorActionType KindOf(Reaction reaction) => reaction is Reaction.Flees or Reaction.Hides ? ActorActionType.Flee : ActorActionType.Confront;

        protected override void Step(WorldState world, ActorRecord actor, GameTime stamp)
        {
            var alarm = Of(world, actor, stamp);
            if (alarm == null || KindOf(alarm.Reaction) != Handles)
            {
                TransitionTo(world, actor, actor.ActionState.Succeeded(), ActionLogReason.Completed, stamp); // it is over, or they think better of it
                return;
            }
            // An awakened resident can discover the damage before leaving home for work.
            if (actor.Position.On(0).ChebyshevDistanceTo(actor.Home.On(0)) <= 6)
                foreach (var fixture in world.Fixtures.Rows)
                    if (fixture.Keeper.Equals(actor.Id) && fixture.Trace is { FoundAt: 0 } trace && trace.Matter == alarm.Matter)
                        PropertyCrimeRules.FindTrace(world, actor, fixture, stamp);

            int near = Handles == ActorActionType.Confront ? FirstReaction.SpeakingDistance : 0;
            bool there = actor.Position.ChebyshevDistanceTo(alarm.Goal) <= near && (near == 0 || Sight.Clear(world.NavView, actor.Position, alarm.Goal));
            if (there && alarm.Reaction == Reaction.Flees) alarm.Until = stamp.TotalMinutes; // outside. Now they can tell somebody
            if (!there)
            {
                var step = MovementService.RouteToward(actor.Position, alarm.Goal, world.NavView, near == 0 ? 0 : 1);
                if (step.Moved) actor.MoveTo(step.Position);
            }
            TransitionTo(world, actor, actor.ActionState.Advanced(), ActionLogReason.ProgressTicked, stamp);
        }
    }
}
