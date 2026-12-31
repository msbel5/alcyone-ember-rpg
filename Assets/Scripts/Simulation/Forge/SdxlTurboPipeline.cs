// Why this file is intentionally long: SDXL Turbo inference keeps tokenizer, text encoders, UNet denoising, scheduler, VAE decode, and PNG conversion in one internal pipeline boundary.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
#if USE_ONNX_RUNTIME
using Microsoft.ML.OnnxRuntime;
#endif

namespace EmberCrpg.Simulation.Forge
{
    internal sealed class SdxlTurboPipeline : IDiffusionPipeline
    {
        private const int ClipTokenLength = 77;
        private const int ClipBosId = 49406;
        private const int ClipEosId = 49407;
        private const float VaeScale = 0.13025f;

        // Multi-step SDXL-Turbo Euler schedule (sharper subject fidelity than one step).
        // StepCount=1 reduces EXACTLY to the prior single sigma_max step (x -= sigma_max*eps),
        // so it is a safe floor. Sigmas come from the SDXL scaled_linear beta schedule; the
        // terminal sigma is 0. See BuildEulerSchedule. (sigma(999)=14.6146 verified.)
        private const int DefaultSteps = 1; // fidelity is request-driven (request.Steps); set per AssetKind via ImageGenSpec.Steps
        private const int TrainTimesteps = 1000;

        // SDXL conditions cross-attention on the PENULTIMATE CLIP hidden state (diffusers: hidden_states[-2]),
        // NOT last_hidden_state. The exported encoders expose every layer:
        //   text_encoder   (ViT-L,    13 hidden states 0..12) -> penultimate = hidden_states.11
        //   text_encoder_2 (ViT-bigG, 33 hidden states 0..32) -> penultimate = hidden_states.31
        // Feeding last_hidden_state (post-final-layernorm, wrong scale/distribution) gave the UNet
        // out-of-distribution conditioning -> garbage epsilon -> noise/"rainbow" decode.
        private const string Encoder1PenultimateHiddenState = "hidden_states.11";
        private const string Encoder2PenultimateHiddenState = "hidden_states.31";

        private readonly OnnxModelBundle _models;
        private readonly OnnxSessionFactory _sessionFactory;
#if USE_ONNX_RUNTIME
        private const int MostKnown = 32; // two thirds of a megabyte each
        private readonly Dictionary<string, SdxlConditioning> _known = new Dictionary<string, SdxlConditioning>(); // what the text models made of some words
#endif

        public SdxlTurboPipeline(OnnxModelBundle models, OnnxSessionFactory sessionFactory)
        {
            _models = models ?? throw new ArgumentNullException(nameof(models));
            _sessionFactory = sessionFactory ?? throw new ArgumentNullException(nameof(sessionFactory));
        }

        public bool ProbeAvailability(out string error)
        {
            error = string.Empty;
#if !USE_ONNX_RUNTIME
            error = "onnx_runtime_define_missing";
            return false;
#else
            if (_sessionFactory.ProviderPreference != OnnxExecutionProviderPreference.PreferCuda)
            {
                error = "sdxl_requires_cuda";
                return false;
            }

            try
            {
                ClipBpeTokenizer.LoadFromVocab(_models.TokenizerVocab);
                ProbeSession(_models.TextEncoder);
                ProbeSession(_models.TextEncoder2);
                ProbeSession(_models.Unet);
                ProbeSession(_models.VaeDecoder);
                return true;
            }
            catch (Exception ex)
            {
                error = OnnxSessionFactory.IsCudaProviderFailure(ex)
                    ? "sdxl_requires_cuda"
                    : "sdxl_init_failed:" + ex.GetType().Name;
                return false;
            }
#endif
        }

