// EMB-033: CharacterCreationController portrait generation concern (partial; view is in .Rendering.cs).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Configuration;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Generation;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Loading;
using EmberCrpg.Presentation.Ember.Runtime;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.Worldgen;
using EmberCrpg.Simulation.CharacterCreation;
using EmberCrpg.Simulation.Forge;
using EmberCrpg.Simulation.Generation;
using EmberCrpg.Ui.Foundation;
using EmberCrpg.Simulation.Worldgen;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.CharacterCreation
{
    public sealed partial class CharacterCreationController
    {
        private uint? _activePortraitSeed;
        private EmberCrpg.Domain.Generation.NpcPromptJson _look;
        private string _portraitFor;       // the choices the picture on screen was made for
        private int _paintingAsked;        // the generation a painting was asked for
        private string _portraitState = string.Empty;

        // The look follows from what the player chose. A sketch stands at once, a text model may add one small detail,
        // and then exactly one painting is asked for. It may arrive after this scene is gone.
        private void GeneratePortrait()
        {
            uint portraitSeed = _seed + (uint)_portraitRerolls;
            var look = PlayerLikeness.Describe(_selectedClassId, _selectedBirthsignId, _selectedAlignmentId, _answerChoiceIds,
                MoodToStyle(_worldMood), portraitSeed);
            string choices = portraitSeed + look.ToCanonicalJson();
            if (choices == _portraitFor) return; // walking back and forth through the steps asks for nothing new
            _portraitFor = choices;

            int generation = ++_portraitGenSerial;
            StopPortraitUpgrade();
            _activePortraitSeed = portraitSeed;
            SetLook(look);
            ShowPortraitTexture(CharacterCreationPortraitSwatch.Build(look));
            PlayerPortraitHandoff.Publish(_characterPortraitTexture);
            SetPortraitState("A first sketch of you.");

            string told = !string.IsNullOrWhiteSpace(_llmJson) ? _llmJson : _portraitJsonProvider?.Invoke(portraitSeed, string.Empty);
            if (NpcPromptJsonValidator.TryValidate(told, GenericNpcBaseManifest.CreateDefault(), out var suggested, out _))
                SetLook(PlayerLikeness.WithDetail(look, suggested.DistinctiveFeatures.FirstOrDefault()));
            if (Application.isPlaying)
                _portraitUpgradeRoutine = StartCoroutine(FinishPortrait(portraitSeed, generation, askForDetail: told == null));
        }

        private IEnumerator FinishPortrait(uint portraitSeed, int generation, bool askForDetail)
        {
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            int frames = EmberRuntimeOptionsProvider.Current.CharacterCreation.PortraitForgeWaitFrames;
            for (int waited = 0; waited < frames && ForgeLocator.AssetForge == null; waited++) yield return null;

            if (askForDetail)
            {
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                var detail = DefaultNpcPortraitJsonProvider.RequestAsync(portraitSeed, PortraitPromptBuilder.Build(_look), limit.Token);
                while (!detail.IsCompleted) yield return null;
                if (detail.Status == TaskStatus.RanToCompletion) SetLook(PlayerLikeness.WithDetail(_look, detail.Result));
            }
            _portraitUpgradeRoutine = null;
            AskForPainting(generation);
        }

        private void SetLook(NpcPromptJson look)
        {
            _look = look;
            PortraitJson = look.ToCanonicalJson();
            _panel?.SetText("portraitJson", PortraitJson);
        }

        private void AskForPainting(int generation)
        {
            _paintingAsked = generation;
            var forge = ForgeLocator.AssetForge;
            if (forge == null || !forge.IsAvailable())
            {
                SetPortraitState("No picture model is ready. The sketch stays.");
                return;
            }
            uint seed = _activePortraitSeed ?? _seed;
            var request = PromptComposers.Of("cc_portrait_" + generation.ToString(CultureInfo.InvariantCulture) + "_" + seed.ToString(CultureInfo.InvariantCulture),
                AssetKind.Portrait, PortraitPromptBuilder.Build(_look), MoodToStyle(_worldMood), CallingToGenre(_playerCalling), _worldMood, seed);
            SetPortraitState("Your likeness is being painted. You may go on, it will follow you.");
            _portraitForgeCancellation = new CancellationTokenSource(
                TimeSpan.FromSeconds(EmberRuntimeOptionsProvider.Current.CharacterCreation.PortraitForgeTimeoutSeconds));
            _ = PaintAsync(forge, request, generation, PlayerPortraitHandoff.Version, _portraitForgeCancellation);
        }

        private async Task PaintAsync(IAssetForge forge, AssetGenerationRequest request, int generation, int version, CancellationTokenSource limit)
        {
            AssetGenerationResult painted = null;
            try
            {
                painted = await forge.GenerateAsync(request, limit.Token);
            }
            catch (Exception e)
            {
                Debug.Log("[portrait] " + e.GetType().Name);
            }
            if (ReferenceEquals(_portraitForgeCancellation, limit)) _portraitForgeCancellation = null;
            limit.Dispose();
            if (generation != _portraitGenSerial) return; // the player has rolled again since

            bool good = painted != null && painted.Success && !painted.IsPlaceholder && painted.ImageBytes.Length > 0
                && PlayerPortraitHandoff.PublishPng(painted.ImageBytes, version);
            if (good) ForgeLocator.PictureSource = painted.Source;
            if (this == null) return; // the story has begun; the handoff carries the painting into it
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            if (good && texture.LoadImage(painted.ImageBytes))
            {
                ShowPortraitTexture(texture);
                SetPortraitState("Your likeness, painted by " + painted.Source + ".");
                return;
            }
            Destroy(texture);
            SetPortraitState("The painting failed or took too long. The sketch stays.");
        }

        private void ShowPortraitTexture(Texture2D texture)
        {
            if (_characterPortraitTexture != null)
            {
                if (Application.isPlaying) Destroy(_characterPortraitTexture);
                else DestroyImmediate(_characterPortraitTexture);
            }
            _characterPortraitTexture = texture;
            // The reveal shows the map of the world in the same place.
            if (_step != CreationStep.WorldHistoryReveal) _panel?.SetThumbnail("portrait", texture);
            _panel?.SetVisible("portrait", true);
        }

        private void SetPortraitState(string state)
        {
            _portraitState = state;
            AddLog("[portrait] " + state);
            _panel?.SetText("portraitCaption", state);
            _panel?.SetVisible("portraitCaption", true);
            // The page is drawn anew, otherwise it keeps the old picture.
            if (_redesignView != null && (_step == CreationStep.Portrait || _step == CreationStep.DossierLaunch))
                Render();
        }

        private void StopPortraitUpgrade(bool cancelForge = true)
        {
            if (_portraitUpgradeRoutine != null) StopCoroutine(_portraitUpgradeRoutine);
            _portraitUpgradeRoutine = null;
            if (cancelForge) _portraitForgeCancellation?.Cancel();
            _portraitForgeCancellation = null;
        }

        private void AddLog(string line)
        {
            _logLines.Add(line);
            _panel?.LogLine("log", UiLogSeverity.Info, line);
        }

        private string[] BuildAttributeRollSnapshot()
        {
            var rows = new string[StatOrder.Length];
            for (int i = 0; i < StatOrder.Length; i++)
                rows[i] = StatOrder[i] + "=" + SafeStat(_assignedStats, StatOrder[i]);
            return rows;
        }

        private static string ResolveBirthsignId(uint seed)
        {
            var rows = CharacterCreationCatalog.Birthsigns;
            if (rows.Count == 0) return string.Empty;
            return rows[(int)(seed % (uint)rows.Count)].Id;
        }

    }
}
