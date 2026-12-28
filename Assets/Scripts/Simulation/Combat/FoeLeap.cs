using System;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;

namespace EmberCrpg.Simulation.Combat
{
    /// <summary>
    /// A rush in a straight lane that is fixed when the foe crouches. It ends one step before the spot where its target stood then, and
    /// whoever is still in the lane when it comes is struck. It goes over free floor only: a pillar, a shut door or somebody on the way
    /// means there is no leap. All in metres and cells of one place, so what is drawn on the floor is what counts.
    /// </summary>
    public static class FoeLeap
    {
        public const int Nearest = 2, Farthest = 7;
        /// <summary>From here on the rush is long enough that it need not make room first.</summary>
        public const int Roomy = 3;
        /// <summary>Seconds from the first sign to the start, in the air, and lost after a landing beside nobody.</summary>
        public const float Crouch = 1.1f, Flight = 0.35f, Stumble = 1.4f;
        /// <summary>How wide the lane is, and how far it runs on past the spot where the feet come down.</summary>
        public const float Lane = 1.5f, Past = 1.4f;
        private const float Body = 0.3f; // half of whoever stands there

        /// <param name="taken">Whether nobody can come down or pass there.</param>
        /// <param name="lands">The cell its feet come down in.</param>
        public static bool TryLine(IWorldNavigability nav, GridPosition from, GridPosition target, Func<GridPosition, bool> taken, out GridPosition lands)
        {
            lands = from;
            int far = from.ChebyshevDistanceTo(target);
            if (from.Floor != target.Floor || far < Nearest || far > Farthest || !Sight.Clear(nav, from, target)) return false;
            for (int i = 1; i < far; i++)
            {
                var cell = Between(from, target, i, far);
                if (nav != null && !nav.IsWalkable(cell) || taken(cell)) return false;
                lands = cell;
            }
            return true;
        }

        /// <summary>One bound away from somebody who is too close, to where the next rush has room: as far as the floor allows, and
        /// never out of their sight.</summary>
        public static bool TryBack(IWorldNavigability nav, GridPosition from, GridPosition player, Func<GridPosition, bool> taken, out GridPosition lands)
        {
            lands = from;
            int best = Roomy - 1;
            for (int way = 0; way < 9; way++)
            {
                int dx = way % 3 - 1, dy = way / 3 - 1;
                for (int far = 1; far <= 4 && (dx != 0 || dy != 0); far++)
                {
                    var cell = from.Translate(dx * far, dy * far);
                    if (nav != null && !nav.IsWalkable(cell) || taken(cell)) break;
                    if (cell.ChebyshevDistanceTo(player) <= best || !Sight.Clear(nav, cell, player) || !Sight.Clear(nav, from, cell)) continue;
                    best = cell.ChebyshevDistanceTo(player);
                    lands = cell;
                }
            }
            return best >= Roomy;
        }

        private static GridPosition Between(GridPosition from, GridPosition to, int step, int steps)
            => from.Translate((int)Math.Round((to.X - from.X) * (double)step / steps, MidpointRounding.AwayFromZero), (int)Math.Round((to.Y - from.Y) * (double)step / steps, MidpointRounding.AwayFromZero));

        /// <summary>Whether somebody with their feet there is in the lane.</summary>
        public static bool Catches((float X, float Z) from, (float X, float Z) lands, (float X, float Z) who)
        {
            float x = lands.X - from.X, z = lands.Z - from.Z, length = (float)Math.Sqrt(x * x + z * z);
            if (length < 0.01f) return false;
            float gx = who.X - from.X, gz = who.Z - from.Z, along = (gx * x + gz * z) / length, aside = Math.Abs(gx * z - gz * x) / length;
            return aside < Lane / 2f + Body && along > -Body && along < length + Past + Body;
        }
    }
}
