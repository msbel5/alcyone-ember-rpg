using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Infrastructure.AiDm;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.Diagnostics;
using EmberCrpg.Simulation.Forge;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// Fur for the coats, painted by the picture model of this computer. One swatch for each dye, asked for once, painted
    /// while the game rests, checked and kept on disk with every other picture. Without it an animal wears its plain coat.
    /// </summary>
    internal static class RuntimePelt
    {
        private static readonly string[] Dyes = { "dark brown", "black", "cream white", "ash grey", "reddish brown", "pale beige" }; // as BeastSculptor.Dyes
        private static readonly Dictionary<string, Task<Color[]>> Known = new Dictionary<string, Task<Color[]>>();

        /// <summary>The same six swatches do for everybody who has hair: the pattern is laid on, not the colour. Null for whoever has none.</summary>
        public static Task<Color[]> For(string kind, int coat) => kind == "spider" || kind == "ghost" ? null
            : Of("goat", coat != 0 ? coat : kind == "wolf" ? 3 : kind == "deer" ? 4 : 0);

        /// <summary>Null when there is none, now or in this session. Whoever asks later may be luckier.</summary>
        public static Task<Color[]> Of(string kind, int coat)
        {
            var request = Request(kind, coat);
            if (Known.TryGetValue(request.RequestId, out var known) && !(known.IsCompleted && known.Result == null)) return known;
            return Known[request.RequestId] = Fetch(request);
        }

        internal static AssetGenerationRequest Request(string kind, int coat)
        {
            int dye = coat % Dyes.Length;
            string prompt = $"extreme close-up of short coarse {Dyes[dye]} {kind} fur, only hair, fills the whole picture from edge to edge, seen straight from above, even flat light, seamless material texture";
            // Not npc_ or creature_: those are cut out as a single figure, and this is no figure.
            return new AssetGenerationRequest(string.Format(CultureInfo.InvariantCulture, "skin_{0}_{1}", kind, dye), AssetSubjectKind.Region, WorldStyle.HighFantasy, WorldGenre.MonsterHunt, string.Empty,
                PromptHash.Sha256(prompt), 512, 512, (uint)(7919 * (dye + 1)), prompt, "animal, face, eyes, head, legs, background, landscape, text, frame");
        }

        private static async Task<Color[]> Fetch(AssetGenerationRequest request)
        {
            try
            {
                var cache = new AssetForgeCache(Application.persistentDataPath);
                AssetGenerationResult made = null;
                if (!await Task.Run(() => cache.TryRead(request, out made)))
                {
                    // Nobody is asked to pay for the hair of a goat, and what is damaged is not painted over.
                    if (made != null || !(ForgeLocator.AssetForge is { } forge) || forge is OpenRouterSession || !forge.IsAvailable()) return null;
                    using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(30)); // it waits for as long as somebody plays
                    made = await forge.GenerateAsync(request, limit.Token);
                    if (!made.Success || made.IsPlaceholder || made.ImageBytes.Length == 0) return Without(request, "not painted");
                    await Task.Run(() => cache.Write(request, made));
                    EmberLog.For("Beasts").Info($"pelt painted id:{request.RequestId} by:{made.Source}");
                }
                var picture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                bool reads = picture.LoadImage(made.ImageBytes) && picture.width == picture.height;
                var dots = reads ? picture.GetPixels32() : null;
                int size = picture.width;
                UnityEngine.Object.Destroy(picture);
                return dots == null ? Without(request, "unreadable") : await Task.Run(() => BeastSculptor.Comb(dots, size)) ?? Without(request, "shows something else than fur");
            }
            catch (Exception e) when (e is OperationCanceledException || e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is InvalidOperationException)
            {
                return Without(request, e.GetType().Name);
            }
        }

        private static Color[] Without(AssetGenerationRequest request, string why)
        {
            EmberLog.For("Beasts").Info($"pelt refused id:{request.RequestId} because:{why}");
            return null;
        }
    }
}
