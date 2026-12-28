using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>Where a hostile steps next and what it reaches. It walks the floor everybody walks, and it
    /// neither sees nor strikes through a wall.</summary>
    public static class HostilePursuit
    {
        // Keep the original watch radius for old plans. New neighbourhoods can extend well beyond it.
        public static bool InTown(int distance, float radius, bool openLand)
            => !openLand && distance <= System.Math.Max(30f, radius);

        public const int SightCells = 18;
        public const int AggroCells = 3;
        /// <summary>How far a dweller follows from its post. The Warden's ground is its vault.</summary>
        public const int LairCells = 10;
        public const int VaultCells = 8;
        /// <summary>It has no post to go back to.</summary>
        public const int Roams = int.MaxValue;

        public static bool Sees(IWorldNavigability nav, GridPosition from, GridPosition to, int cells = SightCells)
            => from.ChebyshevDistanceTo(to) <= cells && Sight.Clear(nav, from, to);

        /// <summary>Two steps, but not two steps aslant: a sword would not reach back that far.</summary>
        public static bool InReach(IWorldNavigability nav, GridPosition from, GridPosition to)
        {
            int dx = from.X - to.X, dy = from.Y - to.Y;
            return dx * dx + dy * dy <= 5 && Sight.Clear(nav, from, to);
        }

        public static GridPosition Next(IWorldNavigability nav, ActorRecord hostile, GridPosition player, bool hunts, int leash)
        {
            var at = hostile.Position;
            if (!hunts) return leash == Roams ? at : Step(nav, at, hostile.Home);
            if (InReach(nav, at, player)) return at;
            var step = Step(nav, at, player);
            int strayed = step.ChebyshevDistanceTo(hostile.Home);
            return strayed <= leash || strayed < at.ChebyshevDistanceTo(hostile.Home) ? step : at;
        }

        // Someone who leans on a wall stands in a cell nobody can enter, so beside them is close enough.
        private static GridPosition Step(IWorldNavigability nav, GridPosition from, GridPosition to)
            => MovementService.RouteToward(from, to, nav, nav == null || nav.IsWalkable(to) ? 0 : 1).Position;
    }
}
