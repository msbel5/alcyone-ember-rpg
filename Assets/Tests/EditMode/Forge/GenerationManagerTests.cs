using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Forge;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Forge
{
    public sealed class GenerationManagerTests
    {
        [Test]
        public async Task GenerateAsync_ConcurrentCallers_RunSequentially()
        {
            var fake = new SequentialFakeForge();
            using (var manager = new GenerationManager(fake))
            {
                var tasks = new List<Task<AssetGenerationResult>>();
                for (int i = 0; i < 5; i++)
                {
                    tasks.Add(manager.GenerateAsync(Request("seq-" + i), AssetForgePriority.Background, CancellationToken.None));
                }

                var results = await Task.WhenAll(tasks);
                Assert.That(results.Length, Is.EqualTo(5));
                for (int i = 0; i < results.Length; i++)
                {
                    Assert.That(results[i].Success, Is.True);
                }

                Assert.That(fake.MaxActive, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task GenerateAsync_PlayerFacingPreemptsQueuedBackground()
        {
            var fake = new PriorityProbeFakeForge();
            using (var manager = new GenerationManager(fake))
            {
                var bg1 = manager.GenerateAsync(Request("bg-1"), AssetForgePriority.Background, CancellationToken.None);
                Assert.That(fake.WaitForFirstStart(TimeSpan.FromSeconds(2)), Is.True);

                var bg2 = manager.GenerateAsync(Request("bg-2"), AssetForgePriority.Background, CancellationToken.None);
                var bg3 = manager.GenerateAsync(Request("bg-3"), AssetForgePriority.Background, CancellationToken.None);
                var player = manager.GenerateAsync(Request("player"), AssetForgePriority.PlayerFacing, CancellationToken.None);

                fake.ReleaseFirst();

                await Task.WhenAll(bg1, bg2, bg3, player);
                var completionOrder = fake.CompletionOrder;

                Assert.That(IndexOf(completionOrder, "player"), Is.LessThan(IndexOf(completionOrder, "bg-2")));
                Assert.That(IndexOf(completionOrder, "player"), Is.LessThan(IndexOf(completionOrder, "bg-3")));
            }
        }

        [Test]
        public async Task TheSamePictureIsDrawnOnce_AndStopsOnlyWhenTheLastCallerLeaves()
        {
            var fake = new GatedForge();
            using (var manager = new GenerationManager(fake))
            using (var leaves = new CancellationTokenSource())
            using (var leavesToo = new CancellationTokenSource())
            {
                var stays = manager.GenerateAsync(Request("a"), AssetForgePriority.Background, CancellationToken.None);
                await fake.Started("a", 1);
                var gone = manager.GenerateAsync(Request("a"), AssetForgePriority.PlayerFacing, leaves.Token);
                leaves.Cancel();
                Assert.That(async () => await gone, Throws.InstanceOf<OperationCanceledException>());
                Assert.That(fake.Stopped, Is.Empty, "somebody still waits for it");
                fake.Finish("a");
                Assert.That((await stays).Success, Is.True);
                Assert.That(fake.Asked, Is.EqualTo(new[] { "a" }));

                var alone = manager.GenerateAsync(Request("b"), AssetForgePriority.PlayerFacing, leavesToo.Token);
                await fake.Started("b", 1);
                leavesToo.Cancel();
                Assert.That(async () => await alone, Throws.InstanceOf<OperationCanceledException>());
                var after = manager.GenerateAsync(Request("c"), AssetForgePriority.PlayerFacing, CancellationToken.None);
                await fake.Started("c", 1);
                Assert.That(fake.Stopped, Is.EqualTo(new[] { "b" }), "nobody waits for a picture that is still drawn");
                fake.Finish("c");
                await after;
            }
        }

        [Test]
        public async Task AFullQueueDropsDecoration_NeverWhatThePlayerWaitsFor_AndAWaitingPictureCanBeHurried()
        {
            var fake = new GatedForge();
            using (var manager = new GenerationManager(fake))
            {
                var all = new List<Task<AssetGenerationResult>> { manager.GenerateAsync(Request("running"), AssetForgePriority.Background, CancellationToken.None) };
                await fake.Started("running", 1);
                for (int i = 0; i < GenerationManager.MaxWaitingBackground; i++)
                    all.Add(manager.GenerateAsync(Request("far-" + i), AssetForgePriority.Background, CancellationToken.None));
                var dropped = await manager.GenerateAsync(Request("too-many"), AssetForgePriority.Background, CancellationToken.None);
                Assert.That((dropped.Success, dropped.FailureReason), Is.EqualTo((false, "queue_full")));

                all.Add(manager.GenerateAsync(Request("face"), AssetForgePriority.PlayerFacing, CancellationToken.None));
                all.Add(manager.GenerateAsync(Request("far-9"), AssetForgePriority.PlayerFacing, CancellationToken.None));
                fake.FinishAll();
                await Task.WhenAll(all);
                Assert.That(fake.Asked.GetRange(0, 4), Is.EqualTo(new[] { "running", "face", "far-9", "far-0" }));
                Assert.That(fake.Asked, Has.Count.EqualTo(GenerationManager.MaxWaitingBackground + 2), "the hurried one was drawn once");
            }
        }

        [Test]
        public async Task DecorationWaitsWhileItIsHeld_AndAFaceDoesNot()
        {
            bool held = true;
            var fake = new GatedForge();
            fake.FinishAll();
            using (var manager = new GenerationManager(fake, holdBackground: () => Volatile.Read(ref held)))
            {
                var far = manager.GenerateAsync(Request("far"), AssetForgePriority.Background, CancellationToken.None);
                await manager.GenerateAsync(Request("face"), AssetForgePriority.PlayerFacing, CancellationToken.None);
                await Task.Delay(300);
                Assert.That(fake.Asked, Is.EqualTo(new[] { "face" }));
                Volatile.Write(ref held, false);
                Assert.That((await far).Success, Is.True);
            }
        }

        [Test]
        public async Task ClosingStopsTheRunningPicture_AndWaitsForIt()
        {
            var fake = new GatedForge();
            var manager = new GenerationManager(fake);
            var running = manager.GenerateAsync(Request("a"), AssetForgePriority.PlayerFacing, CancellationToken.None);
            var waiting = manager.GenerateAsync(Request("b"), AssetForgePriority.Background, CancellationToken.None);
            await fake.Started("a", 1);
            manager.CancelAll();
            Assert.That(async () => await running, Throws.InstanceOf<OperationCanceledException>());
            Assert.That(async () => await waiting, Throws.InstanceOf<OperationCanceledException>());

            var next = manager.GenerateAsync(Request("c"), AssetForgePriority.PlayerFacing, CancellationToken.None);
            await fake.Started("c", 1);
            manager.Dispose();
            Assert.That(fake.Stopped, Is.EqualTo(new[] { "a", "c" }), "the drawing had ended before Dispose returned");
            Assert.That(async () => await next, Throws.InstanceOf<OperationCanceledException>());
            Assert.That(async () => await manager.GenerateAsync(Request("d"), AssetForgePriority.PlayerFacing, CancellationToken.None),
                Throws.InstanceOf<ObjectDisposedException>());
        }

        private static int IndexOf(IReadOnlyList<string> ordered, string requestId)
        {
            for (int i = 0; i < ordered.Count; i++)
            {
                if (string.Equals(ordered[i], requestId, StringComparison.Ordinal))
                    return i;
            }

            return int.MaxValue;
        }

        private static AssetGenerationRequest Request(string id)
        {
            return new AssetGenerationRequest(
                requestId: id,
                subject: AssetSubjectKind.Item,
                style: WorldStyle.DarkFantasyGrim,
                genre: WorldGenre.PoliticalIntrigue,
                moodKeyword: "grim",
                promptHash: id.PadRight(64, 'h'),
                width: 64,
                height: 64,
                seed: 7,
                prompt: id,
                negativePrompt: string.Empty);
        }

        // Draws until the test says the picture is finished.
        private sealed class GatedForge : IAssetForge
        {
            private readonly HashSet<string> _finished = new HashSet<string>();
            private bool _all;
            public readonly List<string> Asked = new List<string>();
            public readonly List<string> Stopped = new List<string>();

            public bool IsAvailable() => true;
            public void Finish(string id) { lock (_finished) _finished.Add(id); }
            public void FinishAll() { lock (_finished) _all = true; }

            public async Task Started(string id, int times)
            {
                for (int i = 0; i < 400; i++)
                {
                    lock (_finished)
                        if (Asked.FindAll(asked => asked == id).Count >= times) return;
                    await Task.Delay(5);
                }
                Assert.Fail(id + " never started");
            }

            public async Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancel)
            {
                lock (_finished) Asked.Add(request.RequestId);
                while (true)
                {
                    lock (_finished)
                    {
                        if (cancel.IsCancellationRequested) Stopped.Add(request.RequestId);
                        else if (_all || _finished.Contains(request.RequestId)) break;
                    }
                    cancel.ThrowIfCancellationRequested();
                    await Task.Delay(5);
                }
                return new AssetGenerationResult(request.RequestId, new byte[] { 1 }, "image/png", 1, true, string.Empty);
            }
        }

        private sealed class SequentialFakeForge : IAssetForge
        {
            private int _active;
            private int _maxActive;

            public int MaxActive => _maxActive;

            public bool IsAvailable() => true;

            public async Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancellationToken)
            {
                var now = Interlocked.Increment(ref _active);
                if (now != 1)
                {
                    throw new InvalidOperationException("GenerationManager allowed concurrent forge execution.");
                }

                TrySetMax(now);
                try
                {
                    await Task.Delay(40, cancellationToken);
                    return new AssetGenerationResult(request.RequestId, new byte[] { 1 }, "image/png", 1, true, string.Empty);
                }
                finally
                {
                    Interlocked.Decrement(ref _active);
                }
            }

            private void TrySetMax(int candidate)
            {
                while (true)
                {
                    var current = _maxActive;
                    if (candidate <= current) return;
                    if (Interlocked.CompareExchange(ref _maxActive, candidate, current) == current) return;
                }
            }
        }

        private sealed class PriorityProbeFakeForge : IAssetForge
        {
            private readonly ManualResetEventSlim _firstStarted = new ManualResetEventSlim(false);
            private readonly object _gate = new object();
            private readonly List<string> _completionOrder = new List<string>();
            private volatile bool _releaseFirst;
            private int _started;

            public bool IsAvailable() => true;

            public IReadOnlyList<string> CompletionOrder
            {
                get
                {
                    lock (_gate)
                    {
                        return _completionOrder.ToArray();
                    }
                }
            }

            public bool WaitForFirstStart(TimeSpan timeout)
            {
                return _firstStarted.Wait(timeout);
            }

            public void ReleaseFirst()
            {
                _releaseFirst = true;
            }

            public async Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, CancellationToken cancellationToken)
            {
                var started = Interlocked.Increment(ref _started);
                if (started == 1)
                {
                    _firstStarted.Set();
                    while (!_releaseFirst)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        await Task.Delay(5, cancellationToken);
                    }
                }
                else
                {
                    await Task.Delay(10, cancellationToken);
                }

                lock (_gate)
                {
                    _completionOrder.Add(request.RequestId);
                }

                return new AssetGenerationResult(request.RequestId, new byte[] { 2 }, "image/png", 1, true, string.Empty);
            }
        }
    }
}
