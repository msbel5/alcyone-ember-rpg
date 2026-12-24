using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        private const int FoeAhead = 14, SightInOpenLand = 300;

        /// <summary>What waits on the road for an answer, or null.</summary>
        public RoadScene ReadRoad() => _world?.Journey == null ? null : RoadEvents.Read(_world);

        /// <summary>
        /// The player's answer. What comes of it is settled here and now, and the DM tells of it whenever it is ready.
        /// Where steel was drawn the party stands in open land, with the one it was drawn against a few steps ahead.
        /// </summary>
        public string AnswerRoad(string choice, out bool fight)
        {
            var foe = _world.Journey.Waiting != null && _world.Journey.Waiting.StartsWith(RoadEvents.Fire, System.StringComparison.Ordinal) ? RoadEvents.Foe(_world) : null;
            string said = RoadEvents.Answer(_world, choice, out fight);
            if (said == null || choice == RoadEvents.Look) return said;
            int dice = said.LastIndexOf(" [", System.StringComparison.Ordinal);
            NarrateStory(dice > 0 ? said.Substring(0, dice) : said);
            if (!fight || foe == null) return said;
            var spot = _world.Journey.Spot(_world.Overland);
            WayAhead(out float bearing);
            float ahead = bearing * UnityEngine.Mathf.Deg2Rad;
            StandInOpenLand(spot);
            var cell = spot.Moved(UnityEngine.Mathf.Sin(ahead) * FoeAhead, UnityEngine.Mathf.Cos(ahead) * FoeAhead, _world.Overland).Cell;
            foe.Rehome(cell, cell); // whoever flees from here finds them here again
            foe.MoveTo(cell);
            return said;
        }

        /// <summary>For a road that is walked without a screen: whatever waits is passed by. False when nothing does.</summary>
        public bool PassBy() => ReadRoad() is { } scene && AnswerRoad(scene.Choices[scene.Choices.Count - 1].Id, out _) != null;

        /// <summary>Out of the towns one meets whoever really is there: outlaws, and nobody from a town far away.</summary>
        private bool IsNearInOpenLand(ActorRecord actor)
            => _world.OpenLand is { } middle && actor.Role == ActorRole.Enemy && actor.Position.ChebyshevDistanceTo(middle) <= SightInOpenLand;
    }
}
