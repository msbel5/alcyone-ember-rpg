using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;

namespace EmberCrpg.Domain.World
{
    /// <summary>What somebody does first who is startled in their house, or called for help.</summary>
    public enum Reaction { None = 0, Looks = 1, Warns = 2, Flees = 3, Hides = 4, Answers = 5 }

    /// <summary>One person who has been startled and has not calmed down yet. It says what they do and why, and where they go. What
    /// they know of it is in their memory and nowhere else.</summary>
    public sealed class AlarmRecord
    {
        public ActorId Person;
        public Reaction Reaction;
        /// <summary>Where they go: to whom they warn, or to where it is safe.</summary>
        public GridPosition Goal;
        /// <summary>What it is about: the crime, or the stranger in this house on this day. One matter startles nobody twice.</summary>
        public string Matter;
        /// <summary>Why they do that and nothing else, in a few words for the log.</summary>
        public string Because;
        public long Since, Until;
        public bool Called;
    }

    /// <summary>What a crime has left on a thing, for whoever uses the house to find. The one who did it is known to the rules, and to
    /// nobody who only finds it.</summary>
    public sealed class CrimeTrace
    {
        /// <summary>The root of everything that is told and fined about it. See PropertyCrimeRules.</summary>
        public string Matter;
        /// <summary>What was done, for whoever sees it: "smash Mira's window".</summary>
        public string Deed;
        public int Fine;
        public long At;
        public ActorId By;
        /// <summary>The minute somebody of the house found it, or 0.</summary>
        public long FoundAt;
    }
}
