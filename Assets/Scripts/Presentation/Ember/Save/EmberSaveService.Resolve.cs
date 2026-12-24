// REF-b (LEFT-019): save-resolution + pending-load split out of EmberSaveService.cs (partial, zero behaviour change).
using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using EmberCrpg.Data.Save;
using EmberCrpg.Presentation.Ember.Inputs;
using EmberCrpg.Presentation.Ember.Runtime;

namespace EmberCrpg.Presentation.Ember.Save
{
    public sealed partial class EmberSaveService
    {
        private static SaveData _pendingLoad;

        /// <summary>Tests point this at a temp folder so they never read or quarantine real player saves.</summary>
        public static string AuditSaveRootOverride
        {
            get => _saveRootOverride;
            set
            {
                FinishAutosave(); // it goes where it was meant to go
                _saveRootOverride = value;
            }
        }
        private static string _saveRootOverride;

        private static string SaveRoot
        {
            get
            {
                FinishAutosave();
                return _saveRootOverride ?? Application.persistentDataPath;
            }
        }

        /// <summary>
        /// Codex audit (fourth pass F-P3): mirror EmberMainMenuUI's build-
        /// scene validation. Editor build only; player builds trust Unity's
        /// runtime resolution.
        /// </summary>
        /// <summary>EMB-011: the quarantine predicate for file slots. A slot is "loadable" only if it
        /// parses to a SaveData carrying a non-empty sceneName; anything else (truncated write, garbage,
        /// schema drift that drops the scene) is treated as corrupt and moved aside by TryLoad so it can
        /// never crash the loader, with the legacy PlayerPrefs blob as the fallback.</summary>
        private static bool IsLoadableSaveJson(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return false;
            return SaveEnvelopeCodec.TryDecode(raw, out _, out _) || SaveEnvelopeCodec.IsFromNewerBuild(raw); // the newer one is kept where it is
        }

        private static bool IsKnownBuildScene(string sceneName)
        {
            return EmberSceneCatalog.IsKnownBuildScene(sceneName);
        }

        /// <summary>
        /// Codex audit Batch 2 / Finding 4: the main-menu Continue() button used
        /// to LoadScene(name) but had no way to push the deserialized SaveData
        /// into the next-scene EmberSaveService — `_pendingLoad` was private.
        /// Now Continue() calls this hook before LoadScene; the new scene's
        /// EmberSaveService picks the payload up in Start() and restores both
        /// the player rig transform and the domain adapter state.
        /// </summary>
        public static void PreparePendingLoad(SaveData data)
        {
            _pendingLoad = data;
        }

        /// <summary>
        /// BD-14 (EMB3-019): single source of truth for "where does the latest save live": the newest
        /// named slot whose world can really be restored, then the legacy integer slot, then the legacy
        /// PlayerPrefs blob. Corrupt envelopes are quarantined; a world this build cannot read is skipped. The
        /// menu Continue/Load path and <see cref="LoadInternal"/> both call this so they can never
        /// diverge (previously the menu read PlayerPrefs(SaveKey) directly and skipped the file slot).
        /// </summary>
        private static string ResolveLatestSaveJson(EmberCrpg.Data.Save.FileSaveRepository repo)
        {
            if (repo != null)
            {
                // ISO-8601 UTC sorts as text; the sort is stable, so ties and stampless slots keep Quick first.
                foreach (var meta in repo.ListAll(repo.ManualCapDefault)
                    .OrderByDescending(m => m.savedAtUtcIso ?? string.Empty, System.StringComparer.Ordinal))
                {
                    if (repo.TryLoadPayload(SlotIdOf(meta), IsLoadableSaveJson, out var slotJson) && IsRestorable(slotJson))
                        return slotJson;
                }

                int lastSlot = PlayerPrefs.GetInt(LastSlotKey, DefaultSlot);
                if (repo.TryLoad(lastSlot, IsLoadableSaveJson, out var fileJson) && IsRestorable(fileJson))
                    return fileJson;
            }
            var legacy = PlayerPrefs.GetString(SaveKey);
            return IsRestorable(legacy) ? legacy : null;
        }

