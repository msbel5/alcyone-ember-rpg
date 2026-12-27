using System;
using System.Collections.Generic;
using EmberCrpg.Data.Save;
using EmberCrpg.Presentation.Ember.UI;

namespace EmberCrpg.Presentation.Ember.Save
{
    public sealed partial class EmberSaveService
    {
        public int ManualSlotCap => Repo.ManualCapDefault;

        public IReadOnlyList<SaveSlotMetadata> ListSlots()
        {
            return Repo.ListAll(ManualSlotCap);
        }

        public SaveLoadActionResult SaveFromUi(SaveSlotId slot)
        {
            try
            {
                SaveInternal(slot);
                return new SaveLoadActionResult(true, "Saved " + SaveSlotLabelFormatter.Title(slot) + ".");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError("[EmberSave] ui-save failed: " + ex);
                ShowStatus("Save failed.");
                return new SaveLoadActionResult(false, "Save failed.");
            }
        }

        /// <summary>For good. In the menu there is no service in the scene, so it asks for none.</summary>
        public static SaveLoadActionResult DeleteFromUi(SaveSlotId slot)
        {
            try
            {
                bool existed = Repo.Delete(slot);
                UnityEngine.Debug.Log($"[EmberSave] slot-delete {slot.Kind} result={(existed ? "done" : "empty")}");
                return new SaveLoadActionResult(existed, existed ? "Deleted " + SaveSlotLabelFormatter.Title(slot) + "." : "There was no save in it.");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError("[EmberSave] slot-delete failed: " + ex.GetType().Name);
                return new SaveLoadActionResult(false, "It could not be deleted. The save is still there.");
            }
        }

        public SaveLoadActionResult LoadFromUi(SaveSlotId slot)
        {
            try
            {
                if (!Repo.TryLoadPayload(slot, AuditIsLoadableSaveJson, out var json))
                {
                    ShowStatus("No save found.");
                    return new SaveLoadActionResult(false, "No save found.");
                }

                if (!LoadJson(json, slot))
                    return new SaveLoadActionResult(false, "This save cannot be read. Your current game was kept.");
                return new SaveLoadActionResult(true, "Loaded " + SaveSlotLabelFormatter.Title(slot) + ".");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError("[EmberSave] ui-load failed: " + ex);
                ShowStatus("Load failed.");
                return new SaveLoadActionResult(false, "Load failed.");
            }
        }

        public SaveLoadActionResult LoadLatestFromUi()
        {
            try
            {
                if (!TryResolveLatestSave(out var data))
                {
                    ShowStatus("No save found.");
                    return new SaveLoadActionResult(false, "No save found.");
                }

                if (!LoadJson(SaveEnvelopeCodec.Encode(data), null))
                    return new SaveLoadActionResult(false, "This save cannot be read. Your current game was kept.");
                return new SaveLoadActionResult(true, "Loaded last save.");
            }
            catch (Exception ex)
            {
                UnityEngine.Debug.LogError("[EmberSave] ui-load-latest failed: " + ex);
                ShowStatus("Load failed.");
                return new SaveLoadActionResult(false, "Load failed.");
            }
        }
    }
}
