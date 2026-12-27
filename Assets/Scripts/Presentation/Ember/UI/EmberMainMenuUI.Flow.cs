// REF-e (LEFT-020): menu flow (New Game / Continue / Load / Quit + scene transition) split out of EmberMainMenuUI.cs (partial, zero behaviour change).
using System.Threading.Tasks;
using EmberCrpg.Domain.Configuration;
using EmberCrpg.Presentation.Ember.Loading;
using EmberCrpg.Presentation.Ember.Runtime;
using EmberCrpg.Presentation.Ember.Save;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.UI.InGame.Screens;
using EmberCrpg.Ui.Foundation;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace EmberCrpg.Presentation.Ember.UI
{
    public sealed partial class EmberMainMenuUI
    {
        public void NewGame() => StartAdventure(true);

        private bool _starting;
        private void StartAdventure(bool compact)
        {
            if (_starting) return;
            _starting = true;
            EmberWorldGenIntent.ShortAdventureSelected = compact;
            _ = NewGameAsync();
        }

        private async Task NewGameAsync()
        {
            await RunScenarioAssetTopUpAsync();
            LoadingScreen.Dismiss();
            await Task.Delay(EmberRuntimeOptionsProvider.Current.Menu.PreSceneDelayMs);
            var sceneName = string.IsNullOrWhiteSpace(_firstSceneName)
                ? EmberRuntimeOptionsProvider.Current.Menu.FirstSceneDefault
                : _firstSceneName;
            SceneManager.LoadScene(sceneName);
        }

        public void LoadGame()
        {
            var state = EmberSaveService.ReadSlotsForMenu();
            var root = (UiSurfaceLocator.Current as EmberCrpg.Ui.Backends.UiToolkit.UiToolkitSurface)?.Root;
            // A save only in the pre-slot store has no row to list; Resume still finds it.
            if (state.Slots.Count == 0 || root == null)
            {
                Continue();
                return;
            }
            if (_loadStage != null) return;
            IgSaveLoadData.Current = InGameUiController.BuildSaveLoadData(state, "Choose a save to load.");
            _loadStage = new InGameStage(root).Canvas;
            _loadView = new SaveLoadView(_loadStage, CloseLoadList, null, LoadSlot, slot => ShowSaves(EmberSaveService.DeleteFromUi(slot).Message), "Load");
        }

        private UnityEngine.UIElements.VisualElement _loadStage;
        private SaveLoadView _loadView;

        private void CloseLoadList()
        {
            _loadStage?.RemoveFromHierarchy();
            _loadStage = null;
            _loadView = null;
        }

        private void LoadSlot(EmberCrpg.Data.Save.SaveSlotId slot)
        {
            if (EmberSaveService.TryResolveSlot(slot, out var data))
            {
                CloseLoadList();
                OpenSave(data);
                return;
            }
            ShowSaves("That save could not be read. Choose another one.");
        }

        private void ShowSaves(string status)
        {
            IgSaveLoadData.Current = InGameUiController.BuildSaveLoadData(EmberSaveService.ReadSlotsForMenu(), status);
            _loadView?.Refresh();
        }

        private static void OpenSave(SaveData data)
        {
            EmberSaveService.PreparePendingLoad(data);
            LoadingScreen.ShowForContext(new LoadingScreenContext(data.sceneName, data.sceneName, "area_transition"));
            SceneManager.LoadScene(data.sceneName);
        }

        public void Continue()
        {
            // BD-14 (EMB3-019): resolve the save through EmberSaveService so the menu uses the SAME
            // store precedence as the in-game quick-load (durable file slot first, legacy PlayerPrefs
            // blob only as a fallback INSIDE the service). Previously this read PlayerPrefs("ember.save.v1")
            // directly, which skipped the file slot and let the menu and in-game load diverge.
            bool hadSave = EmberSaveService.AnySaveExists();
            if (EmberSaveService.TryResolveLatestSave(out var data))
            {
                OpenSave(data);
                return;
            }
            // FRP-02 step 4: never turn a missing or broken save into a silent new game.
            _titlePanel?.SetText("status", hadSave
                ? "Your save could not be read. Its file was kept. Choose New Game to begin again."
                : "No saved game yet. Choose New Game to begin.");
        }

        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private static void EnsureEventSystemExists()
        {
            _ = EmberEventSystemPolicy.EnsureInputSystemEventSystem();
        }

        private static void UnlockCursor()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

    }
}
