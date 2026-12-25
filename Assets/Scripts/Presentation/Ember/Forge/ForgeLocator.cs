using System;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Infrastructure.AiDm; // ARCH-05: LLM provider impls

namespace EmberCrpg.Presentation.Ember.Forge
{
    public static class ForgeLocator
    {
        public static IAssetForge AssetForge { get; private set; }
        public static NativeLlmClient NativeLlm { get; private set; }
        public static ILlmRouter LlmRouter { get; private set; }

        /// <summary>One line for everybody who asks a text model. It outlives a world, so a new game never talks
        /// over a request of the old one.</summary>
        public static readonly TextTurnQueue TextTurns = new TextTurnQueue();

        /// <summary>Who really wrote the last line and drew the last picture on screen. Shown with the models.</summary>
        public static string TextSource { get; set; } = "none yet";
        public static string PictureSource { get; set; } = "none yet";

        /// <summary>Whether asking the text model can help at all, and what is wrong with it when something is.
        /// Set by whoever starts the models.</summary>
        public static Func<(bool CanAnswer, string Problem)> TextHealth { get; set; }

        /// <summary>True while the pictures wait for room on the graphics card. Set by whoever starts the models.</summary>
        public static Func<bool> PicturesWait { get; set; }

        public static void Register(IAssetForge forge, NativeLlmClient llm, ILlmRouter router, bool disposePrevious = true)
        {
            // A session switch temporarily borrows the locator. The bootstrap retains both owners.
            if (disposePrevious) SetAssetForge(forge);
            else AssetForge = forge;
            NativeLlm = llm;
            LlmRouter = router;
        }

        public static void SetAssetForge(IAssetForge forge)
        {
            // Just store the forge + dispose the previous one. Serialization (one-at-a-time + the RAM guard)
            // is applied by the BOOTSTRAP callers, which wrap the real forge in a SerializedAssetForge. That
            // keeps this locator engine-free (no UnityResourceProbe reference) so the fallback harness — which
            // compiles ForgeLocator — does not pull in UnityEngine.
            if (object.ReferenceEquals(AssetForge, forge)) return;
            (AssetForge as IDisposable)?.Dispose();
            AssetForge = forge;
        }

        public static void Clear()
        {
            (AssetForge as IDisposable)?.Dispose();
            AssetForge = null;
            NativeLlm = null;
            LlmRouter = null;
            TextHealth = null;
            PicturesWait = null;
        }
    }
}
