using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace EmberCrpg.Editor.Ember.Forge
{
    /// <summary>cudnn64_9.dll looks for its other halves along PATH. A player keeps them all in one folder; the Editor
    /// ended at the first real picture without this ("Cannot load symbol cudnnCreate").</summary>
    internal static class CudaLibrariesOnPath
    {
        [InitializeOnLoadMethod]
        private static void Add()
        {
            string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "Plugins/x86_64/cuda"));
            string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            if (Directory.Exists(folder) && !path.Contains(folder)) Environment.SetEnvironmentVariable("PATH", folder + ";" + path);
        }
    }
}
