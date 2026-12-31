using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Infrastructure.AiDm; // ARCH-05: LLM provider impls
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Diagnostics;
using EmberCrpg.Simulation.Forge;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Forge
{
    /// <summary>
    /// Owns the models for the whole run of the game: which files each channel reads, and who answers, this
    /// computer or the session the player pays for. Starting it opens no model, and a channel that is elsewhere
    /// keeps nothing loaded and nothing running here.
    /// </summary>
    public sealed class ForgeBootstrap : MonoBehaviour
    {
        private NativeLlmClient _text;
        private LocalPictureForge _pictures;
        private SerializedAssetForge _pictureQueue;
        private SingleFigureRefiningAssetForge _localForge;
        private ILlmRouter _localRouter;
        private volatile bool _playing;

        public OpenRouterSession Online { get; private set; }
        public ModelBootstrap Installer { get; private set; }

        /// <summary>Every file of every local model, as listed next to the models.</summary>
        public IReadOnlyList<ModelEntry> Manifest { get; private set; }

        /// <summary>The player's own copies. What came with the game is never written to.</summary>
        public string InstalledRoot { get; private set; }
        public string BundledRoot { get; private set; }

        /// <summary>Switched off for this run by a launch option. Proof runs measure the game without its models.</summary>
        public (bool Text, bool Pictures) SwitchedOff { get; private set; }

        public (ModelStage Stage, string Detail) TextStatus => _text.Status();
        public (ModelStage Stage, string Model, string Detail) PictureStatus => _pictures.Status();

        /// <summary>Who writes the lines, and how far that really came.</summary>
        public string DescribeText()
            => Online?.TextEnabled == true ? "OpenRouter, " + OpenRouterSession.TextModel + ", " + Online.Status
                : SwitchedOff.Text ? "switched off for this run"
                : "Qwen 2.5 1.5B on this computer, " + Words(TextStatus.Stage, TextStatus.Detail);

        public string DescribePictures()
        {
            if (Online?.ImagesEnabled == true) return "OpenRouter, " + OpenRouterSession.PortraitModel + ", " + Online.Status;
            var (stage, model, detail) = PictureStatus;
            return SwitchedOff.Pictures ? "switched off for this run"
                : (model.Length == 0 ? "this computer" : model) + ", " + Words(stage, detail);
        }

        private (bool CanAnswer, string Problem) TextHealth()
        {
            if (Online?.TextEnabled == true)
                return (Online.Connected && Online.TextsRemaining > 0, Online.Status == OpenRouterSession.Ready ? null : Online.Status);
            var (stage, detail) = TextStatus;
            return (stage != ModelStage.NotInstalled, SwitchedOff.Text ? "it is switched off for this run"
                : stage == ModelStage.NotInstalled ? "it is not installed"
                : stage == ModelStage.Failed ? "it failed, " + detail : null);
        }

        private static string Words(ModelStage stage, string detail)
        {
            switch (stage)
            {
                case ModelStage.NotInstalled: return "not installed";
                case ModelStage.Installed: return "installed, not used yet";
                case ModelStage.Started: return "started, no result yet";
                case ModelStage.Working: return "working, last result in " + detail;
                case ModelStage.Waiting: return "waiting: " + detail;
                default: return "failed: " + detail;
            }
        }

        private void Awake()
        {
            EmberLog.Sink ??= Debug.Log;
            InstalledRoot = Path.Combine(Application.persistentDataPath, "Models");
            BundledRoot = Path.Combine(Application.streamingAssetsPath, "Models");
            SwitchedOff = ModelPacks.SwitchedOff(Environment.GetCommandLineArgs());
            var list = Path.Combine(BundledRoot, "manifest.json");
            Manifest = ModelManifest.LoadFromJson(File.Exists(list) ? File.ReadAllText(list) : null);
            Installer = gameObject.AddComponent<ModelBootstrap>();
            UseLocalModels();
        }

        // Decoration waits while somebody walks around: it shares the graphics card with the picture on screen.
        private void Update() => _playing = EmberDomainAdapterLocator.Current != null && Time.timeScale > 0f;

        /// <summary>Looks for the models on this disk: at the start, and again after the player installed one.</summary>
        public void UseLocalModels()
        {
            string RootOf(string pack, bool off) =>
                (off ? null : ModelPacks.RootOf(ModelPacks.Files(Manifest, pack), InstalledRoot, BundledRoot))
                ?? Path.Combine(Application.temporaryCachePath, "no-models");

            var oldText = _text;
            var oldForge = _localForge;
            var text = _text = new NativeLlmClient(RootOf(ModelPacks.Text, SwitchedOff.Text));
            _pictures = EmberForgeFactory.BuildForge(RootOf(ModelPacks.SdxlTurbo, SwitchedOff.Pictures), RootOf(ModelPacks.Sd15, SwitchedOff.Pictures));
            _pictureQueue = new SerializedAssetForge(_pictures, new UnityResourceProbe(), () => _playing || ForgeLocator.TextTurns.PlayerWaits, _pictures.HasRoom);
            FigureForge.Use(RootOf(ModelPacks.Figures, SwitchedOff.Pictures));
            _localForge = RuntimeSingleFigureForgeFactory.WrapNpcBillboards(_pictureQueue, BundledRoot);
            _localRouter = new LlmRoutingService(request => text.Complete(request), cloud: null, cloudKind: LlmProviderKind.Mock)
            {
                // M3a: dialogue streams tokens as they decode instead of waiting for the last one.
                LocalStreaming = (request, onPartial) => text.Complete(request, onPartial)
            };
            SelectSession(Online?.Connected == true ? Online : null);
            if (oldText != null)
                Task.Run(() =>
                {
                    oldForge.Dispose();
                    oldText.Dispose();
                });
            var (pictures, fine) = (_pictures, PictureStatus.Model.StartsWith("SDXL", StringComparison.Ordinal));
            LocalFigureSprites.IsFine = () => fine && pictures.IsOnItsFirst;
            EmberLog.For("Models").Info($"text {TextStatus.Stage}, pictures {PictureStatus.Stage} {PictureStatus.Model}");
        }

        public void SelectSession(OpenRouterSession session)
        {
            if (session != null && !session.Connected)
                throw new InvalidOperationException("Authorize the remote provider first.");
            var previous = Online;
            Online = session;
            var text = session?.TextEnabled == true;
            var images = session?.ImagesEnabled == true;
            ForgeLocator.Register(images ? session : _localForge, text ? null : _text,
                text ? session : _localRouter, disposePrevious: false);
            ForgeLocator.TextHealth = TextHealth;
            ForgeLocator.PicturesWait = () => Online?.ImagesEnabled != true && PictureStatus.Stage == ModelStage.Waiting;
            if (text) _text.Suspend();
            else _text.Resume();
            if (images) _pictureQueue.CancelAll();
            if (previous != session) previous?.Dispose();
        }

        private void OnDestroy()
        {
            Online?.Dispose();
            ForgeLocator.Clear();
            _localForge?.Dispose();
            _text?.Dispose();
        }
    }
}
