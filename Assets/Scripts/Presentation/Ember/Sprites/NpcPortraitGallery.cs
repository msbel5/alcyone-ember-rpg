using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.Forge;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EmberCrpg.Presentation.Ember.Sprites
{
    public enum PictureState { Waiting, Painted, NoModel, Failed, Damaged }

    /// <summary>
    /// The pictures of what the player looks at: a face in a talk, a thing from the story, the way it ended. Each is
    /// read from disk or painted once, and only because a screen shows it. Until then the screen has a sketch. Looking
    /// again asks for nothing; a picture that failed or was damaged is painted again only when the player says so.
    /// </summary>
    public sealed class NpcPortraitGallery : IDisposable
    {
        /// <summary>This many paintings stay in memory. The one not looked at for longest goes back to the disk first.</summary>
        public const int MostPainted = 24;

        /// <summary>The gallery of the open world. Null in the menu.</summary>
        public static NpcPortraitGallery Current { get; set; }

        private sealed class Entry
        {
            public Sprite Sketch, Painting;
            public PictureState State;
            public long LastLook;
            public int FigureRevision = -1;
        }

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
        private readonly CancellationTokenSource _lifetime = new CancellationTokenSource();
        private readonly string _folder;
        private AssetForgeCache _cache;
        private long _looks;

        /// <param name="folder">Where the pictures are kept. Leave it out for the player's own folder.</param>
        public NpcPortraitGallery(string folder = null) => _folder = folder;

        public int Paintings => _entries.Values.Count(entry => entry.Painting != null);

        /// <param name="sketch">Makes the picture shown meanwhile. The gallery owns the sprite, not its texture.</param>
        public (Sprite Picture, PictureState State) Look(AssetGenerationRequest request, Func<Sprite> sketch)
        {
            if (!_entries.TryGetValue(request.RequestId, out var entry))
            {
                _entries.Add(request.RequestId, entry = new Entry());
                _ = LoadAsync(request, entry, true);
            }
            else if (entry.State == PictureState.NoModel && Painter() != null)
                _ = LoadAsync(request, entry, false); // a model arrived while the screen was open
            if (entry.Painting == null && sketch != null && (entry.FigureRevision < 0 ||
                request.Subject == AssetSubjectKind.Npc && entry.FigureRevision != LocalFigureSprites.Revision))
            {
                // A street figure can finish after the conversation opens. Resolve this speaker
                // again only on a publication, without making another portrait request.
                var next = sketch();
                entry.FigureRevision = LocalFigureSprites.Revision;
                if (next != null && next != entry.Sketch)
                {
                    if (entry.Sketch != null) Object.Destroy(entry.Sketch);
                    entry.Sketch = next;
                }
            }
            entry.LastLook = ++_looks;
            return (entry.Painting != null ? entry.Painting : entry.Sketch, entry.State);
        }

        public void DrawAgain(AssetGenerationRequest request)
        {
            if (_entries.TryGetValue(request.RequestId, out var entry) && entry.State is PictureState.Failed or PictureState.Damaged)
                _ = LoadAsync(request, entry, false);
        }

        private static IAssetForge Painter() => ForgeLocator.AssetForge is { } forge && forge.IsAvailable() ? forge : null;

        private async Task LoadAsync(AssetGenerationRequest request, Entry entry, bool fromDisk)
        {
            var end = _lifetime.Token;
            entry.State = PictureState.Waiting;
            try
            {
                _cache ??= new AssetForgeCache(_folder ?? Application.persistentDataPath);
                var stored = fromDisk ? await Task.Run(() => Stored(request), end) : null;
                end.ThrowIfCancellationRequested(); // only the main thread makes textures, and only while the world stands
                if (stored != null)
                {
                    entry.State = Show(request, entry, stored) ? PictureState.Painted : PictureState.Damaged;
                    return;
                }
                var forge = Painter();
                if (forge == null)
                {
                    entry.State = PictureState.NoModel;
                    return;
                }
                using var limit = CancellationTokenSource.CreateLinkedTokenSource(end);
                limit.CancelAfter(TimeSpan.FromSeconds(request.TimeoutSeconds));
                var made = await forge.GenerateAsync(request, limit.Token);
                end.ThrowIfCancellationRequested();
                bool shown = Show(request, entry, made);
                entry.State = shown ? PictureState.Painted : PictureState.Failed;
                if (shown) await Task.Run(() => _cache.Write(request, made));
            }
            catch (OperationCanceledException)
            {
                if (!end.IsCancellationRequested) entry.State = PictureState.Failed;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Pictures] " + request.RequestId + ": " + e.GetType().Name);
                if (entry.State == PictureState.Waiting) entry.State = PictureState.Failed;
            }
        }

        // A picture that is there but cannot be read counts as damaged: painting it again may cost money.
        private AssetGenerationResult Stored(AssetGenerationRequest request)
        {
            try
            {
                _cache.TryRead(request, out var stored);
                return stored;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return AssetGenerationResult.Failed(request.RequestId, AssetForgeCache.Damaged);
            }
        }

        private bool Show(AssetGenerationRequest request, Entry entry, AssetGenerationResult result)
        {
            if (result == null || result.RequestId != request.RequestId || !result.Success || result.IsPlaceholder
                || result.ImageBytes.Length == 0) return false;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            if (!texture.LoadImage(result.ImageBytes, true))
            {
                Object.Destroy(texture);
                return false;
            }
            entry.Painting = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f),
                100, 0, SpriteMeshType.FullRect);
            entry.Painting.name = request.RequestId;
            if (result.Source.Length > 0) ForgeLocator.PictureSource = result.Source;

            // shortcut: this counts pictures, not bytes. They are all 512 x 512 or 768 x 512.
            foreach (var old in _entries.Where(pair => pair.Value.Painting != null && pair.Value != entry)
                         .OrderByDescending(pair => pair.Value.LastLook).Skip(MostPainted - 1).ToList())
            {
                Release(old.Value);
                _entries.Remove(old.Key);
            }
            return true;
        }

        /// <summary>The upper part of the figure in the street.</summary>
        public static Sprite SketchOf(NpcLikeness speaker)
        {
            var figure = EmberGeneratedActorSpawner.ResolveGeneratedSprite(
                new SpawnableActor(0, string.Empty, speaker.SpriteRole, 0, 0, (int)speaker.Portrait.Seed));
            if (figure == null) return null;
            var rect = figure.rect;
            float width = Mathf.Min(rect.width, rect.height * .38f);
            return Part(figure, new Rect(rect.center.x - width * .5f, rect.yMax - width * 1.25f, width, width * 1.25f));
        }

        public static Sprite SketchOf(string coreId)
        {
            var known = GeneratedCoreSpriteLoader.TryLoadRelativeSprite("Assets/Generated/Core/" + coreId + ".png");
            return known == null ? null : Part(known, known.rect);
        }

        private static Sprite Part(Sprite of, Rect rect) =>
            Sprite.Create(of.texture, rect, new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);

        private static void Release(Entry entry)
        {
            if (entry.Painting != null)
            {
                Object.Destroy(entry.Painting.texture);
                Object.Destroy(entry.Painting);
            }
            if (entry.Sketch != null) Object.Destroy(entry.Sketch); // its texture belongs to the figure in the street
        }

        public void Dispose()
        {
            if (_lifetime.IsCancellationRequested) return;
            if (ReferenceEquals(Current, this)) Current = null;
            _lifetime.Cancel();
            _lifetime.Dispose();
            foreach (var entry in _entries.Values) Release(entry);
            _entries.Clear();
        }
    }
}
