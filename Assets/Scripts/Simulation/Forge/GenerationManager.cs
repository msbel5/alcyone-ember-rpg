using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// One picture at a time, the most urgent first. Asking twice for the same picture draws it once, and a
    /// picture nobody waits for any more is stopped.
    /// </summary>
    public sealed class GenerationManager : IDisposable
    {
        /// <summary>Decoration beyond this many waiting pictures is refused. Its owner may ask again later.</summary>
        public const int MaxWaitingBackground = 16;

        // Three people with three tries each. More at once would be quicker still, but a portrait somebody waits for has to wait for all of them.
        private const int RowOfNearby = 9;

        private readonly IAssetForge _forge;
        private readonly IResourceProbe _resourceProbe;
        private readonly Func<bool> _holdBackground, _hasRoom;
        private readonly AssetForgeQueue _queue;
        private readonly Dictionary<string, Job> _jobs = new Dictionary<string, Job>(); // waiting and running
        private readonly object _gate = new object();
        private readonly CancellationTokenSource _closed = new CancellationTokenSource();
        private readonly Task _worker;

        // ONE generation at a time is enforced by the SINGLE worker loop below (the hard invariant — never
        // run two heavy gens at once / OOM the GPU). `maxPending` is the queue's BACKPRESSURE (how many
        // requests may sit queued), NOT a concurrency limit: it must be large enough to hold all pending
        // requests so the queue can order them by priority (PlayerFacing first). A value of 1 here would let
        // only one request sit in the queue, forcing the rest to block on enqueue and race for the freed
        // slot in undefined order — which breaks priority preemption.
        public GenerationManager(IAssetForge forge, int maxPending = 4096, IResourceProbe resourceProbe = null, Func<bool> holdBackground = null, Func<bool> hasRoom = null)
        {
            if (forge == null) throw new ArgumentNullException(nameof(forge));
            if (maxPending <= 0) throw new ArgumentOutOfRangeException(nameof(maxPending));

            _forge = forge;
            _resourceProbe = resourceProbe ?? new NullResourceProbe();
            _holdBackground = holdBackground;
            _hasRoom = hasRoom; // while it says no, every request stays where it is, once
            _queue = new AssetForgeQueue(maxPending);
            _worker = Task.Run(WorkAsync);
        }

        public async Task<AssetGenerationResult> GenerateAsync(AssetGenerationRequest request, AssetForgePriority priority, CancellationToken ct)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            ct.ThrowIfCancellationRequested();

            Job job;
            lock (_gate)
            {
                if (_closed.IsCancellationRequested) throw new ObjectDisposedException(nameof(GenerationManager));

                string key = KeyOf(request);
                bool known = _jobs.TryGetValue(key, out job);
                if (!known)
                {
                    if (priority == AssetForgePriority.Background
                        && _jobs.Values.Count(j => !j.Running && j.Priority == AssetForgePriority.Background) >= MaxWaitingBackground)
                        return AssetGenerationResult.Failed(request.RequestId, "queue_full");
                    _jobs[key] = job = new Job(key, request);
                }
                if (!known || !job.Running && priority < job.Priority)
                {
                    // A hurried job stands in the queue twice. Whoever comes second finds it running or gone.
                    job.Priority = priority;
                    _ = _queue.EnqueueAsync(request, priority, job.Stop.Token);
                }
                job.Callers++;
            }

            var gaveUp = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using (ct.Register(() => gaveUp.TrySetResult(true)))
                await Task.WhenAny(job.Done.Task, gaveUp.Task).ConfigureAwait(false);

            bool unwanted;
            lock (_gate)
            {
                unwanted = --job.Callers == 0 && !job.Done.Task.IsCompleted;
                if (unwanted) Forget(job);
            }
            if (unwanted) job.Stop.Cancel();
            if (!job.Done.Task.IsCompleted) throw new OperationCanceledException(ct);
            return await job.Done.Task.ConfigureAwait(false);
        }

        /// <summary>The picture channel went elsewhere: everything waiting or running is called off.</summary>
        public void CancelAll()
        {
            List<Job> jobs;
            lock (_gate)
            {
                jobs = _jobs.Values.ToList();
                _jobs.Clear();
            }
            foreach (var job in jobs)
            {
                job.Done.TrySetCanceled();
                job.Stop.Cancel();
            }
        }

        public void Dispose()
        {
            if (_closed.IsCancellationRequested) return;
            _closed.Cancel();
            CancelAll();
            // The running picture stops at its next step and gives its own model back. One step can take
            // seconds; whatever is still going on after this wait is left to the closing process.
            _worker.Wait(TimeSpan.FromSeconds(10));
        }

        private async Task WorkAsync()
        {
            while (true)
            {
                var jobs = new List<Job>();
                try
                {
                    Start(await _queue.DequeueAsync(_closed.Token, _holdBackground, _hasRoom).ConfigureAwait(false), jobs);
                    if (jobs.Count > 0 && jobs[0].Priority == AssetForgePriority.Nearby && _forge is ISeriesForge)
                        foreach (var request in _queue.TakeMore(AssetForgePriority.Nearby, RowOfNearby - 1)) Start(request, jobs);
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                if (jobs.Count == 0) continue;

                AssetGenerationResult[] results = null;
                Exception failure = null;
                // It is stopped when nobody wants any of them.
                int wanted = jobs.Count;
                using (var stop = new CancellationTokenSource())
                {
                    var asks = jobs.Select(job => job.Stop.Token.Register(() => { if (Interlocked.Decrement(ref wanted) == 0) stop.Cancel(); })).ToList();
                    try
                    {
                        var requests = jobs.Select(job => ApplyResourceGuard(job.Request)).ToList();
                        results = jobs.Count > 1 ? await ((ISeriesForge)_forge).GenerateAsync(requests, stop.Token).ConfigureAwait(false)
                            : new[] { await _forge.GenerateAsync(requests[0], stop.Token).ConfigureAwait(false) };
                    }
                    catch (Exception ex)
                    {
                        failure = ex;
                    }
                    foreach (var ask in asks) ask.Dispose();
                }

                for (int i = 0; i < jobs.Count; i++)
                {
                    var job = jobs[i];
                    if (failure == null && results[i]?.FailureReason == PictureRoom.TooLittle && _hasRoom != null)
                    {
                        lock (_gate)
                        {
                            job.Running = false; // whoever waits for it goes on waiting
                            if (_jobs.ContainsKey(job.Key)) _ = _queue.EnqueueAsync(job.Request, job.Priority, job.Stop.Token);
                        }
                        continue;
                    }
                    lock (_gate) Forget(job);
                    if (failure == null) job.Done.TrySetResult(results[i]);
                    else if (failure is OperationCanceledException) job.Done.TrySetCanceled();
                    else job.Done.TrySetException(failure);
                }
            }
        }

        // A hurried request stands in the queue twice. Whoever comes second finds it running or gone.
        private void Start(AssetGenerationRequest request, List<Job> jobs)
        {
            lock (_gate)
            {
                if (!_jobs.TryGetValue(KeyOf(request), out var job) || job.Running) return;
                job.Running = true;
                jobs.Add(job);
            }
        }

        private void Forget(Job job)
        {
            if (_jobs.TryGetValue(job.Key, out var current) && ReferenceEquals(current, job)) _jobs.Remove(job.Key);
        }

        private static string KeyOf(AssetGenerationRequest request)
        {
            return string.Join("|", request.RequestId, request.PromptHash, request.Seed, request.Width, request.Height,
                request.Steps, request.ModelHint);
        }

        private AssetGenerationRequest ApplyResourceGuard(AssetGenerationRequest request)
        {
            var requiredVideoMemoryMb = EstimateRequiredVideoMemoryMb(request.Width, request.Height);
            var availableVideoMemoryMb = _resourceProbe.AvailableVideoMemoryMb();
            var isLargerThan512 = request.Width > 512 || request.Height > 512;
            if (availableVideoMemoryMb >= requiredVideoMemoryMb || !isLargerThan512)
            {
                return request;
            }

            // Resource guard decision: downscale heavy requests before forge execution to reduce OOM risk.
            return request.With(request.Seed, 512, 512);
        }

        private static long EstimateRequiredVideoMemoryMb(int width, int height)
        {
            var pixels = (long)width * height;
            return pixels <= 0 ? 1 : pixels / 256;
        }

        private sealed class Job
        {
            public Job(string key, AssetGenerationRequest request)
            {
                Key = key;
                Request = request;
            }

            public readonly string Key;
            public readonly AssetGenerationRequest Request;
            public readonly CancellationTokenSource Stop = new CancellationTokenSource();
            public readonly TaskCompletionSource<AssetGenerationResult> Done =
                new TaskCompletionSource<AssetGenerationResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            public AssetForgePriority Priority;
            public int Callers;
            public bool Running;
        }
    }
}
