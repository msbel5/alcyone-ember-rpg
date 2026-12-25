using System;
using EmberCrpg.Domain.Forge;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Forge
{
    public sealed class UnityResourceProbe : IResourceProbe
    {
        /// <summary>A test that needs a full card, or one that cannot be read, puts its own answer here.</summary>
        public static Func<VideoMemory> Instead;

        public VideoMemory Video() => Instead?.Invoke() ?? GraphicsMemory.Read();

        public long AvailableVideoMemoryMb() => Video() is { IsKnown: true } card ? card.Free : 0L;

        public long AvailableSystemMemoryMb() => SystemInfo.systemMemorySize;
    }
}