        public static SaveSlotId SlotIdOf(SaveSlotMetadata meta)
        {
            if (string.Equals(meta?.slotKind, SaveSlotKind.Quick.ToString(), System.StringComparison.OrdinalIgnoreCase)) return SaveSlotId.Quick;
            if (string.Equals(meta?.slotKind, SaveSlotKind.Auto.ToString(), System.StringComparison.OrdinalIgnoreCase)) return SaveSlotId.Auto;
            if (string.Equals(meta?.slotKind, SaveSlotKind.Legacy.ToString(), System.StringComparison.OrdinalIgnoreCase)) return SaveSlotId.Legacy;
            return SaveSlotId.Manual(System.Math.Max(0, meta?.slotIndex ?? 0));
        }

        private static bool IsRestorable(string json)
            => SaveEnvelopeCodec.TryDecode(json, out var data, out _) && IsRestorable(data);

        /// <summary>FRP-20 step 2: prove the save maps onto a throwaway world BEFORE the live game is
        /// replaced. Without this a truncated or newer world loaded as a silent fresh start.</summary>
        private static bool IsRestorable(SaveData data)
        {
            return data != null && IsKnownBuildScene(data.sceneName) && HasReadableWorld(data);
        }

        // On any thread: it asks nothing of the engine but its reader of JSON, which is made for that.
        private static bool HasReadableWorld(SaveData data)
        {
            if (string.IsNullOrEmpty(data.domainStateJson)) return true; // rig-only saves predate the world payload
            try { return new JsonSliceSaveService().LoadFromJson(data.domainStateJson) != null; }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[EmberSave] save skipped, its world cannot be read: " + ex.Message);
                return false;
            }
        }

        /// <summary>True when any save file or legacy blob exists, readable or not.</summary>
        public static bool AnySaveExists()
        {
            var repo = new FileSaveRepository(SaveRoot);
            return repo.ListAll(repo.ManualCapDefault).Count > 0
                || repo.SlotExists(PlayerPrefs.GetInt(LastSlotKey, DefaultSlot))
                || PlayerPrefs.HasKey(SaveKey);
        }

        public static UI.SaveLoadScreenState ReadSlotsForMenu()
        {
            var repo = new FileSaveRepository(SaveRoot);
            return new UI.SaveLoadScreenState(repo.ManualCapDefault, repo.ListAll(repo.ManualCapDefault));
        }

        public static bool TryResolveSlot(SaveSlotId slot, out SaveData data)
        {
            data = null;
            return new FileSaveRepository(SaveRoot).TryLoadPayload(slot, IsLoadableSaveJson, out var json)
                && SaveEnvelopeCodec.TryDecode(json, out data, out _) && IsRestorable(data);
        }

        public static bool AuditIsLoadableSaveJson(string raw) => IsLoadableSaveJson(raw);

        public static bool AuditIsKnownBuildScene(string sceneName) => IsKnownBuildScene(sceneName);

        public static string AuditResolveLatestSaveJson(EmberCrpg.Data.Save.FileSaveRepository repo) =>
            ResolveLatestSaveJson(repo);

        public static int AuditDefaultSlot => DefaultSlot;

        public static string AuditSaveKey => SaveKey;

        public static string AuditLastSlotKey => LastSlotKey;

        /// <summary>
        /// BD-14 (EMB3-019): resolves the latest save through the service's durable-file-slot-first
        /// path (PlayerPrefs only as the legacy fallback INSIDE here) and deserializes it. The
        /// main-menu Continue/Load buttons call this instead of reading PlayerPrefs(SaveKey)
        /// themselves, so the menu and in-game load share one path. Returns false when no loadable
        /// save exists or the payload is corrupt/empty.
        /// </summary>
        public static bool TryResolveLatestSave(out SaveData data)
        {
            data = null;
            // The menu has no live service instance, so build a repository over the same root Awake
            // uses (persistentDataPath/saves). Construction is cheap and side-effect-free.
            EmberCrpg.Data.Save.FileSaveRepository repo = null;
            try { repo = new EmberCrpg.Data.Save.FileSaveRepository(SaveRoot); }
            catch (System.Exception) { /* fall through to PlayerPrefs-only resolution */ }

            var json = ResolveLatestSaveJson(repo);
            if (string.IsNullOrEmpty(json)) return false;

            if (!SaveEnvelopeCodec.TryDecode(json, out data, out _)) return false;
            return true;
        }
    }
}
