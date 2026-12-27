using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
#if USE_ONNX_RUNTIME
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
#endif

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// Sees the room behind a picture: TripoSR, under the MIT licence, taken apart into two files. The large part looks at a picture once,
    /// on the graphics card where that has room for it. The small one is asked about every spot and works on the processor. Both stay
    /// open until this is disposed, so that one figure after the other can be made.
    /// </summary>
    public sealed class OnnxFigureModel : IDisposable
    {
        public const string Large = ModelPacks.Figures + "figure.onnx";
        private const string Small = ModelPacks.Figures + "field.onnx";
        /// <summary>What the large part takes on the card: its weights, and as measured on top of them while it looks.</summary>
        public static readonly PicturePart Part = new PicturePart("figure in the round", 800, 1300);

        private const int AtOnce = 131072;
        private readonly string _root;
        private readonly OnnxSessionFactory _card, _processor = new OnnxSessionFactory(OnnxExecutionProviderPreference.CpuOnly);

        /// <param name="room">Whether the graphics card has room. Null to work on the processor alone.</param>
        public OnnxFigureModel(string root, PictureRoom room)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _card = room == null ? _processor : new OnnxSessionFactory(OnnxExecutionProviderPreference.PreferCuda, room, _ => Part);
        }

#if USE_ONNX_RUNTIME
        private InferenceSession _large, _small;

        /// <summary>Throws <see cref="InsufficientMemoryException"/> while the graphics card has no room. Then it may be asked again later.</summary>
        /// <param name="picture">All red, then all green, then all blue, from nought to one, <see cref="FigureSculptor.Shown"/> dots along each side.</param>
        public IFigureShape See(float[] picture)
        {
            try
            {
                bool first = _large == null;
                _large ??= _card.CreateSession(ModelManifest.ResolvePath(_root, Large));
                _small ??= _processor.CreateSession(ModelManifest.ResolvePath(_root, Small));
                float[] planes;
                using (var seen = _large.Run(new[] { _card.CreateFloatInput(_large, "picture", picture, new[] { 1, 3, FigureSculptor.Shown, FigureSculptor.Shown }) }))
                    planes = OnnxSessionFactory.ReadFloatTensor(seen, "planes");
                if (first) _card.Learn();
                return new Shape(_small, planes);
            }
            catch (Exception e) when (OnnxSessionFactory.IsOutOfRoom(e))
            {
                if (_large != null) _card.LearnTooLittle();
                Dispose();
                throw e as InsufficientMemoryException ?? new InsufficientMemoryException(PictureRoom.TooLittle);
            }
        }

        public void Dispose()
        {
            _large?.Dispose();
            _small?.Dispose();
            (_large, _small) = (null, null);
        }

        private sealed class Shape : IFigureShape
        {
            private readonly InferenceSession _field;
            private readonly DenseTensor<float> _planes;

            public Shape(InferenceSession field, float[] planes) => (_field, _planes) = (field, new DenseTensor<float>(planes, new[] { 3, 40, 64, 64 }));

            public (float[] Solid, Vector3[] Colours) Ask(IReadOnlyList<Vector3> spots)
            {
                var solid = new float[spots.Count];
                var colours = new Vector3[spots.Count];
                for (int from = 0; from < spots.Count; from += AtOnce)
                {
                    var some = spots.Skip(from).Take(AtOnce).ToArray();
                    var asked = new DenseTensor<float>(MemoryMarshal.Cast<Vector3, float>(some).ToArray(), new[] { some.Length, 3 });
                    using var told = _field.Run(new[] { NamedOnnxValue.CreateFromTensor("planes", _planes), NamedOnnxValue.CreateFromTensor("points", asked) });
                    OnnxSessionFactory.ReadFloatTensor(told, "solid").CopyTo(solid, from);
                    MemoryMarshal.Cast<float, Vector3>(OnnxSessionFactory.ReadFloatTensor(told, "colour")).ToArray().CopyTo(colours, from);
                }
                return (solid, colours);
            }
        }
#else
        public IFigureShape See(float[] picture) => throw new InvalidOperationException("onnx_runtime_define_missing");
        public void Dispose() { }
#endif
    }
}
