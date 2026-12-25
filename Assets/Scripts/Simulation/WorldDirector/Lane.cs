using System;

namespace EmberCrpg.Simulation.WorldDirector
{
    /// <summary>A piece of ground with straight sides, in metres from the middle of the settlement.</summary>
    public readonly struct Plot
    {
        public Plot(float x, float z, float halfX, float halfZ)
        {
            X = x;
            Z = z;
            HalfX = halfX;
            HalfZ = halfZ;
        }

        public float X { get; }
        public float Z { get; }
        public float HalfX { get; }
        public float HalfZ { get; }

        public bool Meets(Plot other, float gap)
            => Math.Abs(X - other.X) < HalfX + other.HalfX + gap && Math.Abs(Z - other.Z) < HalfZ + other.HalfZ + gap;

        /// <summary>From the middle of the settlement to its nearest and to its farthest spot.</summary>
        public float Near => Far(Math.Max(0f, Math.Abs(X) - HalfX), Math.Max(0f, Math.Abs(Z) - HalfZ));
        public float Reach => Far(Math.Abs(X) + HalfX, Math.Abs(Z) + HalfZ);

        internal static float Far(float x, float z) => (float)Math.Sqrt(x * x + z * z);
    }

    public enum LaneKind { Main, Side, Alley }

    /// <summary>A straight piece of street. Nothing is ever built on it.</summary>
    public readonly struct Lane
    {
        /// <param name="quarter">Pieces of one street share it. It names the part of the town they run through.</param>
        /// <param name="hand">1 or -1 where houses stand on its left or right only, 0 on both.</param>
        public Lane(float fromX, float fromZ, float toX, float toZ, float halfWidth, LaneKind kind, int quarter, int hand = 0)
        {
            FromX = fromX;
            FromZ = fromZ;
            HalfWidth = halfWidth;
            Kind = kind;
            Quarter = quarter;
            Hand = hand;
            Length = Plot.Far(toX - fromX, toZ - fromZ);
            WayX = (toX - fromX) / Length;
            WayZ = (toZ - fromZ) / Length;
        }

        public float FromX { get; }
        public float FromZ { get; }
        public float WayX { get; }
        public float WayZ { get; }
        public float Length { get; }
        public float HalfWidth { get; }
        public LaneKind Kind { get; }
        public int Quarter { get; }
        public int Hand { get; }

        public (float X, float Z) At(float along) => (FromX + WayX * along, FromZ + WayZ * along);

        public float MetresTo(float x, float z)
        {
            float along = Math.Max(0f, Math.Min(Length, (x - FromX) * WayX + (z - FromZ) * WayZ));
            var (onX, onZ) = At(along);
            return Plot.Far(x - onX, z - onZ);
        }

        /// <summary>Whether a plot reaches into it, or nearer to it than that.</summary>
        public bool Meets(Plot plot, float margin)
        {
            var (midX, midZ) = At(Length / 2f);
            float offX = plot.X - midX, offZ = plot.Z - midZ, half = HalfWidth + margin, wayX = Math.Abs(WayX), wayZ = Math.Abs(WayZ);
            return Math.Abs(offX) < plot.HalfX + wayX * Length / 2f + wayZ * half
                && Math.Abs(offZ) < plot.HalfZ + wayZ * Length / 2f + wayX * half
                && Math.Abs(offX * WayX + offZ * WayZ) < Length / 2f + wayX * plot.HalfX + wayZ * plot.HalfZ
                && Math.Abs(offX * WayZ - offZ * WayX) < half + wayZ * plot.HalfX + wayX * plot.HalfZ;
        }
    }
}
