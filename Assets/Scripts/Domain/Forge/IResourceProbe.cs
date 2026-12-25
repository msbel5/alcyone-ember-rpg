using System;

namespace EmberCrpg.Domain.Forge
{
    /// <summary>What there is of the graphics card for this game at this moment, in megabytes. Unknown when it cannot be
    /// read: the size of the card alone says nothing about who else uses it.</summary>
    public readonly struct VideoMemory
    {
        private readonly long _unclaimed;

        /// <param name="unclaimed">What no program has taken at all. The system promises a budget before it looks for the room.</param>
        public VideoMemory(long card, long budget, long used, long unclaimed = long.MaxValue)
        {
            IsKnown = true;
            Card = card;
            Budget = budget;
            Used = used;
            _unclaimed = unclaimed;
        }

        public bool IsKnown { get; }
        public long Card { get; }
        /// <summary>What the system lets this process use. It shrinks while other programs need the card.</summary>
        public long Budget { get; }
        /// <summary>By this process, the picture on screen and an open model together.</summary>
        public long Used { get; }
        public long Free => Math.Max(0L, Math.Min(Budget - Used, _unclaimed));
    }

    public interface IResourceProbe
    {
        VideoMemory Video() => default;
        long AvailableVideoMemoryMb();
        long AvailableSystemMemoryMb();
    }

    public sealed class NullResourceProbe : IResourceProbe
    {
        public VideoMemory Video() => new VideoMemory(long.MaxValue, long.MaxValue, 0L);
        public long AvailableVideoMemoryMb() => long.MaxValue;
        public long AvailableSystemMemoryMb() => long.MaxValue;
    }
}
