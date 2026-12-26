using System;
using EmberCrpg.Domain.Actors;

namespace EmberCrpg.Domain.Core
{
    /// <summary>One line of sight over the same blocked cells that movement uses.</summary>
    public static class Sight
    {
        /// <summary>True when no wall lies between the two. The end cells do not count: someone standing in a
        /// doorway can see and be seen.</summary>
        public static bool Clear(IWorldNavigability nav, GridPosition from, GridPosition to)
        {
            if (from.Floor != to.Floor) return false;
            int steps = from.ChebyshevDistanceTo(to);
            for (int i = 1; nav != null && i < steps; i++)
            {
                var cell = from.Translate(
                    (int)Math.Round((to.X - from.X) * (double)i / steps, MidpointRounding.AwayFromZero),
                    (int)Math.Round((to.Y - from.Y) * (double)i / steps, MidpointRounding.AwayFromZero));
                if (nav.BlocksSight(cell)) return false;
            }
            return true;
        }
    }
}
