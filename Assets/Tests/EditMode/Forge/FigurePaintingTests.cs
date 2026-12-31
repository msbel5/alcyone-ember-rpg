using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Forge;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Forge
{
    /// <summary>From the painter to the cut-out figure: which of a few paintings is kept, how its head is painted over, and that many are painted in one go.</summary>
    public sealed class FigurePaintingTests
    {
        private const int Wide = 200, High = 400;

        // A figure of boxes, from above: x, y, width, height.
        private static byte[] Boxes(params (int X, int Y, int W, int H)[] boxes)
        {
            var rgba = new byte[Wide * High * 4];
            foreach (var (x0, y0, w, h) in boxes) for (int y = y0; y < y0 + h; y++) for (int x = x0; x < x0 + w; x++) (rgba[(y * Wide + x) * 4], rgba[(y * Wide + x) * 4 + 3]) = (200, 255);
            return rgba;
        }

        private static readonly (int, int, int, int)[] Straight = { (85, 10, 30, 45), (70, 55, 60, 170), (74, 225, 20, 165), (106, 225, 20, 165), (50, 65, 12, 130), (138, 65, 12, 130), (50, 65, 100, 14) };

        [Test]
        public void OfAFewPaintings_TheOneThatStandsStraightIsKept()
        {
            float straight = FigurePose.Score(Boxes(Straight), Wide, High);
            var others = new Dictionary<string, (int, int, int, int)[]>
            {
                ["one arm raised"] = Straight.Take(5).Concat(new[] { (138, 5, 12, 74), (50, 65, 100, 14) }).ToArray(),
                ["with a staff"] = Straight.Append((40, 60, 4, 330)).ToArray(),
                ["with a train"] = Straight.Append((0, 300, 74, 90)).ToArray(),
                ["arms grown to the coat"] = Straight.Append((60, 65, 80, 130)).ToArray(),
                ["on one foot"] = Straight.Where(box => box.Item1 != 106).ToArray(),
            };
            foreach (var other in others) Assert.That(FigurePose.Score(Boxes(other.Value), Wide, High), Is.LessThan(straight - 0.1f), other.Key);
            Assert.That(FigurePose.Score(new byte[Wide * High * 4], Wide, High), Is.LessThan(-1f), "nobody");
        }

        [Test]
        public void AHead_IsCutOutLarge_AndLaidBackWhereItWas()
        {
            var figure = Boxes(Straight);
            var at = FigureFace.Find(figure, Wide, High);
            Assert.That(at.X + at.Side / 2, Is.EqualTo(100).Within(2));
            Assert.That((at.Y <= 10, at.Y + at.Side >= 55), Is.EqualTo((true, true)), "from above the hat to below the chin");
            var upsideDown = Enumerable.Range(0, High).SelectMany(y => figure.Skip((High - 1 - y) * Wide * 4).Take(Wide * 4)).ToArray();
            Assert.That(FigureFace.Find(upsideDown, Wide, High, below: true), Is.EqualTo(at), "whichever end the rows begin at");
            Assert.That(FigureFace.Find(new byte[Wide * High * 4], Wide, High).Side, Is.Zero);

            var large = FigureFace.Cut(figure, Wide, High, at);
            Assert.That(large.Length, Is.EqualTo(FigureFace.Side * FigureFace.Side * 4));
            var again = (byte[])figure.Clone();
            FigureFace.Lay(large, again, Wide, High, at);
            Assert.That(again.Where((_, i) => Math.Abs(again[i] - figure[i]) > 60).Count(), Is.LessThan(500), "but for a soft edge it is the same picture");
            Assert.That(again.Where((_, i) => i % 4 == 3), Is.EqualTo(figure.Where((_, i) => i % 4 == 3)), "its outline stays");
        }

        [Test]
        public void WhatIsPaintedOver_KeepsItsTone_AndRunsOutAtTheEdge()
        {
            int side = FigureFace.Side;
            byte[] Flat(byte red) => Enumerable.Range(0, side * side * 4).Select(i => i % 4 == 0 ? red : (byte)(i % 4 == 3 ? 255 : 100)).ToArray();
            byte[] before = Flat(160), painted = Flat(90);
            for (int y = 250; y < 262; y++) for (int x = 250; x < 262; x++) painted[(y * side + x) * 4] = 10; // an eye
            var face = FigureFace.Match(painted, before);
            Assert.That(face[(100 * side + 256) * 4], Is.InRange(130, 150), "nearly as light as it was");
            Assert.That(face[(256 * side + 256) * 4], Is.LessThan(75), "and the eye is there");
            Assert.That(face[(256 * side + 0) * 4], Is.EqualTo(160), "at the edge it is the old one");
        }

        [Test]
        public void ThePaleEdge_OfThePaper_TakesTheColourFromInside()
        {
            var rgba = new byte[60 * 60 * 4];
            for (int i = 0; i < 60 * 60; i++)
            {
                int x = i % 60;
                byte solid = (byte)(x < 20 || x >= 40 ? 0 : x == 20 || x == 39 ? 140 : 255);
                (rgba[i * 4], rgba[i * 4 + 1], rgba[i * 4 + 2], rgba[i * 4 + 3]) = solid == 255 && x > 20 && x < 39 ? ((byte)120, (byte)20, (byte)20, solid) : ((byte)220, (byte)220, (byte)220, solid);
            }
            FigureFace.CleanEdge(rgba, 60, 60);
            foreach (int x in new[] { 19, 20, 21, 38, 39, 40 }) Assert.That(rgba[(30 * 60 + x) * 4 + 1], Is.EqualTo(20), $"dot {x}");
            Assert.That(rgba[(30 * 60 + 20) * 4 + 3], Is.EqualTo(140), "it stays as solid as it was");
        }

        [Test]
        public void APackedCloth_LooksLikeTheCloth_AndTakesASixthOfTheRoom()
        {
            const int W = 64, H = 32;
            var rgb = new byte[W * H * 3];
            for (int i = 0; i < W * H; i++) (rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2]) = ((byte)(i % W * 4), (byte)(255 - i / W * 8), (byte)(i % W < 32 ? 200 : 40));
            var packed = BlockPicture.Pack(rgb, W, H);
            Assert.That(packed.Length, Is.EqualTo(BlockPicture.Length(W, H)));
            Assert.That(BlockPicture.Length(Sculpture.Wide, Sculpture.High), Is.InRange(1398000, 1399000), "with all smaller copies. Three bytes for each dot would be eight millions");
            double off = 0;
            for (int i = 0; i < W * H; i++)
            {
                var (r, g, b) = BlockPicture.At(packed, W, i % W, i / W);
                off += Math.Abs(r - rgb[i * 3]) + Math.Abs(g - rgb[i * 3 + 1]) + Math.Abs(b - rgb[i * 3 + 2]);
            }
            Assert.That(off / (W * H * 3), Is.LessThan(4.0));
        }

        [Test]
        public void EveryStepOfThePainter_HasNoiseToTakeAway()
        {
            var schedule = typeof(PromptComposers).Assembly.GetType("EmberCrpg.Simulation.Forge.SdxlTurboPipeline").GetMethod("BuildEulerSchedule", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            float[][] Steps(int steps, float anew)
            {
                var row = new object[] { steps, anew, null, null };
                schedule.Invoke(null, row);
                return new[] { (float[])row[2], (float[])row[3] };
            }
            Assert.That(Steps(4, 1f)[0], Is.EqualTo(new[] { 999f, 749f, 499f, 249f }));
            Assert.That(Steps(1, 1f)[0], Is.EqualTo(new[] { 999f }), "as it always was");
            Assert.That(Steps(3, 0.45f)[0][0], Is.EqualTo(449f).Within(1f), "what is painted over begins late");
            foreach (var (steps, anew) in new[] { (4, 1f), (3, 0.45f), (1, 1f) })
            {
                var noise = Steps(steps, anew)[1];
                Assert.That(noise, Is.Ordered.Descending);
                Assert.That(noise[steps - 1], Is.GreaterThan(0.3f), "the last step still has work");
                Assert.That(noise[steps], Is.Zero);
            }
        }

        private static AssetGenerationRequest Ask(string id, uint seed = 1, byte[] over = null) => new AssetGenerationRequest(id, AssetSubjectKind.Npc, WorldStyle.DarkFantasyGrim, WorldGenre.Survival, "", id, 64, 96, seed, id, "", over: over);

        private sealed class RowPainter : IAssetForge, ISeriesForge
        {
            public readonly List<string[]> Rows = new List<string[]>();
            public TaskCompletionSource<bool> Hold = new TaskCompletionSource<bool>();
            public bool IsAvailable() => true;
            public async Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken end) => (await GenerateAsync(new[] { request }, end))[0];

            public async Task<AssetGenerationResult[]> GenerateAsync(IReadOnlyList<AssetGenerationRequest> requests, CancellationToken end)
            {
                lock (Rows) Rows.Add(requests.Select(request => request.RequestId + "/" + request.Seed).ToArray());
                await Hold.Task;
                end.ThrowIfCancellationRequested();
                return requests.Select(request => new AssetGenerationResult(request.RequestId, new[] { (byte)request.Seed }, "image/png", 1, true, "", source: "SDXL of a test")).ToArray();
            }
        }

        [Test]
        public void WhoeverWaits_IsPaintedInOneGo_AndEverybodyGetsTheirOwn()
        {
            var painter = new RowPainter();
            using var manager = new GenerationManager(painter);
            var first = manager.GenerateAsync(Ask("first"), AssetForgePriority.Nearby, CancellationToken.None);
            Assert.That(SpinWait.SpinUntil(() => { lock (painter.Rows) return painter.Rows.Count == 1; }, 5000));
            var gone = new CancellationTokenSource();
            var others = Enumerable.Range(0, 4).Select(i => manager.GenerateAsync(Ask("other" + i, (uint)i + 10), AssetForgePriority.Nearby, i == 2 ? gone.Token : CancellationToken.None)).ToArray();
            var portrait = manager.GenerateAsync(Ask("portrait"), AssetForgePriority.PlayerFacing, CancellationToken.None);
            painter.Hold.SetResult(true);
            Assert.That(Task.WaitAll(others.Append(first).Append(portrait).ToArray(), 5000));
            Assert.That(painter.Rows.Count, Is.EqualTo(3), string.Join(" | ", painter.Rows.Select(row => string.Join(" ", row))));
            Assert.That(painter.Rows[1], Is.EqualTo(new[] { "portrait/1" }), "somebody waits before it, so it goes alone and before the others");
            Assert.That(painter.Rows[2].Length, Is.EqualTo(4));
            for (int i = 0; i < 4; i++) Assert.That((others[i].Result.RequestId, others[i].Result.ImageBytes[0]), Is.EqualTo(("other" + i, (byte)(i + 10))));
        }

        [Test]
        public void WhoeverLacksOnlyTheFace_ComesBeforeWhoIsBegun()
        {
            var painter = new RowPainter();
            using var manager = new GenerationManager(painter);
            var asked = new List<Task> { manager.GenerateAsync(Ask("first"), AssetForgePriority.Nearby, CancellationToken.None) };
            Assert.That(SpinWait.SpinUntil(() => { lock (painter.Rows) return painter.Rows.Count == 1; }, 5000));
            for (int i = 0; i < 10; i++) asked.Add(manager.GenerateAsync(Ask("new" + i), AssetForgePriority.Nearby, CancellationToken.None));
            asked.Add(manager.GenerateAsync(Ask("face", over: new byte[64 * 96 * 4]), AssetForgePriority.Nearby, CancellationToken.None));
            painter.Hold.SetResult(true);
            Assert.That(Task.WaitAll(asked.ToArray(), 5000));
            Assert.That(painter.Rows.Select(row => row.Length), Is.EqualTo(new[] { 1, 9, 2 }));
            Assert.That(painter.Rows[1], Does.Contain("face/1"));
            Assert.That(painter.Rows[2], Is.EqualTo(new[] { "new8/1", "new9/1" }), "the others keep their order");
        }

        [Test]
        public void OneThatNobodyWantsAnyMore_DoesNotStopTheOthers()
        {
            var painter = new RowPainter();
            using var manager = new GenerationManager(painter);
            var first = manager.GenerateAsync(Ask("first"), AssetForgePriority.Nearby, CancellationToken.None);
            Assert.That(SpinWait.SpinUntil(() => { lock (painter.Rows) return painter.Rows.Count == 1; }, 5000));
            var gone = new CancellationTokenSource();
            var unwanted = manager.GenerateAsync(Ask("a"), AssetForgePriority.Nearby, gone.Token);
            var wanted = manager.GenerateAsync(Ask("b"), AssetForgePriority.Nearby, CancellationToken.None);
            var hold = painter.Hold;
            painter.Hold = new TaskCompletionSource<bool>();
            hold.SetResult(true);
            Assert.That(SpinWait.SpinUntil(() => { lock (painter.Rows) return painter.Rows.Count == 2; }, 5000));
            gone.Cancel();
            Assert.That(() => unwanted.GetAwaiter().GetResult(), Throws.InstanceOf<OperationCanceledException>());
            painter.Hold.SetResult(true);
            Assert.That(wanted.Wait(5000));
            Assert.That(wanted.Result.Success);
            Assert.That(first.Result.Success);
        }

        [Test]
        public async Task AFinishedFigure_HasItsHeadPaintedOver_AndWithoutThatModelItStaysAsItIs()
        {
            var codec = new OnnxPngSpriteImageCodec();
            var png = codec.Encode(new SpriteImageFrame(Wide, High, Boxes(Straight)));
            var painter = new Overpainter();
            foreach (var (source, over) in new[] { ("SDXL Turbo on the graphics card", true), ("Stable Diffusion 1.5 on the processor", false) })
            {
                painter.Asked = null;
                var request = new AssetGenerationRequest("npc_local_x", AssetSubjectKind.Npc, WorldStyle.DarkFantasyGrim, WorldGenre.Survival, "", "hash", 512, 768, 7, "a man", "two men", steps: 4);
                var (figure, face) = await FigureFace.Finish(painter, request, new AssetGenerationResult("npc_local_x", png, "image/png", 1, true, "", source: source), CancellationToken.None);
                Assert.That((painter.Asked != null, face != null), Is.EqualTo((over, over)));
                Assert.That(codec.Decode(figure.ImageBytes).Width, Is.EqualTo(Wide));
                Assert.That(figure.Source, Is.EqualTo(source));
                if (!over) continue;
                Assert.That((painter.Asked.Width, painter.Asked.Prompt, painter.Asked.Over.Length, painter.Asked.Anew), Is.EqualTo((FigureFace.Side, "a man", FigureFace.Side * FigureFace.Side * 4, FigureFace.Anew)));
                Assert.That(codec.Decode(face).Width, Is.EqualTo(FigureFace.Side));
            }
        }

        private sealed class Overpainter : IAssetForge
        {
            public AssetGenerationRequest Asked;
            public bool IsAvailable() => true;
            public Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken end)
            {
                Asked = request;
                return Task.FromResult(new AssetGenerationResult(request.RequestId, new OnnxPngSpriteImageCodec().Encode(new SpriteImageFrame(request.Width, request.Height, request.Over)), "image/png", 1, true, ""));
            }
        }
    }
}
