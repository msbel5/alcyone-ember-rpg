using System;
using System.Collections.Generic;
using System.Linq;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>How far a local model has really come. A file on disk is not yet a model that works.</summary>
    public enum ModelStage { NotInstalled = 0, Installed = 1, Started = 2, Working = 3, Failed = 4, Waiting = 5 }

    /// <summary>
    /// The local models, each found on its own. One that is missing, half copied or switched off never takes
    /// another channel with it.
    /// </summary>
    public static class ModelPacks
    {
        public const string Text = "qwen2.5-1.5b-instruct-q4_k_m.gguf";
        public const string SdxlTurbo = "sdxl-turbo/";
        public const string Sd15 = "sd-1.5/";
        /// <summary>TripoSR, taken apart for this game: a body in the round out of one picture.</summary>
        public const string Figures = "triposr/";

        public const string NoPicturesSwitch = "--ember-forge-off";
        public const string NoTextSwitch = "--ember-text-off";

        public static IReadOnlyList<ModelEntry> Files(IEnumerable<ModelEntry> manifest, string pack)
        {
            return manifest.Where(e => e.Path.StartsWith(pack, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        public static bool IsComplete(IReadOnlyList<ModelEntry> files, string root)
        {
            return files.Count > 0 && ModelManifest.Unfinished(files, root).Count == 0;
        }

        /// <summary>
        /// The folder a model is read from: the player's own copy, else what came with the game, else null. Half a
        /// copy is no copy. A game without a list of files has nothing to compare with and takes what it finds.
        /// </summary>
        public static string RootOf(IReadOnlyList<ModelEntry> files, string installed, string bundled)
        {
            if (IsComplete(files, installed)) return installed;
            return files.Count == 0 || IsComplete(files, bundled) ? bundled : null;
        }

        /// <summary>What still has to be fetched, in bytes.</summary>
        public static long MissingBytes(IReadOnlyList<ModelEntry> files, string root)
        {
            return ModelManifest.Unfinished(files, root).Sum(e => e.Size);
        }

        public static (bool Text, bool Pictures) SwitchedOff(IEnumerable<string> arguments)
        {
            var given = arguments.ToList();
            return (given.Contains(NoTextSwitch), given.Contains(NoPicturesSwitch));
        }
    }
}
