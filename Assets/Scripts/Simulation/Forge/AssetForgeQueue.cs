using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Forge;

namespace EmberCrpg.Simulation.Forge
{
    public enum AssetForgePriority
    {
        PlayerFacing = 0,
        Nearby = 1,
        Background = 2,
    }

    public sealed class AssetForgeQueue
    {
        private readonly int _capacity;
        private readonly Queue<AssetGenerationRequest>[] _queues =
        {
            new Queue<AssetGenerationRequest>(),
            new Queue<AssetGenerationRequest>(),
            new Queue<AssetGenerationRequest>(),
        };
        private readonly SemaphoreSlim _items = new SemaphoreSlim(0);
        private readonly SemaphoreSlim _slots;
        private readonly object _gate = new object();
        private int _count;

        public AssetForgeQueue(int capacity)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            _capacity = capacity;
            _slots = new SemaphoreSlim(capacity);
        }

        public int Count
        {
            get { lock (_gate) return _count; }
        }

        public async Task EnqueueAsync(AssetGenerationRequest request, AssetForgePriority priority, CancellationToken cancellationToken)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            await _slots.WaitAsync(cancellationToken).ConfigureAwait(false);
            lock (_gate)
            {
                _queues[(int)priority].Enqueue(request);
                _count++;
            }
            _items.Release();
        }

        /// <summary>The most urgent request. Decoration stays in the queue while <paramref name="holdBackground"/> says so,
        /// and everything does while <paramref name="hasRoom"/> says no.</summary>
        public async Task<AssetGenerationRequest> DequeueAsync(CancellationToken cancellationToken, Func<bool> holdBackground = null, Func<bool> hasRoom = null)
        {
            while (true)
            {
                await _items.WaitAsync(cancellationToken).ConfigureAwait(false);
                if (hasRoom != null && !hasRoom())
                {
                    _items.Release();
                    await Task.Delay(500, cancellationToken).ConfigureAwait(false);
                    continue;
                }
                lock (_gate)
                {
                    int first = Array.FindIndex(_queues, queue => queue.Count > 0);
                    if (first < (int)AssetForgePriority.Background || holdBackground == null || !holdBackground())
                    {
                        _count--;
                        _slots.Release();
                        return _queues[first].Dequeue();
                    }
                }
                _items.Release();
                await Task.Delay(200, cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>Whoever else waits just as urgently, to be painted in one go with the first. What is only painted over comes before what is
        /// begun: somebody who lacks nothing but the face is nearly there.</summary>
        public List<AssetGenerationRequest> TakeMore(AssetForgePriority priority, int most)
        {
            var more = new List<AssetGenerationRequest>();
            lock (_gate)
            {
                var waiting = new List<AssetGenerationRequest>(_queues[(int)priority]);
                while (more.Count < most && waiting.Count > 0 && _items.Wait(0))
                {
                    int next = Math.Max(0, waiting.FindIndex(request => request.Over != null));
                    more.Add(waiting[next]);
                    waiting.RemoveAt(next);
                    _count--;
                    _slots.Release();
                }
                _queues[(int)priority] = new Queue<AssetGenerationRequest>(waiting);
            }
            return more;
        }
    }
}
