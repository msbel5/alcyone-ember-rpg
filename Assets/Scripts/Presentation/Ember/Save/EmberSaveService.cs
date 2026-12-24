// Why this file is intentionally long: EmberSaveService owns the Unity-facing save/load orchestration, status UI, and slot metadata bridge while pure file IO remains in Data.Save.
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using EmberCrpg.Data.Save;
using EmberCrpg.Presentation.Ember.Inputs;

namespace EmberCrpg.Presentation.Ember.Save
{
    // Codex audit (fifth pass J-P3): SaveData moved to SaveData.cs so the
    // service file holds only the MonoBehaviour and its private helpers.

    public sealed partial class EmberSaveService : MonoBehaviour
    {
        // Both PlayerPrefs keys belong to old versions. They are read, never written: a large world is tens of
        // megabytes, which does not belong in the registry.
        private const string SaveKey = "ember.save.v1";
        private const string LastSlotKey = "ember.save.lastslot";
        private const int DefaultSlot = 0;
        // EMB-011: durable saves live in files under persistentDataPath/saves/slot_N.json; the
        // PlayerPrefs blob is demoted to a legacy fallback so old saves still load.
        private static FileSaveRepository Repo => new FileSaveRepository(SaveRoot);

        private void Update()
        {
            if (_autosave is { IsCompleted: true }) FinishAutosave();
            // An open screen also means dead, typing or on the road: none of those may be saved or replaced by a key.
            if (EmberCrpg.Presentation.Ember.UI.InGame.InGameUiController.AnyScreenOpen) return;
            if (EmberInput.SaveQuick) Save();
            if (EmberInput.LoadQuick) Load();
        }

        public void Save()
        {
            // BUG-SAVE-CRASH: a quick-save (F5) in some scenes closed the game with NO managed
            // exception in Player.log — i.e. it escaped as a hard quit. The inner domain export was
            // already guarded, but anything else in this method (a null deref outside those guards,
            // a scene missing an expected component) would propagate out of Update and take the
            // process down. Wrap the WHOLE body so a quick-save can NEVER crash/close the game:
            // every catchable managed failure is logged and surfaced as a "Save failed" status, and
            // the player keeps playing. (A StackOverflowException is uncatchable by design, but the
            // save path is flat field-mapping with no recursion, so that is not a live risk here.)
            Debug.Log("[EmberSave] quick-save start");
            try
            {
                SaveInternal(SaveSlotId.Quick);
                Debug.Log("[EmberSave] quick-save ok");
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[EmberSave] quick-save failed: " + ex);
                ShowStatus("Save failed.");
            }
        }

        public void SaveSlot(SaveSlotId slot)
        {
            Debug.Log("[EmberSave] slot-save start " + slot);
            try
            {
                SaveInternal(slot);
                Debug.Log("[EmberSave] slot-save ok " + slot);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[EmberSave] slot-save failed: " + ex);
                ShowStatus("Save failed.");
            }
        }

        // Nobody asked for an autosave, so it may not hold up the game. Only the copy of the world is taken at once, a few
        // milliseconds. To write a large world down and to prove that it opens takes half a second, beside the game.
        private static System.Threading.Tasks.Task _autosave;

        public void SaveAuto()
        {
            Debug.Log("[EmberSave] slot-save start " + SaveSlotId.Auto);
            try { _autosave = System.Threading.Tasks.Task.Run(TakeDown(SaveSlotId.Auto)); }
            catch (System.Exception ex) { SayAutosaveFailed(ex); }
        }

        /// <summary>Waits for the autosave that is still being written and says how it went. Whoever asks for the
        /// folder of the saves comes through here (<see cref="SaveRoot"/>), so nobody reads or writes beside it.</summary>
        private static void FinishAutosave()
        {
            var autosave = _autosave;
            if (autosave == null) return;
            _autosave = null;
            try
            {
                autosave.GetAwaiter().GetResult();
                Debug.Log("[EmberSave] slot-save ok " + SaveSlotId.Auto);
                ShowStatus("Saved.");
            }
            catch (System.Exception ex) { SayAutosaveFailed(ex); }
        }

        private static void SayAutosaveFailed(System.Exception ex)
        {
            Debug.LogError("[EmberSave] slot-save failed: " + ex);
            ShowStatus("Save failed.");
        }

        private void OnApplicationQuit() => FinishAutosave();

        public void DeleteSlot(SaveSlotId slot)
        {
            Debug.Log("[EmberSave] slot-delete start " + slot);
            try
            {
                bool existed = Repo.Delete(slot);
                ShowStatus(existed ? "Save slot deleted." : "Save slot empty.");
                Debug.Log("[EmberSave] slot-delete ok " + slot);
            }
            catch (System.Exception ex)
            {
                Debug.LogError("[EmberSave] slot-delete failed: " + ex);
                ShowStatus("Delete failed.");
            }
        }

        public static bool TryAutosaveActiveScene()
        {
            try
            {
                var svc = UnityEngine.Object.FindFirstObjectByType<EmberSaveService>(FindObjectsInactive.Include);
                if (svc == null) return false;
                svc.SaveAuto();
                return true;
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[EmberSave] autosave skipped: " + ex.Message);
                return false;
            }
        }

        private void SaveInternal(SaveSlotId slot)
        {
            TakeDown(slot)();
            ShowStatus("Saved.");
        }

