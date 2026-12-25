using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>Whoever the player talks to stays where they are and picks up their work afterwards, and so does whoever is
    /// out on the road. Danger ends the talk.</summary>
    public static class TalkRules
    {
        private const int DangerCells = 6;

        public static bool Waits(WorldState world, ActorRecord actor) => Talks(world, actor) || Overland.Wayfarers.IsAway(world, actor.Id);

        public static bool Talks(WorldState world, ActorRecord actor)
            => world != null && !world.TalkingTo.IsEmpty && actor.Id.Equals(world.TalkingTo);

        /// <summary>Why the talk cannot go on, in words for the player, or null. <paramref name="lastHealth"/> is
        /// what the speaker had at the previous check.</summary>
        public static string Interruption(WorldState world, int lastHealth)
        {
            if (world.TalkingTo.IsEmpty) return null;
            if (!world.Actors.TryGet(world.TalkingTo, out var speaker) || speaker == null) return "There is nobody left to talk to.";
            if (!speaker.IsAlive) return $"{speaker.Name} is dead.";
            foreach (var hunt in world.HuntTargets)
                if (hunt.TargetId == speaker.Id.Value && world.Actors.TryGet(new ActorId(hunt.HunterId), out var hunter)
                    && hunter != null && hunter.IsAlive && hunter.Position.ChebyshevDistanceTo(speaker.Position) <= DangerCells)
                    return $"{speaker.Name} breaks off. {hunter.Name} is coming for them.";
            return speaker.Vitals.Health.Current < lastHealth ? $"{speaker.Name} is hurt and breaks off." : null;
        }
    }
}
