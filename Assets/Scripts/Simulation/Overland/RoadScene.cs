using System.Collections.Generic;
using EmberCrpg.Domain.Core;

namespace EmberCrpg.Simulation.Overland
{
    public sealed class RoadChoice
    {
        /// <summary>The label is for a button, and the sentence is what one says to somebody's face. It means the same.</summary>
        public string Id, Label, Say;
    }

    /// <summary>What the player sees when something waits on the road, and what can be done about it.</summary>
    public sealed class RoadScene
    {
        public string Title, Text;
        /// <summary>What they say themselves to one who steps up to them. Null where nobody is.</summary>
        public string Says;
        public readonly List<RoadChoice> Choices = new List<RoadChoice>();
        /// <summary>Who it is about, or empty.</summary>
        public ActorId Person;
        internal void Offer(string id, string label, string say = null) => Choices.Add(new RoadChoice { Id = id, Label = label, Say = say });
    }
}