        public Task<byte[][]> RunAsync(IReadOnlyList<AssetGenerationRequest> requests, CancellationToken cancellationToken)
        {
#if !USE_ONNX_RUNTIME
            return Task.FromException<byte[][]>(new InvalidOperationException("onnx_runtime_define_missing"));
#else
            return Task.Run(() => Run(requests, cancellationToken), cancellationToken);
#endif
        }

#if USE_ONNX_RUNTIME
        // Opening a model takes many seconds and running it a fraction of one, so each is opened once for all the pictures of a row.
        private byte[][] Run(IReadOnlyList<AssetGenerationRequest> requests, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var tokenizer = ClipBpeTokenizer.LoadFromVocab(_models.TokenizerVocab);
            var texts = new List<string>();
            int Text(string text)
            {
                if (!texts.Contains(text)) texts.Add(text);
                return texts.IndexOf(text);
            }
            var wanted = new int[requests.Count];
            var unwanted = new int[requests.Count]; // less than nought without guidance: then the negative words are dead text
            for (int i = 0; i < requests.Count; i++)
            {
                wanted[i] = Text(requests[i].Prompt);
                unwanted[i] = PromptComposers.TurboGuidance(requests[i]) <= 1f ? -1 : Text(string.IsNullOrWhiteSpace(requests[i].NegativePrompt)
                    ? "two heads, multiple people, second person, extra limbs, extra head, deformed, mutated, character sheet, duplicate, group, collage"
                    : requests[i].NegativePrompt);
            }
            // The words of a face are those of its figure, and another try has the same ones. For what is known no text model is opened.
            var unknown = texts.Where(text => !_known.ContainsKey(text)).ToList();
            if (unknown.Count > 0)
            {
                var made = Encode(unknown.ConvertAll(text => ToIntTokens(tokenizer.Tokenize(text, ClipTokenLength, ClipBosId, ClipEosId))), cancellationToken);
                if (_known.Count > MostKnown) _known.Clear();
                for (int i = 0; i < made.Count; i++) _known[unknown[i]] = made[i];
            }
            var conditionings = texts.ConvertAll(text => _known.TryGetValue(text, out var known) ? known : null);
            if (conditionings.Contains(null)) conditionings = Encode(texts.ConvertAll(text => ToIntTokens(tokenizer.Tokenize(text, ClipTokenLength, ClipBosId, ClipEosId))), cancellationToken);

            var latents = new float[requests.Count][];
            if (requests.Any(request => request.Over != null))
                using (var encoder = _sessionFactory.CreateSession(_models.VaeEncoder))
                {
                    for (int i = 0; i < requests.Count; i++) if (requests[i].Over != null) latents[i] = EncodePicture(encoder, requests[i]);
                    _sessionFactory.Learn();
                }
            cancellationToken.ThrowIfCancellationRequested();
            using (var unet = _sessionFactory.CreateSession(_models.Unet))
            {
                for (int i = 0; i < requests.Count; i++)
                    latents[i] = Denoise(latents[i], unet, requests[i], conditionings[wanted[i]], unwanted[i] < 0 ? null : conditionings[unwanted[i]], cancellationToken);
                _sessionFactory.Learn();
            }

            var pictures = new byte[requests.Count][];
            using (var decoder = _sessionFactory.CreateSession(_models.VaeDecoder))
            {
                for (int i = 0; i < pictures.Length; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    int width = ClampDimension(requests[i].Width), height = ClampDimension(requests[i].Height);
                    pictures[i] = OnnxPngEncoder.EncodeRgba(width, height, DecodedNchwToRgba(DecodeLatents(decoder, latents[i], height / 8, width / 8), width, height));
                }
                _sessionFactory.Learn();
            }
            return pictures;
        }

