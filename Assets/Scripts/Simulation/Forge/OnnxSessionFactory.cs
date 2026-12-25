using System;
using System.Collections.Generic;
#if USE_ONNX_RUNTIME
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
#endif

namespace EmberCrpg.Simulation.Forge
{
    internal sealed class OnnxSessionFactory
    {
        private readonly OnnxExecutionProviderPreference _providerPreference;
        private readonly PictureRoom _room;
        private readonly Func<string, PicturePart> _partAt;
        private long _usedBefore;

        public OnnxSessionFactory(OnnxExecutionProviderPreference providerPreference, PictureRoom room = null, Func<string, PicturePart> partAt = null)
        {
            _providerPreference = providerPreference;
            _room = providerPreference == OnnxExecutionProviderPreference.PreferCuda && partAt != null ? room : null;
            _partAt = partAt;
        }

        public OnnxExecutionProviderPreference ProviderPreference => _providerPreference;

#if USE_ONNX_RUNTIME
        public InferenceSession CreateSession(string modelPath)
        {
            if (_room != null)
            {
                var (fits, _, why) = _room.For(_partAt(modelPath));
                if (!fits) throw new InsufficientMemoryException(why);
                _usedBefore = _room.UsedMb;
            }
            _open = modelPath;
            using (var options = CreateOptions())
            {
                return new InferenceSession(modelPath, options);
            }
        }

        private string _open; // the part that was opened last

        /// <summary>Called while the part is still open and has done its work.</summary>
        public void Learn() => _room?.Learn(_partAt(_open), _usedBefore);

        /// <summary>Called when the part that was opened last wanted more than there was.</summary>
        public void LearnTooLittle() { if (_open != null) _room?.LearnTooLittle(_partAt(_open)); }

        public NamedOnnxValue CreateTokenInput(InferenceSession session, int[] tokenIds)
        {
            string name = ResolveInputName(session, "input_ids");
            var metadata = session.InputMetadata[name];
            if (metadata.ElementDataType == TensorElementType.Int32)
            {
                var tensor = new DenseTensor<int>(new[] { 1, tokenIds.Length });
                for (int i = 0; i < tokenIds.Length; i++) tensor[0, i] = tokenIds[i];
                return NamedOnnxValue.CreateFromTensor(name, tensor);
            }

            var longTensor = new DenseTensor<long>(new[] { 1, tokenIds.Length });
            for (int i = 0; i < tokenIds.Length; i++) longTensor[0, i] = tokenIds[i];
            return NamedOnnxValue.CreateFromTensor(name, longTensor);
        }

        public NamedOnnxValue CreateFloatInput(InferenceSession session, string preferredName, float[] values, int[] dimensions)
        {
            string name = ResolveInputName(session, preferredName);
            var metadata = session.InputMetadata[name];
            if (metadata.ElementDataType == TensorElementType.Float16)
            {
                var fp16 = new Float16[values.Length];
                for (int i = 0; i < values.Length; i++) fp16[i] = (Float16)values[i];
                return NamedOnnxValue.CreateFromTensor(name, new DenseTensor<Float16>(fp16, dimensions));
            }

            return NamedOnnxValue.CreateFromTensor(name, new DenseTensor<float>(values, dimensions));
        }

        public static float[] ReadFloatTensor(IDisposableReadOnlyCollection<DisposableNamedOnnxValue> outputs, string preferredName)
        {
            DisposableNamedOnnxValue selected = null;
            foreach (var output in outputs)
            {
                if (selected == null) selected = output;
                if (string.Equals(output.Name, preferredName, StringComparison.Ordinal))
                {
                    selected = output;
                    break;
                }
            }

            if (selected == null)
                throw new InvalidOperationException("Inference produced no outputs.");

            var halfTensor = TryReadTensor<Float16>(selected);
            if (halfTensor != null)
            {
                var arr = new float[halfTensor.Length];
                var i = 0;
                foreach (var value in halfTensor) arr[i++] = (float)value;
                return arr;
            }

            var floatTensor = TryReadTensor<float>(selected);
            if (floatTensor != null)
            {
                var arr = new float[floatTensor.Length];
                var i = 0;
                foreach (var value in floatTensor) arr[i++] = value;
                return arr;
            }

            throw new InvalidOperationException("Inference output '" + selected.Name + "' was not a float tensor.");
        }

        public static string ResolveInputName(InferenceSession session, string preferredName)
        {
            foreach (var key in session.InputMetadata.Keys)
            {
                if (string.Equals(key, preferredName, StringComparison.Ordinal))
                    return key;
            }

            foreach (var key in session.InputMetadata.Keys)
                return key;

            throw new InvalidOperationException("Session has no inputs.");
        }

        private SessionOptions CreateOptions()
        {
            var options = new SessionOptions();
            options.GraphOptimizationLevel = GraphOptimizationLevel.ORT_ENABLE_ALL;
            options.EnableCpuMemArena = true;
            options.EnableMemoryPattern = true;
            // Left alone it takes every core, and the game that goes on meanwhile stutters.
            options.IntraOpNumThreads = Math.Max(1, Environment.ProcessorCount / 2 - 1);

            if (_providerPreference == OnnxExecutionProviderPreference.PreferCuda)
            {
                if (_room == null) options.AppendExecutionProvider_CUDA(0);
                else
                    using (var card = new OrtCUDAProviderOptions())
                    {
                        // It asks for what it needs and not for the next power of two, and never for more than there is.
                        // The search for the quickest convolution alone took a gigabyte.
                        card.UpdateOptions(new Dictionary<string, string>
                        {
                            ["device_id"] = "0", ["arena_extend_strategy"] = "kSameAsRequested", ["cudnn_conv_algo_search"] = "HEURISTIC", ["cudnn_conv_use_max_workspace"] = "0",
                            ["gpu_mem_limit"] = (_room.LimitMb * 1048576L).ToString(System.Globalization.CultureInfo.InvariantCulture),
                        });
                        options.AppendExecutionProvider_CUDA(card);
                    }
            }

            return options;
        }

        private static Tensor<TElement> TryReadTensor<TElement>(DisposableNamedOnnxValue value)
        {
            try
            {
                return value.AsTensor<TElement>();
            }
            catch (InvalidCastException)
            {
                return null;
            }
        }
#else
        public void LearnTooLittle() { } // without the runtime no part is ever opened
#endif

        /// <summary>The card had no room, or the part wanted more than it was allowed. The model itself is well.</summary>
        public static bool IsOutOfRoom(Exception ex)
        {
            var text = ex == null ? string.Empty : ex.ToString();
            return ex is InsufficientMemoryException || text.IndexOf("Failed to allocate memory", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("smaller than requested", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("out of memory", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool IsCudaProviderFailure(Exception ex)
        {
            var text = ex == null ? string.Empty : ex.ToString();
            return text.IndexOf("cuda", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("provider", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("onnxruntime_providers", StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
