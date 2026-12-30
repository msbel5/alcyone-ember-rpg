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
    // Only library sketches with no model provenance need a new painting. The local queue cuts
    // out a single full body. A portrait, a placeholder, or a remote provider cannot enter this path.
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

        private static AssetGenerationRequest RequestFor(string name) => FigureRequest(name, legacy: false);

        private static AssetGenerationRequest FigureRequest(string name, bool legacy)
        {
            var (person, clothes) = FigureLooks.Of(name);
            string description = legacy
                ? $"one {person} wearing {clothes}, standing alone, head to boots, both feet visible, hands apart, oil painting"
                : $"one {person}, facing forward, clear eyes, softly lit face, wearing {clothes}, standing alone, head to boots, both feet visible, hands apart, detailed oil painting";
            return PromptComposers.Of("npc_local_" + name, AssetKind.NpcBillboard, description,
                WorldStyle.DarkFantasyGrim, WorldGenre.Survival, "", Convert.ToUInt32(PromptHash.Sha256(name).Substring(0, 8), 16),
                PromptComposers.BaseNegative + ", cropped, multiple people, extra limbs, side view, back view");
        }

        private static async Task Paint(string name, Entry entry, SingleFigureRefiningAssetForge painter,
            string folder, bool checkDisk, CancellationToken end)
        {
            try
            {
                var request = RequestFor(name);
                // Keep approved cut-outs separate from older unmasked image results.
                var cache = new AssetForgeCache(System.IO.Path.Combine(folder ?? Application.persistentDataPath, "local-figures"));
                // A changed prompt must not replace the face of someone already in a saved world.
                string path = cache.PathFor(request);
                bool stored = false;
                if (checkDisk)
                {
                    var previous = FigureRequest(name, legacy: true);
                    string existing = await Task.Run(() => cache.TryRead(request, out _) ? path :
                        cache.TryRead(previous, out _) ? cache.PathFor(previous) : null, end);
                    stored = existing != null;
                    path = existing ?? path;
                }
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
                    await Task.Run(() => cache.Write(request, result), end);
                }
                end.ThrowIfCancellationRequested();
                entry.Picture = GeneratedCoreSpriteLoader.LoadSprite(path, request.RequestId, true);
                if (entry.Picture != null)
                {
                    Revision++;
                    EmberLog.For("Figures").Info($"local sprite figure:{name} cached:{stored}");
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                EmberLog.For("Figures").Info($"keeping sketch figure:{name} reason:{e.GetBaseException().GetType().Name}");
            }
            finally { entry.Busy = false; }
        }
    }
}
