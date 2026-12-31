using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using EmberCrpg.Domain.Forge;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>The pictures that were painted already, each beside a short note: which model made it, for what and a
    /// fingerprint. The note holds no prompt and no key.</summary>
    public sealed class AssetForgeCache
    {
        /// <summary>The file is there, but it is not the picture that was stored.</summary>
        public const string Damaged = "damaged";

        private readonly string _root;

        public AssetForgeCache(string persistentDataPath)
        {
            if (string.IsNullOrWhiteSpace(persistentDataPath)) throw new ArgumentException("Cache root is required.", nameof(persistentDataPath));
            _root = Path.Combine(persistentDataPath, "forge-cache");
        }

        public string Root => _root;

        public string PathFor(AssetGenerationRequest request)
        {
            return Path.Combine(_root, PromptComposers.CacheKey(request) + ".png");
        }

        /// <summary>False without a result: nothing was stored. False with a result: what was stored is damaged.</summary>
        public bool TryRead(AssetGenerationRequest request, out AssetGenerationResult result)
        {
            result = null;
            var path = PathFor(request);
            if (!File.Exists(path)) return false;

            var bytes = File.ReadAllBytes(path);
            var note = File.Exists(NoteFor(path)) ? File.ReadAllLines(NoteFor(path)) : null;
            // Pictures older than the notes are judged by how a PNG begins and ends.
            bool whole = note == null ? IsWholePng(bytes) : Read(note, "sha256") == Fingerprint(bytes);
            result = whole
                ? new AssetGenerationResult(request.RequestId, bytes, "image/png", 0, true, string.Empty, source: Read(note, "source"))
                : AssetGenerationResult.Failed(request.RequestId, Damaged);
            return whole;
        }

        public string Write(AssetGenerationRequest request, AssetGenerationResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (!result.Success || result.IsPlaceholder || result.RequestId != request.RequestId || result.ImageBytes.Length == 0)
                throw new ArgumentException("Only the requested, generated image can be cached.", nameof(result));
            Directory.CreateDirectory(_root);
            var path = PathFor(request);
            File.Delete(NoteFor(path)); // first, so that a crash in between leaves no note about another picture
            Replace(path, result.ImageBytes);
            Replace(NoteFor(path), System.Text.Encoding.UTF8.GetBytes(string.Join("\n",
                "source: " + result.Source,
                "for: " + request.RequestId,
                "prompt: " + request.PromptHash,
                "seed: " + request.Seed,
                "size: " + request.Width + "x" + request.Height,
                "key: " + PromptComposers.CacheKeyVersion,
                "made: " + DateTime.UtcNow.ToString("u"),
                "sha256: " + Fingerprint(result.ImageBytes))));
            return path;
        }

        /// <summary>A second picture that belongs to the first, such as its head painted larger. It is written before the first one, so whoever finds that finds both.</summary>
        public void WriteBeside(AssetGenerationRequest request, string what, byte[] png)
        {
            Directory.CreateDirectory(_root);
            Replace(BesideOf(request, what), png);
        }

        /// <summary>Null where there is none, or only half of one.</summary>
        public byte[] ReadBeside(AssetGenerationRequest request, string what)
        {
            var path = BesideOf(request, what);
            var bytes = File.Exists(path) ? File.ReadAllBytes(path) : null;
            return bytes != null && IsWholePng(bytes) ? bytes : null;
        }

        private string BesideOf(AssetGenerationRequest request, string what) => Path.ChangeExtension(PathFor(request), what + ".png");

        private static string NoteFor(string picture) => picture + ".txt";

        private static string Read(string[] note, string field)
            => note?.FirstOrDefault(line => line.StartsWith(field + ": ", StringComparison.Ordinal))?.Substring(field.Length + 2) ?? string.Empty;

        private static void Replace(string path, byte[] bytes)
        {
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".part";
            try
            {
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        private static string Fingerprint(byte[] bytes)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
        }

        private static bool IsWholePng(byte[] bytes)
            => bytes.Length > 20 && bytes[0] == 137 && bytes[1] == 'P' && bytes[2] == 'N' && bytes[3] == 'G'
                && bytes[bytes.Length - 8] == 'I' && bytes[bytes.Length - 7] == 'E' && bytes[bytes.Length - 6] == 'N' && bytes[bytes.Length - 5] == 'D';
    }
}
