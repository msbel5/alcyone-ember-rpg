using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;

namespace EmberCrpg.Simulation.Forge
{
    public enum OnnxDiffusionFlavor
    {
        SdxlTurbo = 0,
        Sd15Lcm = 1,
    }

    public enum OnnxExecutionProviderPreference
    {
        CpuOnly = 0,
        PreferCuda = 1,
    }

    /// <summary>A painter that opens its models once for a whole row of pictures. That is what takes the time.</summary>
    public interface ISeriesForge
    {
        /// <returns>One result for each request, in their order.</returns>
        Task<AssetGenerationResult[]> GenerateAsync(IReadOnlyList<AssetGenerationRequest> requests, CancellationToken cancellationToken);
    }

    public sealed class OnnxAssetForge : IAssetForge, ISeriesForge, IGraphicsLoad, IDisposable
    {
        public const string TextEncoderKey = "text_encoder";
        public const string TextEncoder2Key = "text_encoder_2";
        public const string UnetKey = "unet";
        public const string VaeDecoderKey = "vae_decoder";
        public const string TokenizerVocabKey = "tokenizer_vocab";
        public const string TokenizerMergesKey = "tokenizer_merges";

        // Two painters would open the same gigabytes twice: an old one may still draw while a new one is set up. On the card it is everybody's turn.
        private static readonly SemaphoreSlim OneAtATime = new SemaphoreSlim(1);

        private readonly OnnxModelBundle _models;
        private readonly IDiffusionPipeline _pipeline;
        private readonly OnnxSessionFactory _sessions;
        private readonly object _initLock = new object();

        private bool _initialised;
        private bool _placeholderMode;
        private string _lastInitError = string.Empty;

        public OnnxAssetForge(string[] modelPaths, OnnxDiffusionFlavor flavor = OnnxDiffusionFlavor.SdxlTurbo)
            : this(modelPaths, flavor, OnnxExecutionProviderPreference.CpuOnly)
        {
        }

        public OnnxAssetForge(
            string[] modelPaths,
            OnnxDiffusionFlavor flavor,
            OnnxExecutionProviderPreference providerPreference,
            PictureRoom room = null)
        {
            if (modelPaths == null) throw new ArgumentNullException(nameof(modelPaths));
            if (modelPaths.Length < 4)
                throw new ArgumentException("Expected at least 4 model paths.", nameof(modelPaths));

            Flavor = flavor;
            UsesCuda = providerPreference == OnnxExecutionProviderPreference.PreferCuda;
            _models = OnnxModelBundle.From(modelPaths, flavor);

            var sessionFactory = _sessions = new OnnxSessionFactory(providerPreference, room, model => _models.PartAt(model));
            _pipeline = flavor == OnnxDiffusionFlavor.SdxlTurbo
                ? (IDiffusionPipeline)new SdxlTurboPipeline(_models, sessionFactory)
                : new Sd15LcmPipeline(_models, sessionFactory);
        }

        public OnnxDiffusionFlavor Flavor { get; }

        public bool UsesCuda { get; }

        public IReadOnlyList<PicturePart> Parts => UsesCuda ? _models.Parts(Flavor) : Array.Empty<PicturePart>();

        public bool PlaceholderMode
        {
            get
            {
                lock (_initLock) return _placeholderMode;
            }
        }

        public string LastInitError
        {
            get
            {
                lock (_initLock) return _lastInitError;
            }
        }

        public bool IsAvailable()
        {
            return _models.RequiredFilesExist(Flavor);
        }

        /// <summary>Opens every model once. Costs seconds and gigabytes: for tools only, the game lets the first picture show it.</summary>
        public bool TryWarmup(out string error)
        {
            EnsureInitialised();
            error = LastInitError;
            return !PlaceholderMode && _pipeline.ProbeAvailability(out error);
        }

        public async Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancellationToken)
            => (await GenerateAsync(new[] { request ?? throw new ArgumentNullException(nameof(request)) }, cancellationToken).ConfigureAwait(false))[0];

