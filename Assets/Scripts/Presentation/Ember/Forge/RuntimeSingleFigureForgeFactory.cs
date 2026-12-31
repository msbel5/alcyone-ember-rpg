using System;
using EmberCrpg.Data.GeneratedAssets;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Simulation.Forge;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Forge
{
    /// <summary>Builds the runtime NPC-sprite refinement decorator used by every ForgeLocator path.</summary>
    public static class RuntimeSingleFigureForgeFactory
    {
        private const byte AlphaThreshold = 160;
        private const int CropPadding = 12;
        private const int MinimumLargeComponentPixels = 1024;
        private const float DominantComponentRatio = 0.7f;
        private const float UpperBodyFraction = 0.42f;
        private const int UpperBodyMinimumPixels = 400;
        private const int MaxAttempts = 9;
        private const int Candidates = 3; // on the graphics card one more takes two seconds. On the processor it takes a minute

        public static SingleFigureRefiningAssetForge WrapNpcBillboards(IAssetForge serializedForge, string modelRoot, Action<string> log = null)
        {
            if (serializedForge == null) throw new ArgumentNullException(nameof(serializedForge));
            if (string.IsNullOrWhiteSpace(modelRoot)) throw new ArgumentException("Model root is required.", nameof(modelRoot));

            var matte = new OnnxImageMatteService(modelRoot, OnnxExecutionProviderPreference.CpuOnly, allowUserModel: true);
            var gate = new ConnectedComponentSingleFigureGate(
                AlphaThreshold,
                MinimumLargeComponentPixels,
                DominantComponentRatio,
                UpperBodyFraction,
                UpperBodyMinimumPixels);
            var options = new SingleFigureRefinementOptions(
                MaxAttempts,
                AlphaThreshold,
                CropPadding,
                MinimumLargeComponentPixels,
                DominantComponentRatio,
                allowBestEffortFallback: false,
                candidates: EmberForgeFactory.UseCuda ? Candidates : 1,
                judge: FigurePose.Score);

            return new SingleFigureRefiningAssetForge(
                serializedForge,
                matte,
                gate,
                options,
                SingleFigureSpritePolicies.NpcOnly,
                log ?? (message => Debug.Log(message)));
        }
    }
}