        /// <param name="over">What is painted over, or null.</param>
        private float[] Denoise(float[] over, InferenceSession unet, AssetGenerationRequest request, SdxlConditioning wanted, SdxlConditioning unwanted, CancellationToken cancellationToken)
        {
            int width = ClampDimension(request.Width), height = ClampDimension(request.Height), latentWidth = width / 8, latentHeight = height / 8;
            var timeIds = new[] { (float)height, (float)width, 0f, 0f, (float)height, (float)width };
            float guidance = PromptComposers.TurboGuidance(request);
            int steps = request.Steps >= 1 ? request.Steps : DefaultSteps;
            if (unwanted != null && steps < 4) steps = 4; // it takes a few steps before the negative words tell
            BuildEulerSchedule(steps, over == null ? 1f : request.Anew, out var timesteps, out var sigmas);
            var latents = LatentNoiseSampler.SampleGaussian(request.Seed, 4 * latentWidth * latentHeight, sigmas[0]);
            for (int i = 0; over != null && i < latents.Length; i++) latents[i] += over[i];
            for (int step = 0; step < steps; step++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                float sigma = sigmas[step];
                var scaled = ScaleLatentsForEulerInput(latents, sigma);
                var eps = RunUnet(unet, scaled, latentHeight, latentWidth, timesteps[step], wanted, timeIds);
                if (unwanted != null)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var away = RunUnet(unet, scaled, latentHeight, latentWidth, timesteps[step], unwanted, timeIds);
                    for (int i = 0; i < eps.Length; i++) eps[i] = away[i] + guidance * (eps[i] - away[i]);
                }
                // Euler (epsilon-pred): x_{i+1} = x_i + (sigma_next - sigma) * eps
                float dt = sigmas[step + 1] - sigma;
                for (int i = 0; i < latents.Length; i++) latents[i] += dt * eps[i];
            }
            for (int i = 0; i < latents.Length; i++) latents[i] /= VaeScale;
            return latents;
        }

        private List<SdxlConditioning> Encode(List<int[]> prompts, CancellationToken cancellationToken)
        {
            var hidden768 = new List<float[]>();
            using (var session = _sessionFactory.CreateSession(_models.TextEncoder))
            {
                foreach (var tokens in prompts)
                    using (var outputs = session.Run(new[] { _sessionFactory.CreateTokenInput(session, tokens) }))
                        hidden768.Add(OnnxSessionFactory.ReadFloatTensor(outputs, Encoder1PenultimateHiddenState));
                _sessionFactory.Learn();
            }

            cancellationToken.ThrowIfCancellationRequested();
            var conditionings = new List<SdxlConditioning>();
            using (var session = _sessionFactory.CreateSession(_models.TextEncoder2))
            {
                foreach (var tokens in prompts)
                    using (var outputs = session.Run(new[] { _sessionFactory.CreateTokenInput(session, tokens) }))
                        conditionings.Add(SdxlConditioning.Concat(hidden768[conditionings.Count],
                            OnnxSessionFactory.ReadFloatTensor(outputs, Encoder2PenultimateHiddenState),
                            OnnxSessionFactory.ReadFloatTensor(outputs, "text_embeds")));
                _sessionFactory.Learn();
            }
            return conditionings;
        }

        private float[] RunUnet(
            InferenceSession session,
            float[] sample,
            int latentHeight,
            int latentWidth,
            float timestep,
            SdxlConditioning conditioning,
            float[] timeIds)
        {
            var inputs = new List<NamedOnnxValue>
            {
                _sessionFactory.CreateFloatInput(session, "sample", sample, new[] { 1, 4, latentHeight, latentWidth }),
                _sessionFactory.CreateFloatInput(session, "timestep", new[] { timestep }, new[] { 1 }),
                _sessionFactory.CreateFloatInput(session, "encoder_hidden_states", conditioning.HiddenStates2048, new[] { 1, ClipTokenLength, 2048 }),
                _sessionFactory.CreateFloatInput(session, "text_embeds", conditioning.Pooled1280, new[] { 1, 1280 }),
                _sessionFactory.CreateFloatInput(session, "time_ids", timeIds, new[] { 1, 6 }),
            };
            using (var outputs = session.Run(inputs))
            {
                return OnnxSessionFactory.ReadFloatTensor(outputs, "out_sample");
            }
        }

        private float[] EncodePicture(InferenceSession session, AssetGenerationRequest request)
        {
            int count = request.Width * request.Height;
            var picture = new float[3 * count];
            for (int i = 0; i < count; i++) for (int c = 0; c < 3; c++) picture[c * count + i] = request.Over[i * 4 + c] / 127.5f - 1f;
            var input = _sessionFactory.CreateFloatInput(session, OnnxSessionFactory.ResolveInputName(session, "sample"), picture, new[] { 1, 3, request.Height, request.Width });
            using (var outputs = session.Run(new[] { input })) return Array.ConvertAll(OnnxSessionFactory.ReadFloatTensor(outputs, "latent_sample"), value => value * VaeScale);
        }