        /// <summary>Takes down the game as it is now. What is returned writes the file, on any thread, while the game goes on.</summary>
        private static Action TakeDown(SaveSlotId slot)
        {
            var player = GameObject.Find("PlayerRig");
            if (player == null) throw new InvalidOperationException("no player to save in this scene");

            var adapter = EmberCrpg.Presentation.Ember.Adapters.EmberDomainAdapterLocator.Current;
            var game = adapter as EmberCrpg.Presentation.Ember.Adapters.DomainSimulationAdapter;
            var data = new SaveData
            {
                sceneName = SceneManager.GetActiveScene().name,
                // While the road is walked behind its page, this scene is the one the party has left.
                playerPosition = game is { World: { OpenLand: not null, Journey: { Status: not EmberCrpg.Domain.Overland.JourneyStatus.Halted } } }
                    ? Vector3.zero : player.transform.position,
                playerYaw = player.transform.eulerAngles.y,
                tickIndex = adapter?.TickIndex ?? 0,
            };
            if (!IsKnownBuildScene(data.sceneName)) throw new InvalidOperationException("this scene could not be opened again");

            // Codex audit Batch 2 / Finding 3: bundle the full deterministic
            // simulation state so F9 / Continue restores more than the player
            // rig transform.
            Func<string> world = game != null ? game.CaptureState() : () => adapter?.ExportStateJson();
            string caption = game?.SaveCaption;
            var repo = Repo;
            return () =>
            {
                data.domainStateJson = world() ?? string.Empty;
                // FRP-20 step 2: an export failure aborts the save. Writing a world-less file here
                // would replace the player's only good save with one that cannot restore the world.
                if (adapter != null && data.domainStateJson.Length == 0) throw new InvalidOperationException("world export was empty");
                // A failed write throws to the caller, which keeps the previous file and reports it.
                repo.Save(slot, SaveEnvelopeCodec.Encode(data), BuildMetadata(slot, data, data.domainStateJson, caption),
                    json => SaveEnvelopeCodec.TryDecode(json, out var back, out _) && HasReadableWorld(back));
            };
        }

        private static bool _autosaveOnArrival;

        /// <summary>FRP-20 step 5: travel saves after the destination has placed the player, never from
        /// the departure scene (whose coordinates mean nothing there). Uses Auto, not the player's Quick slot.</summary>
        public static void RequestArrivalAutosave() => _autosaveOnArrival = true;

        private static SaveData _restoredBeforeRealization;

        // Continue must expose the saved town/delve, residents and tick to the
        // scene director before it builds geometry. The rig only exists after
        // realization, so defer its transform to Start as before.
        internal static bool RestorePendingWorld()
        {
            if (_pendingLoad == null || _pendingLoad.sceneName != SceneManager.GetActiveScene().name)
                return false;
            if (_restoredBeforeRealization == _pendingLoad) return true;
            if (ApplyDomainRestore(_pendingLoad) != DomainRestoreResult.Restored) return false;
            _restoredBeforeRealization = _pendingLoad;
            return true;
        }

        private void Start()
        {
            if (_autosaveOnArrival)
            {
                _autosaveOnArrival = false;
                if (_pendingLoad == null) SaveAuto();
            }
            if (_pendingLoad != null && _pendingLoad.sceneName == SceneManager.GetActiveScene().name)
            {
                RestorePosition(_pendingLoad);
                var domainResult = _restoredBeforeRealization == _pendingLoad
                    ? DomainRestoreResult.Restored : ApplyDomainRestore(_pendingLoad);
                _restoredBeforeRealization = null;
                _pendingLoad = null;
                EmberCrpg.Presentation.Ember.WorldDirector.RuntimeAutosaveView.Restart();
                // Codex audit (third pass A-P2): NoAdapter used to fall through
                // to "Loaded." even though a non-empty domainStateJson payload
                // was silently dropped. Treat both Failed AND NoAdapter as
                // partial loads when the save carried a payload — only the
                // empty/absent payload path is a full success.
                if (domainResult == DomainRestoreResult.Failed)
                    ShowStatus("Load partial: domain restore failed.");
                else if (domainResult == DomainRestoreResult.NoAdapter)
                    ShowStatus("Load partial: domain restore unavailable.");
                else
                    ShowStatus("Loaded.");
            }
        }

        private static SaveSlotMetadata BuildMetadata(SaveSlotId slot, SaveData data, string domainJson, string caption = null)
        {
            return new SaveSlotMetadata
            {
                metadataVersion = 1,
                envelopeVersion = SaveEnvelope.CurrentVersion,
                schemaVersion = ExtractInt(domainJson, "\"schemaVersion\""),
                slotKind = slot.Kind.ToString(),
                slotIndex = slot.Kind == SaveSlotKind.Manual ? slot.Index : 0,
                label = caption ?? SaveSlotLabelFormatter.Title(slot),
                sceneName = data?.sceneName ?? string.Empty,
                playtimeMinutes = ExtractLong(domainJson, "\"totalMinutes\""),
                savedAtUtcIso = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                thumbnailPath = string.Empty,
            };
        }

        private static int ExtractInt(string json, string marker)
        {
            long value = ExtractLong(json, marker);
            return value < int.MinValue || value > int.MaxValue ? 0 : (int)value;
        }

        private static long ExtractLong(string json, string marker)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(marker)) return 0L;
            int start = json.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0) return 0L;
            int colon = json.IndexOf(':', start + marker.Length);
            if (colon < 0) return 0L;
            int cursor = colon + 1;
            while (cursor < json.Length && char.IsWhiteSpace(json[cursor])) cursor++;
            int end = cursor;
            while (end < json.Length && (char.IsDigit(json[end]) || json[end] == '-')) end++;
            return long.TryParse(json.Substring(cursor, end - cursor), out var parsed) ? parsed : 0L;
        }

        private static void ShowStatus(string msg) => EmberCrpg.Presentation.Ember.UI.InGame.HudNotice.Show(msg);
    }
}