        public Task<AssetGenerationResult[]> GenerateAsync(IReadOnlyList<AssetGenerationRequest> requests, CancellationToken cancellationToken)
        {
            return Task.Run(async () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var stopwatch = Stopwatch.StartNew();
                EnsureInitialised();
                // EMB-042: mark provenance — these bytes are a fallback, not a real generation.
                if (PlaceholderMode)
                    return requests.Select(request => new AssetGenerationResult(request.RequestId, PlaceholderPng(request), "image/png",
                        stopwatch.ElapsedMilliseconds, true, LastInitError, isPlaceholder: true)).ToArray();

                try
                {
                    byte[][] pictures;
                    var turn = UsesCuda ? PictureRoom.Turn : OneAtATime;
                    await turn.WaitAsync(cancellationToken).ConfigureAwait(false);
                    try { pictures = await _pipeline.RunAsync(requests, cancellationToken).ConfigureAwait(false); }
                    finally { turn.Release(); }
                    long each = stopwatch.ElapsedMilliseconds / requests.Count;
                    return requests.Select((request, i) => new AssetGenerationResult(request.RequestId, pictures[i], "image/png", each, true, string.Empty)).ToArray();
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    if (!(ex is InsufficientMemoryException) && OnnxSessionFactory.IsOutOfRoom(ex)) _sessions.LearnTooLittle();
                    var reason = OnnxSessionFactory.IsOutOfRoom(ex) ? PictureRoom.TooLittle
                        : Flavor == OnnxDiffusionFlavor.SdxlTurbo && OnnxSessionFactory.IsCudaProviderFailure(ex)
                        ? "sdxl_requires_cuda"
                        : "onnx_inference_failed:" + ex.GetType().Name;
                    return requests.Select(request => new AssetGenerationResult(request.RequestId, null, "image/png", stopwatch.ElapsedMilliseconds, false, reason)).ToArray();
                }
            }, cancellationToken);
        }

        public void Dispose()
        {
        }

        internal static byte[] PlaceholderPng(AssetGenerationRequest request)
        {
            byte gray = (byte)((request != null ? (int)(request.Seed & 0xFFu) : 128) & 0xFF);
            return OnnxPngEncoder.EncodeRgba(8, 8, BuildSolidGrayRgba(8, 8, gray));
        }

        private void EnsureInitialised()
        {
            lock (_initLock)
            {
                if (_initialised) return;
                _initialised = true;

                if (!_models.RequiredFilesExist(Flavor)) _lastInitError = "model_files_missing";
#if !USE_ONNX_RUNTIME
                else _lastInitError = "onnx_runtime_define_missing";
#endif
                _placeholderMode = _lastInitError.Length > 0;
            }
        }

        private static byte[] BuildSolidGrayRgba(int width, int height, byte gray)
        {
            var pixels = new byte[width * height * 4];
            for (int i = 0; i < width * height; i++)
            {
                int p = i * 4;
                pixels[p + 0] = gray;
                pixels[p + 1] = gray;
                pixels[p + 2] = gray;
                pixels[p + 3] = 255;
            }
            return pixels;
        }
    }

    internal interface IDiffusionPipeline
    {
        Task<byte[][]> RunAsync(IReadOnlyList<AssetGenerationRequest> requests, CancellationToken cancellationToken);
        bool ProbeAvailability(out string error);
    }

    internal sealed class OnnxModelBundle
    {
        private OnnxModelBundle(
            string textEncoder,
            string textEncoder2,
            string unet,
            string vaeDecoder,
            string tokenizerVocab,
            string tokenizerMerges,
            string tokenizerConfig)
        {
            TextEncoder = textEncoder ?? string.Empty;
            TextEncoder2 = textEncoder2 ?? string.Empty;
            Unet = unet ?? string.Empty;
            VaeDecoder = vaeDecoder ?? string.Empty;
            TokenizerVocab = tokenizerVocab ?? string.Empty;
            TokenizerMerges = tokenizerMerges ?? string.Empty;
            TokenizerConfig = tokenizerConfig ?? string.Empty;
        }

        public string TextEncoder { get; }
        public string TextEncoder2 { get; }
        public string Unet { get; }
        public string VaeDecoder { get; }
        public string VaeEncoder => DeriveSiblingModel(VaeDecoder, "vae_encoder");
        public string TokenizerVocab { get; }
        public string TokenizerMerges { get; }
        public string TokenizerConfig { get; }

        public static OnnxModelBundle From(string[] modelPaths, OnnxDiffusionFlavor flavor)
        {
            if (flavor == OnnxDiffusionFlavor.SdxlTurbo)
            {
                if (modelPaths.Length >= 6)
                {
                    return new OnnxModelBundle(
                        modelPaths[0],
                        modelPaths[1],
                        modelPaths[2],
                        modelPaths[3],
                        modelPaths[4],
                        modelPaths[5],
                        modelPaths.Length > 6 ? modelPaths[6] : DeriveTokenizerSibling(modelPaths[4], "tokenizer_config.json"));
                }

                return new OnnxModelBundle(
                    modelPaths[0],
                    DeriveSiblingModel(modelPaths[0], "text_encoder_2"),
                    modelPaths[1],
                    modelPaths[2],
                    modelPaths[3],
                    DeriveTokenizerSibling(modelPaths[3], "merges.txt"),
                    DeriveTokenizerSibling(modelPaths[3], "tokenizer_config.json"));
            }

            return new OnnxModelBundle(
                modelPaths[0],
                string.Empty,
                modelPaths[1],
                modelPaths[2],
                modelPaths[3],
                modelPaths.Length > 4 ? modelPaths[4] : DeriveTokenizerSibling(modelPaths[3], "merges.txt"),
                modelPaths.Length > 5 ? modelPaths[5] : DeriveTokenizerSibling(modelPaths[3], "tokenizer_config.json"));
        }

        private IReadOnlyList<PicturePart> _parts;

        /// <summary>
        /// What each part takes on the card beyond its weights was measured on an RTX 3070 at 512 by 512: 2.3 GB for the
        /// network of Stable Diffusion 1.5, which looks at the picture in its full size, 0.9 GB to turn a result into a
        /// picture. That of SDXL Turbo is an estimate until it has drawn once.
        /// </summary>
        public IReadOnlyList<PicturePart> Parts(OnnxDiffusionFlavor flavor)
        {
            if (_parts != null) return _parts;
            var parts = new List<PicturePart>
            {
                Part(TextEncoder, 250L),
                Part(Unet, flavor == OnnxDiffusionFlavor.SdxlTurbo ? 700L : 2400L),
                Part(VaeDecoder, 950L),
            };
            if (flavor == OnnxDiffusionFlavor.SdxlTurbo)
            {
                parts.Add(Part(TextEncoder2, 250L));
                parts.Add(Part(VaeEncoder, 950L));
            }
            return _parts = parts;
        }

        public PicturePart PartAt(string model)
        {
            foreach (var part in _parts ?? Array.Empty<PicturePart>()) if (part.Name == model) return part;
            return Part(model, 0L);
        }

        // The folder of a part holds its graph and its weights.
        private static PicturePart Part(string model, long workingMb)
        {
            long bytes = 0L;
            if (!string.IsNullOrEmpty(model) && File.Exists(model))
                foreach (var file in new DirectoryInfo(Path.GetDirectoryName(model)).GetFiles()) bytes += file.Length;
            return new PicturePart(model, bytes / 1048576L, workingMb);
        }

        public bool RequiredFilesExist(OnnxDiffusionFlavor flavor)
        {
            if (!File.Exists(TextEncoder) || !File.Exists(Unet) || !File.Exists(VaeDecoder))
                return false;
            if (!File.Exists(TokenizerVocab) || !File.Exists(TokenizerMerges))
                return false;
            if (!string.IsNullOrEmpty(TokenizerConfig) && !File.Exists(TokenizerConfig))
                return false;
            return flavor != OnnxDiffusionFlavor.SdxlTurbo || File.Exists(TextEncoder2);
        }

        private static string DeriveSiblingModel(string knownModelPath, string siblingFolderName)
        {
            if (string.IsNullOrEmpty(knownModelPath)) return string.Empty;
            // Unity 6.3+ Mono is stricter than older runtimes: Path.GetDirectoryName throws
            // ArgumentException("Invalid path") on inputs that previously returned "" (e.g. fake
            // placeholder strings from tests like "n0"). Treat such inputs as "no sibling discoverable".
            string textEncoderDir;
            try { textEncoderDir = Path.GetDirectoryName(knownModelPath); }
            catch (ArgumentException) { return string.Empty; }
            string root;
            try { root = textEncoderDir == null ? null : Path.GetDirectoryName(textEncoderDir); }
            catch (ArgumentException) { return string.Empty; }
            return string.IsNullOrEmpty(root) ? string.Empty : Path.Combine(root, siblingFolderName, "model.onnx");
        }

        private static string DeriveTokenizerSibling(string vocabPath, string fileName)
        {
            if (string.IsNullOrEmpty(vocabPath)) return string.Empty;
            // See DeriveSiblingModel: Unity 6.3+ Mono throws on placeholder paths instead of returning "".
            string dir;
            try { dir = Path.GetDirectoryName(vocabPath); }
            catch (ArgumentException) { return string.Empty; }
            return string.IsNullOrEmpty(dir) ? string.Empty : Path.Combine(dir, fileName);
        }
    }
}