        private float[] DecodeLatents(InferenceSession session, float[] latents, int latentHeight, int latentWidth)
        {
            var input = _sessionFactory.CreateFloatInput(session, OnnxSessionFactory.ResolveInputName(session, "latent_sample"), latents, new[] { 1, 4, latentHeight, latentWidth });
            using (var outputs = session.Run(new[] { input })) return OnnxSessionFactory.ReadFloatTensor(outputs, "sample");
        }

        private void ProbeSession(string modelPath)
        {
            using (_sessionFactory.CreateSession(modelPath))
            {
            }
        }

        private static float[] ScaleLatentsForEulerInput(float[] latents, float sigma)
        {
            float scale = 1.0f / MathF.Sqrt((sigma * sigma) + 1.0f);
            var scaled = new float[latents.Length];
            for (int i = 0; i < latents.Length; i++)
                scaled[i] = latents[i] * scale;
            return scaled;
        }

        private static int[] ToIntTokens(long[] tokens)
        {
            var result = new int[tokens.Length];
            for (int i = 0; i < tokens.Length; i++) result[i] = (int)tokens[i];
            return result;
        }

        private static byte[] DecodedNchwToRgba(float[] decoded, int width, int height)
        {
            int pixelCount = width * height;
            int channelStride = pixelCount;
            if (decoded == null || decoded.Length < channelStride * 3)
                throw new InvalidOperationException("VAE output size mismatch.");

            var rgba = new byte[pixelCount * 4];
            for (int i = 0; i < pixelCount; i++)
            {
                int p = i * 4;
                rgba[p + 0] = ToByte((decoded[i] + 1f) * 0.5f);
                rgba[p + 1] = ToByte((decoded[channelStride + i] + 1f) * 0.5f);
                rgba[p + 2] = ToByte((decoded[(channelStride * 2) + i] + 1f) * 0.5f);
                rgba[p + 3] = 255;
            }
            return rgba;
        }

        private static byte ToByte(float value)
        {
            if (value <= 0f) return 0;
            if (value >= 1f) return 255;
            return (byte)(value * 255f);
        }

        private sealed class SdxlConditioning
        {
            private SdxlConditioning(float[] hiddenStates2048, float[] pooled1280)
            {
                HiddenStates2048 = hiddenStates2048;
                Pooled1280 = pooled1280;
            }

            public float[] HiddenStates2048 { get; }
            public float[] Pooled1280 { get; }

            public static SdxlConditioning Concat(float[] hidden768, float[] hidden1280, float[] pooled1280)
            {
                var merged = new float[ClipTokenLength * 2048];
                for (int t = 0; t < ClipTokenLength; t++)
                {
                    int base768 = t * 768;
                    int base1280 = t * 1280;
                    int baseMerged = t * 2048;
                    for (int i = 0; i < 768; i++) merged[baseMerged + i] = hidden768[base768 + i];
                    for (int i = 0; i < 1280; i++) merged[baseMerged + 768 + i] = hidden1280[base1280 + i];
                }
                return new SdxlConditioning(merged, pooled1280);
            }
        }
#endif
        // SDXL scaled_linear beta schedule -> per-train-step sigma, and a terminal 0. The steps are spread the way SDXL Turbo was distilled for
        // (timestep_spacing="trailing"): 999, 749, 499, 249 for four of them. Spread evenly down to 0 the last one had no noise left to take away.
        // steps=1 -> timesteps=[999], sigmas=[14.6146, 0] -> the prior single-step behaviour.
        /// <param name="anew">How much of a picture is painted anew. With less than one only the later part of the way is gone.</param>
        internal static void BuildEulerSchedule(int steps, float anew, out float[] timesteps, out float[] sigmas)
        {
            var sigmaTable = DpmSolver.NoiseLevels();

            timesteps = new float[steps];
            sigmas = new float[steps + 1];
            for (int i = 0; i < steps; i++)
            {
                int t = Math.Max(0, (int)Math.Round(TrainTimesteps * anew * (1.0 - i / (double)steps)) - 1);
                timesteps[i] = t;
                sigmas[i] = (float)sigmaTable[t];
            }
            sigmas[steps] = 0f;
        }

        private static int ClampDimension(int value)
        {
            if (value < 64) return 64;
            if (value > 1024) return 1024;
            return (value / 8) * 8;
        }
    }
}
