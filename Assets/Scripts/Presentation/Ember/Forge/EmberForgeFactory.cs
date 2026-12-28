using System.Collections.Generic;
using System.IO;
using UnityEngine;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Simulation.Forge;

namespace EmberCrpg.Presentation.Ember.Forge
{
    /// <summary>
    /// EMB-041: the one place that decides which local picture models exist and in which order they are tried:
    /// SDXL-Turbo, then SD1.5, on an NVIDIA card when the CUDA files came with the game, then SD1.5 on the processor.
    /// Building opens no model. See <see cref="LocalPictureForge"/> for how the choice is made.
    /// </summary>
    public static class EmberForgeFactory
    {
        internal static bool UseCuda => !System.Array.Exists(System.Environment.GetCommandLineArgs(),
            arg => arg == "--ember-pictures-cpu") && HasCudaRuntimeArtifacts();

        public static LocalPictureForge BuildForge(string sdxlRoot, string sd15Root)
        {
            var room = new PictureRoom(new UnityResourceProbe());
            var models = new List<(string, IAssetForge)>();
            if (UseCuda)
            {
                AddCudaProviderDirectoryToPath();
                models.Add(("SDXL Turbo on the graphics card", BuildSdxlForge(sdxlRoot, OnnxExecutionProviderPreference.PreferCuda, room)));
                models.Add(("Stable Diffusion 1.5 on the graphics card", BuildSd15Forge(sd15Root, OnnxExecutionProviderPreference.PreferCuda, room)));
            }
            models.Add(("Stable Diffusion 1.5 on the processor", BuildSd15Forge(sd15Root)));
            return new LocalPictureForge(models, room);
        }

        public static OnnxAssetForge BuildSdxlForge(string modelRoot, OnnxExecutionProviderPreference providerPreference, PictureRoom room = null)
        {
            var modelDir = Path.Combine(modelRoot, "sdxl-turbo");
            var paths = new[]
            {
                Path.Combine(modelDir, "text_encoder", "model.onnx"),
                Path.Combine(modelDir, "text_encoder_2", "model.onnx"),
                Path.Combine(modelDir, "unet", "model.onnx"),
                Path.Combine(modelDir, "vae_decoder", "model.onnx"),
                Path.Combine(modelDir, "tokenizer", "vocab.json"),
                Path.Combine(modelDir, "tokenizer", "merges.txt"),
                Path.Combine(modelDir, "tokenizer", "tokenizer_config.json"),
            };

            return new OnnxAssetForge(paths, OnnxDiffusionFlavor.SdxlTurbo, providerPreference, room);
        }

        public static OnnxAssetForge BuildSd15Forge(string modelRoot,
            OnnxExecutionProviderPreference providerPreference = OnnxExecutionProviderPreference.CpuOnly, PictureRoom room = null)
        {
            var modelDir = Path.Combine(modelRoot, "sd-1.5");
            var paths = new[]
            {
                Path.Combine(modelDir, "text_encoder", "model.onnx"),
                Path.Combine(modelDir, "unet", "model.onnx"),
                Path.Combine(modelDir, "vae_decoder", "model.onnx"),
                Path.Combine(modelDir, "tokenizer", "vocab.json"),
                Path.Combine(modelDir, "tokenizer", "merges.txt"),
                Path.Combine(modelDir, "tokenizer", "tokenizer_config.json"),
            };

            return new OnnxAssetForge(paths, OnnxDiffusionFlavor.Sd15Lcm, providerPreference, room);
        }

        public static bool HasCudaRuntimeArtifacts()
        {
            var basePath = FindCudaProviderDirectory();
            if (string.IsNullOrEmpty(basePath)) return false;
            return File.Exists(Path.Combine(basePath, "onnxruntime.dll"))
                && File.Exists(Path.Combine(basePath, "onnxruntime_providers_cuda.dll"))
                && File.Exists(Path.Combine(basePath, "onnxruntime_providers_shared.dll"));
        }

        public static void AddCudaProviderDirectoryToPath()
        {
            var basePath = FindCudaProviderDirectory();
            if (string.IsNullOrEmpty(basePath)) return;
            var current = System.Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            if (current.IndexOf(basePath, System.StringComparison.OrdinalIgnoreCase) >= 0) return;
            System.Environment.SetEnvironmentVariable("PATH", basePath + Path.PathSeparator + current);
        }

        private static string FindCudaProviderDirectory()
        {
            var candidates = new[]
            {
                Path.Combine(Application.dataPath, "Plugins", "x86_64", "cuda"),
                Path.Combine(Application.dataPath, "Plugins", "x86_64"),
                Path.Combine(Application.dataPath, "Plugins"),
            };

            for (int i = 0; i < candidates.Length; i++)
            {
                var path = candidates[i];
                if (File.Exists(Path.Combine(path, "onnxruntime.dll"))
                    && File.Exists(Path.Combine(path, "onnxruntime_providers_cuda.dll"))
                    && File.Exists(Path.Combine(path, "onnxruntime_providers_shared.dll")))
                    return path;
            }

            return string.Empty;
        }
    }
}
