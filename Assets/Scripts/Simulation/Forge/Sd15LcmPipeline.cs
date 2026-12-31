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
    // The name is older than the files: they are the plain weights, not the distilled LCM ones. Run on a schedule for
    // those they gave nothing but noise, so they are sampled the ordinary way (see DpmSolver).
    internal sealed class Sd15LcmPipeline : IDiffusionPipeline
    {
        private const int ClipTokenLength = 77;
        private const int ClipBosId = 49406;
        private const int ClipEosId = 49407;
        private const int Steps = 12;
        private const float Guidance = 7f;
        private const float VaeScale = 0.18215f;

        private readonly OnnxModelBundle _models;
        private readonly OnnxSessionFactory _sessionFactory;

        public Sd15LcmPipeline(OnnxModelBundle models, OnnxSessionFactory sessionFactory)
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
            try
            {
                ClipBpeTokenizer.LoadFromVocab(_models.TokenizerVocab);
                ProbeSession(_models.TextEncoder);
                ProbeSession(_models.Unet);
                ProbeSession(_models.VaeDecoder);
                return true;
            }
            catch (Exception ex)
            {
                error = "sd15_init_failed:" + ex.GetType().Name;
                return false;
            }
#endif
        }

        public Task<byte[][]> RunAsync(IReadOnlyList<AssetGenerationRequest> requests, CancellationToken cancellationToken)
        {
#if !USE_ONNX_RUNTIME
            return Task.FromException<byte[][]>(new InvalidOperationException("onnx_runtime_define_missing"));
#else
            return Task.Run(() => requests.Select(request => request.Over == null ? Run(request, cancellationToken) : throw new NotSupportedException("It cannot paint over a picture.")).ToArray(), cancellationToken);
#endif
        }

#if USE_ONNX_RUNTIME
        private byte[] Run(AssetGenerationRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // 768 x 512 no longer fits on an 8 GB card. And a step at 512 x 512 costs a six-core processor eight
            // seconds: there a portrait after a minute is worth more than a sharper one after two.
            float most = _sessionFactory.ProviderPreference == OnnxExecutionProviderPreference.CpuOnly ? 448f * 448f : 512f * 512f;
            float shrink = (float)Math.Min(1.0, Math.Sqrt(most / ((float)request.Width * request.Height)));
            int width = ClampDimension((int)(request.Width * shrink) / 64 * 64);
            int height = ClampDimension((int)(request.Height * shrink) / 64 * 64);
            int latentWidth = Math.Max(1, width / 8);
            int latentHeight = Math.Max(1, height / 8);
            int latentLength = 4 * latentWidth * latentHeight;

            var tokenizer = ClipBpeTokenizer.LoadFromVocab(_models.TokenizerVocab);
            var promptTokens = ToIntTokens(tokenizer.Tokenize(request.Prompt, ClipTokenLength, ClipBosId, ClipEosId));
            var negativeTokens = ToIntTokens(tokenizer.Tokenize(request.NegativePrompt, ClipTokenLength, ClipBosId, ClipEosId));

            float[] promptHidden, negativeHidden;
            using (var session = _sessionFactory.CreateSession(_models.TextEncoder))
            {
                promptHidden = EncodeText(session, promptTokens);
                negativeHidden = EncodeText(session, negativeTokens);
                _sessionFactory.Learn();
            }

            float[] latents;
            using (var unet = _sessionFactory.CreateSession(_models.Unet))
            {
                latents = DpmSolver.Sample(LatentNoiseSampler.SampleGaussian(request.Seed, latentLength, 1f), Steps, (sample, timestep) =>
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var plain = RunUnet(unet, sample, latentHeight, latentWidth, timestep, negativeHidden);
                    cancellationToken.ThrowIfCancellationRequested();
                    var noise = RunUnet(unet, sample, latentHeight, latentWidth, timestep, promptHidden);
                    for (int i = 0; i < noise.Length; i++)
                        noise[i] = plain[i] + Guidance * (noise[i] - plain[i]);
                    return noise;
                });
                _sessionFactory.Learn();
            }
            cancellationToken.ThrowIfCancellationRequested();

            for (int i = 0; i < latents.Length; i++)
                latents[i] /= VaeScale;

            var decoded = DecodeLatents(latents, latentHeight, latentWidth);
            return OnnxPngEncoder.EncodeRgba(width, height, DecodedNchwToRgba(decoded, width, height));
        }

        private float[] EncodeText(InferenceSession session, int[] tokens)
        {
            using (var outputs = session.Run(new[] { _sessionFactory.CreateTokenInput(session, tokens) }))
            {
                return OnnxSessionFactory.ReadFloatTensor(outputs, "last_hidden_state");
            }
        }

        private float[] RunUnet(
            InferenceSession session,
            float[] sample,
            int latentHeight,
            int latentWidth,
            float timestep,
            float[] hiddenStates768)
        {
            var inputs = new List<NamedOnnxValue>
            {
                _sessionFactory.CreateFloatInput(session, "sample", sample, new[] { 1, 4, latentHeight, latentWidth }),
                _sessionFactory.CreateFloatInput(session, "timestep", new[] { timestep }, new[] { 1 }),
                _sessionFactory.CreateFloatInput(session, "encoder_hidden_states", hiddenStates768, new[] { 1, ClipTokenLength, 768 }),
            };
            using (var outputs = session.Run(inputs))
            {
                return OnnxSessionFactory.ReadFloatTensor(outputs, "out_sample");
            }
        }

        private float[] DecodeLatents(float[] latents, int latentHeight, int latentWidth)
        {
            using (var session = _sessionFactory.CreateSession(_models.VaeDecoder))
            {
                var inputName = OnnxSessionFactory.ResolveInputName(session, "latent_sample");
                var input = _sessionFactory.CreateFloatInput(session, inputName, latents, new[] { 1, 4, latentHeight, latentWidth });
                using (var outputs = session.Run(new[] { input }))
                {
                    _sessionFactory.Learn();
                    return OnnxSessionFactory.ReadFloatTensor(outputs, "sample");
                }
            }
        }

        private void ProbeSession(string modelPath)
        {
            using (_sessionFactory.CreateSession(modelPath))
            {
            }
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

#endif
        private static int ClampDimension(int value)
        {
            if (value < 64) return 64;
            if (value > 1024) return 1024;
            return (value / 8) * 8;
        }
    }
}
