using System;

namespace EmberCrpg.Domain.Forge
{
    public sealed class SingleFigureRefinementOptions
    {
        public SingleFigureRefinementOptions(int maxAttempts, byte alphaThreshold, int cropPadding, int minimumLargeComponentPixels, float dominantComponentRatio, bool allowBestEffortFallback = false, bool rejectFireArtifacts = false, int fireArtifactMinPixels = 480, int candidates = 1, Func<byte[], int, int, float> judge = null)
        {
            MaxAttempts = Math.Max(1, maxAttempts);
            AlphaThreshold = alphaThreshold;
            CropPadding = Math.Max(0, cropPadding);
            MinimumLargeComponentPixels = Math.Max(1, minimumLargeComponentPixels);
            DominantComponentRatio = Math.Max(0f, dominantComponentRatio);
            AllowBestEffortFallback = allowBestEffortFallback;
            RejectFireArtifacts = rejectFireArtifacts;
            FireArtifactMinPixels = Math.Max(1, fireArtifactMinPixels);
            Candidates = Math.Max(1, candidates);
            Judge = judge;
        }

        public int MaxAttempts { get; }
        public byte AlphaThreshold { get; }
        public int CropPadding { get; }
        public int MinimumLargeComponentPixels { get; }
        public float DominantComponentRatio { get; }
        public bool AllowBestEffortFallback { get; }
        public bool RejectFireArtifacts { get; }
        public int FireArtifactMinPixels { get; }

        /// <summary>How many are painted at once, to keep the best of them. It costs little where the painter opens its models once for all.</summary>
        public int Candidates { get; }

        /// <summary>How good a cut-out figure is: red, green, blue and solid from above, its width and its height. Null to take the first that is accepted.</summary>
        public Func<byte[], int, int, float> Judge { get; }
    }
}
