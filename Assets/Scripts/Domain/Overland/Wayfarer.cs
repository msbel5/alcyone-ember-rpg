using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;

namespace EmberCrpg.Domain.Overland
{
    /// <summary>
    /// Somebody who is on the road, and so is not at home. There is only the one body, and it stands where the road has it.
    /// This row says how long, and why. Whoever has none lives by the day of their town.
    /// </summary>
    public sealed class Wayfarer
    {
        public ActorId Who;
        /// <summary>The settlement they are passing through, 0 in open land.</summary>
        public ulong Town;
        /// <summary>The wagon they drive or have lost, 0 without one, and where it stands beside a road.</summary>
        public ulong Wagon;
        public GridPosition Cart;
        /// <summary>The minute at which they leave that spot, and the one at which they are home again. While something is
        /// still open between them and the player, both are <see cref="Open"/>.</summary>
        public long LeavesAt = Open, HomeAt = Open;
        /// <summary>The player raised a hand against them.</summary>
        public bool Flees;

        public const long Open = long.MaxValue;
    }
}
