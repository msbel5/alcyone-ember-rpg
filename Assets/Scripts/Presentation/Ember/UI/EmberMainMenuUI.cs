using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Configuration;
using EmberCrpg.Domain.Generation;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Loading;
using EmberCrpg.Presentation.Ember.Runtime;
using EmberCrpg.Presentation.Ember.Sprites;
using EmberCrpg.Presentation.Ember.UI.Options;
using TMPro;
using EmberCrpg.Simulation.Generation;
using EmberCrpg.Ui.Foundation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EmberCrpg.Presentation.Ember.UI
{
    public sealed partial class EmberMainMenuUI : MonoBehaviour
    {
        [SerializeField] private string _firstSceneName = EmberScenes.CharacterCreation;

        private IUiPanel _titlePanel;

        private void Awake()
        {
            EnsureEventSystemExists();
            UnlockCursor();

            var newGameButton = FindButton("New Game");
            if (newGameButton != null)
            {
                newGameButton.onClick.AddListener(NewGame);
                FindButton("Continue")?.onClick.AddListener(Continue);
                FindOrCreateOptionsButton(newGameButton)?.onClick.AddListener(OpenOptions);
                FindButton("Quit")?.onClick.AddListener(Quit);
                return;
            }

            MountUiToolkitTitleMenu();
            // Refresh decorations every couple seconds so newly produced PNGs appear next to
            // the menu without a manual reload.
            _decorationRefreshCoroutine = StartCoroutine(RefreshDecorationsLoop());
        }

        private UnityEngine.Coroutine _decorationRefreshCoroutine;

        private System.Collections.IEnumerator RefreshDecorationsLoop()
        {
            var seconds = EmberRuntimeOptionsProvider.Current.Menu.DecorationRefreshSeconds;
            // Hash-based change detection so we only rebuild the decoration strip when
            // the generated directory actually changes.
            string lastSignature = string.Empty;
            for (;;)
            {
                yield return new UnityEngine.WaitForSecondsRealtime(seconds);
                var sig = BuildGeneratedDirectorySignature();
                if (sig != lastSignature)
                {
                    lastSignature = sig;
                    PopulateDecorations();
                }
            }
        }

        private static string BuildGeneratedDirectorySignature()
        {
            var root = ForgeRuntimeHelpers.ResolveRuntimeRoot();
            var dir = System.IO.Path.Combine(root, "Assets", "Generated", "Core");
            if (!System.IO.Directory.Exists(dir)) return string.Empty;
            var files = System.IO.Directory.GetFiles(dir, "*.png");
            System.Array.Sort(files, System.StringComparer.OrdinalIgnoreCase);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < files.Length; i++)
            {
                sb.Append(System.IO.Path.GetFileName(files[i]));
                sb.Append('=');
                sb.Append(new System.IO.FileInfo(files[i]).Length);
                sb.Append(';');
            }
            return sb.ToString();
        }

        private void PopulateDecorations()
        {
            // MainMenu shows only the splash backdrop now (icons + decoration strip removed per
            // design direction). Re-apply in case Boot regenerated splash_background after mount.
            ApplyGeneratedBackdrop();
        }

        private void OnDestroy()
        {
            CloseLoadList();
            if (_titlePanel == null) return;
            UiSurfaceLocator.Current?.Unmount(_titlePanel);
            _titlePanel = null;
        }

        private void MountUiToolkitTitleMenu()
        {
            VisibleUiSurface.Ensure();
            _titlePanel = UiSurfaceLocator.Current?.Mount("TitleMenu");
            _titlePanel?.SetText("version", "Alcyone Ember — early build");
            _titlePanel?.SetText("status", "The Missing  ·  One town, a missing loved one and a secret below.");
            _titlePanel?.SetButtonHandler("new_game", NewGame);
            _titlePanel?.SetButtonHandler("open_world", () => StartAdventure(false));
            _titlePanel?.SetButtonHandler("continue", Continue);
            _titlePanel?.SetButtonHandler("load", LoadGame);
            _titlePanel?.SetButtonHandler("options", OpenOptions);
            _titlePanel?.SetButtonHandler("quit", Quit);
            // Pull whatever PNGs already exist on disk immediately so proof captures (and any
            // post-Boot return-to-menu) show decorations without waiting for the 2s refresh tick.
            PopulateDecorations();
        }

        public void OpenOptions() => OptionsScreen.Show();

        private void ApplyGeneratedBackdrop()
        {
            if (_titlePanel == null) return;
            var tex = LoadGeneratedTexture("splash_background");
            if (tex != null) _titlePanel.SetThumbnail("backdrop", tex);
        }

        private static Texture2D LoadGeneratedTexture(string entryId)
        {
            return GeneratedCoreTextureLoader.TryLoad(entryId, TextureWrapMode.Clamp, FilterMode.Bilinear, false);
        }

        private static async Task RunScenarioAssetTopUpAsync()
        {
            var options = EmberRuntimeOptionsProvider.Current;
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            await ForgeRuntimeHelpers.WaitForForgeAsync(options.Menu.ForgeWaitFrames);

            LoadingScreen.ShowForContext(new LoadingScreenContext("character_creation", "Preparing Character Creation", "generation"));
            LoadingScreen.SetProgress(0f, "Scanning scenario assets");
            LoadingScreen.LogLine(UiLogSeverity.Info, "[new-game] scanning scenario assets");

            var forge = ForgeLocator.AssetForge;
            if (forge == null || !forge.IsAvailable())
            {
                LoadingScreen.LogLine(UiLogSeverity.Warning, "[new-game] forge unavailable; cached assets only");
                await Task.Delay(options.Menu.PreSceneDelayMs);
                return;
            }

            var selected = SelectScenarioEntries(CoreAssetManifest.CreateDefault().Entries);
            var root = ForgeRuntimeHelpers.ResolveRuntimeRoot();
            var flow = new VisibleGenerationFlow(
                root,
                forge,
                StaticPromptCatalog.CreateDefault(),
                new GenerationFailureLog(Path.Combine(root, "Logs", "generation-failures.json")));

            int scanned = 0;
            int started = 0;
            flow.ScanRow += (row, entry) =>
            {
                scanned++;
                LoadingScreen.SetProgress(selected.Count == 0 ? 1f : (float)scanned / selected.Count * 0.35f, "Scan " + row.EntryId);
                LoadingScreen.LogLine(row.State == EntryState.Cached ? UiLogSeverity.Info : UiLogSeverity.Warning, "[scan] " + row.EntryId + " => " + row.State);
            };
            flow.ScanThumbnail += (row, entry, bytes) => LoadingScreen.ShowThumbnail(ForgeRuntimeHelpers.TryDecodeTexture(bytes), row.EntryId + " cached");
            flow.EntryStarted += entry =>
            {
                started++;
                LoadingScreen.SetProgress(0.35f, "Generating " + entry.Id);
                LoadingScreen.LogLine(UiLogSeverity.Info, "[start] " + entry.Id);
            };
            flow.EntrySucceeded += (entry, bytes, elapsedMs) =>
            {
                LoadingScreen.SetProgress(selected.Count == 0 ? 1f : 0.35f + (0.65f * started / selected.Count), "Generated " + entry.Id);
                LoadingScreen.ShowThumbnail(ForgeRuntimeHelpers.TryDecodeTexture(bytes), entry.Id);
                LoadingScreen.LogLine(UiLogSeverity.Success, "[ok] " + entry.Id + " " + elapsedMs + "ms");
            };
            flow.EntryFailed += (entry, reason, exceptionType) =>
                LoadingScreen.LogLine(UiLogSeverity.Error, "[error] " + entry.Id + " " + reason);

            var result = await flow.RunCoreAssetTopUpAsync(selected, CancellationToken.None);
            LoadingScreen.SetProgress(1f, "Scenario assets ready");
            LoadingScreen.LogLine(UiLogSeverity.Success, "[new-game] scenario top-up complete: " + result.SucceededGeneration + "/" + result.StartedGeneration + " generated");
            await Task.Delay(options.Menu.ScenarioReadyDelayMs);
        }

        private static List<ManifestEntry> SelectScenarioEntries(IReadOnlyList<ManifestEntry> entries)
        {
            var tokens = EmberRuntimeOptionsProvider.Current.Menu.ScenarioManifestIds;
            var selected = new List<ManifestEntry>();
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (!entry.RequiresGeneration) continue;
                if (MatchesScenarioId(entry.Id, tokens))
                    selected.Add(entry);
            }
            return selected;
        }

        private static bool MatchesScenarioId(string entryId, IReadOnlyList<string> tokens)
        {
            if (string.IsNullOrWhiteSpace(entryId) || tokens == null || tokens.Count == 0) return false;
            for (int i = 0; i < tokens.Count; i++)
            {
                var token = tokens[i];
                if (string.IsNullOrWhiteSpace(token)) continue;
                if (token.EndsWith("_", System.StringComparison.Ordinal))
                {
                    if (entryId.StartsWith(token, System.StringComparison.Ordinal)) return true;
                }
                else if (string.Equals(entryId, token, System.StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private static Button FindButton(string name)
        {
            var roots = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < roots.Length; i++)
                if (roots[i].name == name && roots[i].TryGetComponent<Button>(out var button))
                    return button;
            return null;
        }

        private static Button FindOrCreateOptionsButton(Button referenceButton)
        {
            var existing = FindButton("Options") ?? FindButton("OPTIONS");
            if (existing != null || referenceButton == null)
                return existing;

            var clone = Object.Instantiate(referenceButton.gameObject, referenceButton.transform.parent);
            clone.name = "Options";
            if (clone.TryGetComponent<Button>(out var button))
                button.onClick = new Button.ButtonClickedEvent();

            var quit = FindButton("Quit");
            clone.transform.SetSiblingIndex(quit != null
                ? quit.transform.GetSiblingIndex()
                : referenceButton.transform.GetSiblingIndex() + 1);
            ApplyButtonLabel(clone.transform, "OPTIONS");
            return clone.GetComponent<Button>();
        }

        private static void ApplyButtonLabel(Transform root, string label)
        {
            var tmp = root.GetComponentInChildren<TMP_Text>(includeInactive: true);
            if (tmp != null)
                tmp.text = label;

            var legacy = root.GetComponentInChildren<Text>(includeInactive: true);
            if (legacy != null)
                legacy.text = label;
        }
    }
}
