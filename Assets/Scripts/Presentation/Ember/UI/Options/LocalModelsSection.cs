using System.Collections;
using System.Linq;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Runtime;
using EmberCrpg.Simulation.Forge;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EmberCrpg.Presentation.Ember.UI.Options
{
    /// <summary>Who answers and who draws right now, how far each model on this computer really came, and installing one.</summary>
    [UnityEngine.Scripting.Preserve]
    public sealed class LocalModelsSection : IOptionsSection
    {
        private static readonly (string Pack, string Title)[] Packs =
        {
            (ModelPacks.Text, "Qwen 2.5 1.5B: what people and the Dungeon Master say"),
            (ModelPacks.SdxlTurbo, "SDXL Turbo: portraits, needs an NVIDIA card with 8 GB"),
            (ModelPacks.Sd15, "Stable Diffusion 1.5: portraits without that card, slow"),
            (ModelPacks.Figures, "TripoSR: people in the round, made out of their pictures"),
        };

        public string Title => "Local models";
        public int Order => 24;

        public void Build(Transform mount)
        {
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            var models = Object.FindFirstObjectByType<ForgeBootstrap>();
            OptionsWidgets.Label(mount, "Models on this computer", new Vector2(24f, -16f), 640f, EmberPalette.Gold, 24f);
            OptionsWidgets.Label(mount, "They need no network. Nothing is downloaded before you press Install.",
                new Vector2(24f, -52f), 900f, EmberPalette.ParchmentDim, 15f);
            var text = OptionsWidgets.Label(mount, "", new Vector2(24f, -96f), 900f, EmberPalette.Parchment);
            var pictures = OptionsWidgets.Label(mount, "", new Vector2(24f, -128f), 900f, EmberPalette.Parchment);
            var sources = OptionsWidgets.Label(mount, "", new Vector2(24f, -160f), 900f, EmberPalette.ParchmentDim, 15f);
            var rows = Packs.Select((pack, i) => new Row(mount, models, pack.Pack, pack.Title, -216f - 84f * i)).ToList();
            var message = OptionsWidgets.Label(mount, "", new Vector2(24f, -564f), 900f, EmberPalette.Gold, 16f);

            void Refresh()
            {
                text.text = "Text: " + models.DescribeText();
                pictures.text = "Pictures: " + models.DescribePictures();
                sources.text = "Last line: " + ForgeLocator.TextSource + ".   Last picture: " + ForgeLocator.PictureSource + ".";
                foreach (var row in rows) row.Refresh();
                message.text = models.Installer.Message;
            }

            IEnumerator KeepCurrent()
            {
                while (true)
                {
                    Refresh();
                    yield return new WaitForSecondsRealtime(.25f);
                }
            }
            text.StartCoroutine(KeepCurrent()); // ends with the tab
        }

        private sealed class Row
        {
            private readonly ForgeBootstrap _models;
            private readonly string _pack;
            private readonly TextMeshProUGUI _state;
            private readonly TextMeshProUGUI _caption;

            public Row(Transform mount, ForgeBootstrap models, string pack, string title, float y)
            {
                _models = models;
                _pack = pack;
                OptionsWidgets.Label(mount, title, new Vector2(24f, y), 640f, EmberPalette.Parchment);
                _state = OptionsWidgets.Label(mount, "", new Vector2(24f, y - 30f), 640f, EmberPalette.ParchmentDim, 15f);
                _caption = OptionsWidgets.Button(mount, "Install", new Vector2(680f, y - 12f), 250f, Press);
            }

            private bool Here(out string root)
            {
                root = ModelPacks.RootOf(ModelPacks.Files(_models.Manifest, _pack), _models.InstalledRoot, _models.BundledRoot);
                return root != null;
            }

            public void Refresh()
            {
                var installer = _models.Installer;
                var files = ModelPacks.Files(_models.Manifest, _pack);
                bool offered = files.Count > 0 && files.All(file => file.Url.Length > 0);
                bool here = Here(out var root);
                string all = ModelBootstrap.Size(files.Sum(file => file.Size));
                string licence = files.Count > 0 && files[0].License.Length > 0 ? " Licence: " + files[0].License + "." : "";
                _state.text = here
                    ? all + (root == _models.InstalledRoot ? ", installed by you" : ", came with the game")
                        + (installer.IsChecked(_pack) ? ", files checked." : ", files not checked yet.") + licence
                    : ModelBootstrap.Size(ModelPacks.MissingBytes(files, _models.InstalledRoot)) + " needed, "
                        + ModelBootstrap.Size(ModelBootstrap.FreeBytes(_models.InstalledRoot)) + " free on this disk." + licence;
                _caption.text = installer.Pack == _pack ? "Cancel" : here ? "Check the files" : offered ? "Install" : "Not offered for download";
                _caption.GetComponentInParent<Button>().interactable = installer.Busy ? installer.Pack == _pack : here || offered;
            }

            private async void Press()
            {
                var installer = _models.Installer;
                var files = ModelPacks.Files(_models.Manifest, _pack);
                if (installer.Busy) installer.Cancel();
                else if (Here(out var root)) await installer.Check(_pack, files, root);
                else if (await installer.Install(_pack, files, _models.InstalledRoot)) _models.UseLocalModels();
            }
        }
    }
}
