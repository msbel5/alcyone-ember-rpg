using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Sprites;
using EmberCrpg.Simulation.Diagnostics;
using EmberCrpg.Simulation.Forge;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Forge
{
    // Sketches of the library need a new painting, and its finished pictures get one where the good painter is at home. The
    // local queue cuts out a single full body. A portrait, a placeholder, or a remote provider cannot enter this path.
    internal static class LocalFigureSprites
    {
        private sealed class Entry
        {
            public Sprite Picture;
            public bool Busy;
            public int? Generation;
        }

        private static readonly Dictionary<string, Entry> Pictures = new();

        internal static int Revision { get; private set; }

        /// <summary>Whether SDXL Turbo paints people here on the graphics card. They look better than those of the library.</summary>
        internal static bool HasFinePainter => ForgeLocator.AssetForge is SingleFigureRefiningAssetForge && IsFine();

        /// <summary>Set by whoever starts the models of this computer.</summary>
        internal static Func<bool> IsFine { get; set; } = () => false;

        /// <summary>It was tried with the models of today, and nobody came of it.</summary>
        internal static bool GaveUp(string name) =>
            !string.IsNullOrEmpty(name) && Pictures.TryGetValue(name, out var entry) && !entry.Busy && entry.Picture == null && entry.Generation == FigureForge.Generation;

        internal static bool Pending(string name) =>
            !string.IsNullOrEmpty(name) && Pictures.TryGetValue(name, out var entry) && entry.Busy;

        internal static Sprite Look(string name, bool commission, string folder = null)
        {
            if (string.IsNullOrEmpty(name)) return null;
            // Even the lightweight view can use a previous painting. A disk miss must not use
            // up the one commission allowed when a nearby figure later needs its body.
            bool first = !Pictures.TryGetValue(name, out var entry);
            if (first) Pictures.Add(name, entry = new Entry());
            if (entry.Picture != null || entry.Busy) return entry.Picture;
            var painter = commission ? ForgeLocator.AssetForge as SingleFigureRefiningAssetForge : null;
            if (!first && (painter == null || entry.Generation == FigureForge.Generation)) return null;

            entry.Busy = true;
            if (painter != null) entry.Generation = FigureForge.Generation;
            _ = Paint(name, entry, painter, folder, first, Application.exitCancellationToken);
            return entry.Picture;
        }

        private const string Painted = "npc_local_";

        /// <summary>Whether this picture was painted here, and is not the one of the library with another pose.</summary>
        internal static bool IsPainted(UnityEngine.Object picture) => picture != null && picture.name.StartsWith(Painted, StringComparison.Ordinal);

        /// <summary>The head of that painting as it was painted larger, row by row from below. Null without one.</summary>
        internal static byte[] FaceOf(Texture2D painting) => painting != null && Faces.TryGetValue(painting, out var face) ? face : null;

        private static readonly Dictionary<Texture2D, byte[]> Faces = new();

        private static AssetGenerationRequest FigureRequest(string name)
        {
            var (person, clothes) = FigureLooks.Of(name);
            // Where nobody names legs and boots the painter ends at the knees. The text model reads 77 pieces of words and not one more.
            bool longCloth = clothes.Contains("robe") || clothes.Contains("gown") || clothes.Contains("dress");
            string words = $"full-body oil painting from head to boots of one {person}, wearing {clothes}{(longCloth ? "" : ", wool trousers")} and laced leather boots, standing straight facing the viewer, "
                + $"arms relaxed at the sides, open empty hands{(longCloth ? ", hem above the boots" : "")}, soft even light, plain pale grey background, dark fantasy";
            var shape = ImageGenKindTemplate.For(AssetKind.NpcBillboard);
            return new AssetGenerationRequest(Painted + name, AssetSubjectKind.Npc, WorldStyle.DarkFantasyGrim, WorldGenre.Survival, "", PromptHash.Sha256(words), shape.Width, shape.Height,
                Convert.ToUInt32(PromptHash.Sha256(name).Substring(0, 8), 16), words,
                "portrait, close-up, text, watermark, frame, border, blurry, deformed, extra limbs, multiple people, cropped, side view, back view, holding, weapon, staff, cane, train, flowing cloth, wind, hands on hips, black shadows, scenery, landscape", steps: 4);
        }

        private static async Task Paint(string name, Entry entry, SingleFigureRefiningAssetForge painter,
            string folder, bool checkDisk, CancellationToken end)
        {
            try
            {
                var request = FigureRequest(name);
                // Keep approved cut-outs separate from older unmasked image results.
                var cache = new AssetForgeCache(System.IO.Path.Combine(folder ?? Application.persistentDataPath, "local-figures"));
                bool stored = checkDisk && await Task.Run(() => cache.TryRead(request, out _), end);
                end.ThrowIfCancellationRequested();
                if (!stored)
                {
                    if (painter == null) return;
                    if (!painter.IsAvailable() || !painter.CanCutOut)
                    {
                        EmberLog.For("Figures").Info($"keeping sketch figure:{name} reason:local painter or cut-out model missing");
                        return;
                    }
                    var result = await painter.GenerateAsync(request, end);
                    end.ThrowIfCancellationRequested();
                    if (!result.Success || result.IsPlaceholder || result.RequestId != request.RequestId)
                    {
                        EmberLog.For("Figures").Info($"keeping sketch figure:{name} reason:painting rejected");
                        return;
                    }
                    await Task.Run(async () =>
                    {
                        var (figure, large) = await FigureFace.Finish(painter, request, result, end).ConfigureAwait(false);
                        if (large != null) cache.WriteBeside(request, "face", large);
                        cache.Write(request, figure);
                    }, end);
                }
                end.ThrowIfCancellationRequested();
                byte[] face = await Task.Run(() => FromBelow(cache.ReadBeside(request, "face")), end);
                entry.Picture = GeneratedCoreSpriteLoader.LoadSprite(cache.PathFor(request), request.RequestId, true);
                if (entry.Picture != null)
                {
                    if (face != null) Faces[entry.Picture.texture] = face;
                    Revision++;
                    EmberLog.For("Figures").Info($"local sprite figure:{name} cached:{stored} face:{face != null}");
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                EmberLog.For("Figures").Info($"keeping sketch figure:{name} reason:{e.GetBaseException().GetType().Name}");
            }
            finally { entry.Busy = false; }
        }

        private static byte[] FromBelow(byte[] png)
        {
            if (png == null) return null;
            var frame = new OnnxPngSpriteImageCodec().Decode(png);
            if (frame.Width != FigureFace.Side || frame.Height != FigureFace.Side) return null;
            var rows = new byte[frame.Rgba.Length];
            int row = frame.Width * 4;
            for (int y = 0; y < frame.Height; y++) Buffer.BlockCopy(frame.Rgba, y * row, rows, (frame.Height - 1 - y) * row, row);
            return rows;
        }
    }
}
