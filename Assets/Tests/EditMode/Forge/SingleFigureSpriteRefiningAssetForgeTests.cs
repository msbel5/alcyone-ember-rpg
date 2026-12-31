// Why this file is intentionally long: it keeps the full single-figure gate acceptance matrix together so retry, crop, predicate, and null-matte behavior stay locked by one focused edit-mode suite.
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Data.GeneratedAssets;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Simulation.Forge;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Forge
{
    public sealed class SingleFigureSpriteRefiningAssetForgeTests
    {
        [Test]
        public void NullImageMatteService_ReturnsOpaqueMask()
        {
            var matte = new NullImageMatteService();
            var result = matte.Matte(new byte[4 * 4 * 4], 4, 4);

            Assert.That(result.Width, Is.EqualTo(4));
            Assert.That(result.Height, Is.EqualTo(4));
            Assert.That(result.SoftAlpha.Length, Is.EqualTo(16));
            Assert.That(result.SoftAlpha, Has.All.EqualTo((byte)255));
        }

        [Test]
        public void ConnectedComponentGate_RejectsTwoLargeBlobs()
        {
            var gate = new ConnectedComponentSingleFigureGate(1, 4, 0.7f, 0.42f, 2);
            var matte = new MatteResult(8, 8, BuildAlpha(8, 8, (x, y) =>
                ((x >= 1 && x <= 2) || (x >= 5 && x <= 6)) && y >= 1 && y <= 4 ? (byte)255 : (byte)0));

            var result = gate.Evaluate(matte);

            Assert.That(result.IsSingleFigure, Is.False);
            Assert.That(result.ComponentCount, Is.EqualTo(2));
            Assert.That(result.Bounds.Width, Is.GreaterThan(0));
        }

        [Test]
        public void ConnectedComponentGate_AcceptsOneDominantBlob()
        {
            var gate = new ConnectedComponentSingleFigureGate(1, 4, 0.7f, 0.42f, 2);
            var matte = new MatteResult(8, 8, BuildAlpha(8, 8, (x, y) =>
                x >= 2 && x <= 4 && y >= 1 && y <= 6 ? (byte)255 : (byte)0));

            var result = gate.Evaluate(matte);

            Assert.That(result.IsSingleFigure, Is.True);
            Assert.That(result.ComponentCount, Is.EqualTo(1));
            Assert.That(result.Bounds.Height, Is.EqualTo(6));
            Assert.That(result.TouchesFrameEdge, Is.False);
        }

        // A figure of 40 by 100 in a frame of 60 by 100: head, trunk and two legs. What lies beyond the frame is cut off.
        [TestCase(0, 0, false, TestName = "The soles stand on the lower edge")]
        [TestCase(0, -12, true, TestName = "The shins end at the lower edge")]
        [TestCase(0, 6, true, TestName = "The hat is cut off")]
        [TestCase(17, 0, true, TestName = "An arm is cut off")]
        public void ConnectedComponentGate_KnowsAWholeFigureFromACutOne(int aside, int raised, bool cut)
        {
            bool Figure(int x, int y) => y >= 4 && y < 20 && x >= 24 && x < 36 || y >= 20 && y < 60 && x >= 14 && x < 46 // head and trunk
                || y >= 60 && y < 96 && (x >= 18 && x < 25 || x >= 35 && x < 42) // legs
                || y >= 96 && y < 98 && (x >= 18 && x < 27 || x >= 33 && x < 42) || y >= 98 && y < 100 && (x >= 20 && x < 23 || x >= 37 && x < 40); // boots, and the soles they stand on
            var gate = new ConnectedComponentSingleFigureGate(1, 4, 0.7f, 0.42f, 2);
            var result = gate.Evaluate(new MatteResult(60, 100, BuildAlpha(60, 100, (x, y) => Figure(x - aside, y + raised) ? (byte)255 : (byte)0)));
            Assert.That(result.IsSingleFigure, Is.True);
            Assert.That(result.TouchesFrameEdge, Is.EqualTo(cut));
        }

        [Test]
        public async Task OfSeveralCandidates_TheBestIsKept_AndTheyAreAskedForTogether()
        {
            var forge = new TogetherForge(3);
            var options = new SingleFigureRefinementOptions(6, 1, 1, 4, 0.7f, candidates: 3, judge: (rgba, width, height) => width);
            byte[] Bar(int wide) => BuildAlpha(12, 12, (x, y) => x >= 2 && x < 2 + wide && y >= 1 && y <= 9 ? (byte)255 : (byte)0);
            var refiner = new SingleFigureSpriteRefiner(forge, new SequenceMatteService(new MatteResult(12, 12, Bar(2)), new MatteResult(12, 12, Bar(5)), new MatteResult(12, 12, Bar(3))),
                new ConnectedComponentSingleFigureGate(1, 4, 0.7f, 0.42f, 2), new FixedSizeCodec(12), options, _ => true, null);
            var result = await refiner.GenerateAsync(new AssetGenerationRequest("npc_x", AssetSubjectKind.Npc, default, default, "", "hash", 12, 12, 40, "p", "n"), CancellationToken.None);
            Assert.That(result.Success, Is.True);
            Assert.That(result.ImageBytes[0], Is.EqualTo(5 + 2), "the widest one, with a dot of air on both sides");
            Assert.That(forge.Seeds, Is.EquivalentTo(new uint[] { 40, 41, 42 }));
        }

        // Answers nobody before all of them have asked.
        private sealed class TogetherForge : IAssetForge
        {
            public readonly System.Collections.Generic.List<uint> Seeds = new System.Collections.Generic.List<uint>();
            private readonly TaskCompletionSource<bool> _all = new TaskCompletionSource<bool>();
            private readonly int _count;
            public TogetherForge(int count) => _count = count;
            public bool IsAvailable() => true;

            public async Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken end)
            {
                lock (Seeds) { Seeds.Add(request.Seed); if (Seeds.Count == _count) _all.SetResult(true); }
                await _all.Task;
                return new AssetGenerationResult(request.RequestId, new byte[] { 1 }, "image/png", 1, true, "");
            }
        }

        private sealed class FixedSizeCodec : ISpriteImageCodec
        {
            private readonly int _side;
            public FixedSizeCodec(int side) => _side = side;
            public SpriteImageFrame Decode(byte[] bytes) => new SpriteImageFrame(_side, _side, new byte[_side * _side * 4]);
            public byte[] Encode(SpriteImageFrame frame) => new[] { (byte)frame.Width };
        }

        [Test]
        public async Task MissingMatte_NeverReturnsAnUncutBody()
        {
            var refiner = new SingleFigureSpriteRefiner(new SequenceForge(new byte[] { 1 }),
                new SequenceMatteService(), new ConnectedComponentSingleFigureGate(1, 4, 0.7f, 0.42f, 2),
                new PassthroughCodec(new SpriteImageFrame(8, 8, SolidRgba(8, 8, 100))),
                new SingleFigureRefinementOptions(1, 1, 1, 4, 0.7f), NpcOnly, _ => { });

            var result = await refiner.GenerateAsync(Request("npc_local_smith", 99), CancellationToken.None);
            Assert.That(result.Success, Is.False);
            Assert.That(result.FailureReason, Is.EqualTo("single_figure_matte_failed"));
        }

        [Test]
        public async Task Refiner_StopsAtFirstAcceptedAttempt()
        {
            var forge = new SequenceForge(new byte[] { 1 }, new byte[] { 2 });
            var matte = new SequenceMatteService(
                new MatteResult(8, 8, BuildAlpha(8, 8, (x, y) => x <= 1 ? (byte)255 : (byte)0)),
                new MatteResult(8, 8, BuildAlpha(8, 8, (x, y) => x >= 2 && x <= 5 && y >= 1 && y <= 6 ? (byte)255 : (byte)0)));
            var gate = new ConnectedComponentSingleFigureGate(1, 4, 0.7f, 0.42f, 2);
            var options = new SingleFigureRefinementOptions(6, 1, 1, 4, 0.7f);
            var codec = new PassthroughCodec(new SpriteImageFrame(8, 8, SolidRgba(8, 8, 100)), new SpriteImageFrame(8, 8, SolidRgba(8, 8, 180)));
            var refiner = new SingleFigureSpriteRefiner(forge, matte, gate, codec, options, NpcOnly, _ => { });

            var result = await refiner.GenerateAsync(Request("npc_guard", 99), CancellationToken.None);

            Assert.That(result.Success, Is.True);
            Assert.That(forge.RequestSeeds, Is.EqualTo(new uint[] { 99u, 100u }));
            Assert.That(codec.LastEncoded.Width, Is.LessThan(8));
            Assert.That(codec.LastEncoded.Height, Is.EqualTo(8));
        }

        [Test]
        public async Task Refiner_FallsBackToBestAttemptWhenNoAttemptFullyAccepted()
        {
            var forge = new SequenceForge(new byte[] { 3 }, new byte[] { 4 }, new byte[] { 5 });
            var matte = new SequenceMatteService(
                new MatteResult(8, 8, BuildAlpha(8, 8, (x, y) => x <= 1 && y <= 1 ? (byte)255 : (byte)0)),
                new MatteResult(8, 8, BuildAlpha(8, 8, (x, y) => x >= 0 && x <= 3 && y >= 1 && y <= 5 ? (byte)255 : (byte)0)),
                new MatteResult(8, 8, BuildAlpha(8, 8, (x, y) => x >= 1 && x <= 5 && y >= 0 && y <= 6 ? (byte)255 : (byte)0)));
            var gate = new ConnectedComponentSingleFigureGate(1, 4, 0.95f, 0.42f, 2);
            var options = new SingleFigureRefinementOptions(3, 1, 1, 4, 0.95f, allowBestEffortFallback: true);
            var codec = new PassthroughCodec(
                new SpriteImageFrame(8, 8, SolidRgba(8, 8, 10)),
                new SpriteImageFrame(8, 8, SolidRgba(8, 8, 20)),
                new SpriteImageFrame(8, 8, SolidRgba(8, 8, 30)));
            var refiner = new SingleFigureSpriteRefiner(forge, matte, gate, codec, options, NpcOnly, _ => { });

            var result = await refiner.GenerateAsync(Request("npc_sage", 5), CancellationToken.None);

            Assert.That(result.Success, Is.True);
            Assert.That(forge.RequestSeeds, Is.EqualTo(new uint[] { 5u, 6u, 7u }));
            Assert.That(codec.LastEncoded.Width, Is.LessThan(8));
            Assert.That(codec.LastEncoded.Height, Is.LessThanOrEqualTo(8));
        }

        [Test]
        public async Task Refiner_FailsWhenNoAttemptAccepted_UnlessBestEffortIsExplicit()
        {
            var forge = new SequenceForge(new byte[] { 8 }, new byte[] { 9 });
            var matte = new SequenceMatteService(
                new MatteResult(8, 8, BuildAlpha(8, 8, (x, y) => x >= 0 && x <= 3 && y >= 0 && y <= 6 ? (byte)255 : (byte)0)),
                new MatteResult(8, 8, BuildAlpha(8, 8, (x, y) => x >= 1 && x <= 7 && y >= 0 && y <= 6 ? (byte)255 : (byte)0)));
            var gate = new ConnectedComponentSingleFigureGate(1, 4, 0.95f, 0.42f, 2);
            var options = new SingleFigureRefinementOptions(2, 1, 1, 4, 0.95f);
            var codec = new PassthroughCodec(
                new SpriteImageFrame(8, 8, SolidRgba(8, 8, 10)),
                new SpriteImageFrame(8, 8, SolidRgba(8, 8, 20)));
            var refiner = new SingleFigureSpriteRefiner(forge, matte, gate, codec, options, NpcOnly, _ => { });

            var result = await refiner.GenerateAsync(Request("npc_sage", 5), CancellationToken.None);

            Assert.That(result.Success, Is.False);
            Assert.That(result.FailureReason, Is.EqualTo("single_figure_gate_rejected_all_attempts"));
            Assert.That(forge.RequestSeeds, Is.EqualTo(new uint[] { 5u, 6u }));
        }

        [Test]
        public async Task Refiner_RejectsLargeFireArtifactAndRetries()
        {
            var forge = new SequenceForge(new byte[] { 11 }, new byte[] { 12 });
            var matteMask = new MatteResult(16, 16, BuildAlpha(16, 16, (x, y) =>
                x >= 4 && x <= 11 && y >= 1 && y <= 14 ? (byte)255 : (byte)0));
            var matte = new SequenceMatteService(matteMask, matteMask);
            var gate = new ConnectedComponentSingleFigureGate(1, 8, 0.7f, 0.42f, 2);
            var options = new SingleFigureRefinementOptions(2, 1, 1, 8, 0.7f, rejectFireArtifacts: true, fireArtifactMinPixels: 2);
            var codec = new PassthroughCodec(
                WithFirePatch(16, 16),
                new SpriteImageFrame(16, 16, SolidRgba(16, 16, 80)));
            var refiner = new SingleFigureSpriteRefiner(forge, matte, gate, codec, options, NpcOnly, _ => { });

            var result = await refiner.GenerateAsync(Request("npc_mage", 33), CancellationToken.None);

            Assert.That(result.Success, Is.True);
            Assert.That(forge.RequestSeeds, Is.EqualTo(new uint[] { 33u, 34u }));
        }

        [Test]
        public void OnnxPngSpriteImageCodec_RoundTripsRgba()
        {
            var codec = new OnnxPngSpriteImageCodec();
            var frame = new SpriteImageFrame(2, 2, new byte[]
            {
                255, 0, 0, 255,
                0, 255, 0, 128,
                0, 0, 255, 64,
                255, 255, 255, 0,
            });

            var png = codec.Encode(frame);
            var decoded = codec.Decode(png);

            Assert.That(decoded.Width, Is.EqualTo(2));
            Assert.That(decoded.Height, Is.EqualTo(2));
            Assert.That(decoded.Rgba, Is.EqualTo(frame.Rgba));
        }

        [Test]
        public void SpritePredicate_ExcludesTexturesAndIcons()
        {
            Assert.That(NpcOnly(Request("npc_guard", 1)), Is.True);
            Assert.That(NpcOnly(Request("wall_tavernflavour", 1)), Is.False);
            Assert.That(NpcOnly(Request("env_tavernflavour", 1)), Is.False);
            Assert.That(NpcOnly(Request("dice", 1)), Is.False);
        }

        [Test]
        public void ConnectedComponentGate_RejectsConnectedDoubleFigureInUpperBody()
        {
            var gate = new ConnectedComponentSingleFigureGate(1, 4, 0.7f, 0.42f, 2);
            var matte = new MatteResult(8, 8, BuildAlpha(8, 8, (x, y) =>
            {
                var leftUpper = x >= 1 && x <= 2 && y >= 0 && y <= 2;
                var rightUpper = x >= 5 && x <= 6 && y >= 0 && y <= 2;
                var lowerBridge = x >= 2 && x <= 5 && y >= 3 && y <= 7;
                return leftUpper || rightUpper || lowerBridge ? (byte)255 : (byte)0;
            }));

            var result = gate.Evaluate(matte);

            Assert.That(result.ComponentCount, Is.EqualTo(1));
            Assert.That(result.UpperBodyComponentCount, Is.EqualTo(2));
            Assert.That(result.IsSingleFigure, Is.False);
        }

        [Test]
        public void ConnectedComponentGate_RejectsTwoHeadsThatShareOneLowerBlob()
        {
            var gate = new ConnectedComponentSingleFigureGate(1, 40, 0.7f, 0.42f, 8);
            var matte = new MatteResult(48, 96, BuildAlpha(48, 96, (x, y) =>
            {
                var leftHead = x >= 10 && x <= 18 && y >= 4 && y <= 20;
                var rightHead = x >= 30 && x <= 38 && y >= 4 && y <= 20;
                var sharedCloak = x >= 8 && x <= 40 && y >= 21 && y <= 88;
                return leftHead || rightHead || sharedCloak ? (byte)255 : (byte)0;
            }));

            var result = gate.Evaluate(matte);

            Assert.That(result.ComponentCount, Is.EqualTo(1));
            Assert.That(result.IsSingleFigure, Is.False);
        }

        private static AssetGenerationRequest Request(string id, uint seed)
        {
            return new AssetGenerationRequest(
                requestId: id,
                subject: AssetSubjectKind.Npc,
                style: WorldStyle.DarkFantasyGrim,
                genre: WorldGenre.PoliticalIntrigue,
                moodKeyword: "grim",
                promptHash: id.PadRight(64, 'n'),
                width: 8,
                height: 8,
                seed: seed,
                prompt: "npc prompt",
                negativePrompt: string.Empty);
        }

        private static byte[] BuildAlpha(int width, int height, System.Func<int, int, byte> pixel)
        {
            var alpha = new byte[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                alpha[(y * width) + x] = pixel(x, y);
            return alpha;
        }

        private static byte[] SolidRgba(int width, int height, byte value)
        {
            var rgba = new byte[width * height * 4];
            for (var i = 0; i < width * height; i++)
            {
                var offset = i * 4;
                rgba[offset + 0] = value;
                rgba[offset + 1] = value;
                rgba[offset + 2] = value;
                rgba[offset + 3] = 255;
            }
            return rgba;
        }

        private static SpriteImageFrame WithFirePatch(int width, int height)
        {
            var rgba = SolidRgba(width, height, 80);
            for (var y = 5; y <= 8; y++)
            for (var x = 5; x <= 6; x++)
            {
                var offset = ((y * width) + x) * 4;
                rgba[offset + 0] = 255;
                rgba[offset + 1] = 160;
                rgba[offset + 2] = 20;
                rgba[offset + 3] = 255;
            }

            return new SpriteImageFrame(width, height, rgba);
        }

        private static bool NpcOnly(AssetGenerationRequest request)
        {
            var id = request?.RequestId ?? string.Empty;
            return id.StartsWith("npc_", System.StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("creature_", System.StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("portrait_", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, "dm_portrait", System.StringComparison.OrdinalIgnoreCase);
        }

        private sealed class SequenceForge : IAssetForge
        {
            private readonly Queue<byte[]> _results;

            public SequenceForge(params byte[][] results)
            {
                _results = new Queue<byte[]>(results);
                RequestSeeds = new List<uint>();
            }

            public List<uint> RequestSeeds { get; }

            public bool IsAvailable() => true;

            public Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancellationToken)
            {
                RequestSeeds.Add(request.Seed);
                return Task.FromResult(new AssetGenerationResult(request.RequestId, _results.Dequeue(), "image/png", 1, true, string.Empty));
            }
        }

        private sealed class SequenceMatteService : IImageMatteService
        {
            private readonly Queue<MatteResult> _results;

            public SequenceMatteService(params MatteResult[] results)
            {
                _results = new Queue<MatteResult>(results);
            }

            public MatteResult Matte(System.ReadOnlySpan<byte> rgba, int width, int height)
            {
                return _results.Dequeue();
            }
        }

        private sealed class PassthroughCodec : ISpriteImageCodec
        {
            private readonly Queue<SpriteImageFrame> _decoded;

            public PassthroughCodec(params SpriteImageFrame[] decoded)
            {
                _decoded = new Queue<SpriteImageFrame>(decoded);
            }

            public SpriteImageFrame LastEncoded { get; private set; }

            public SpriteImageFrame Decode(byte[] encodedBytes)
            {
                return _decoded.Dequeue();
            }

            public byte[] Encode(SpriteImageFrame frame)
            {
                LastEncoded = frame;
                return frame.Rgba;
            }
        }
    }
}
