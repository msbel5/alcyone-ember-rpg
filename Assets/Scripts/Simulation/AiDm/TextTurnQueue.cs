using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using EmberCrpg.Domain.AiDm;

namespace EmberCrpg.Simulation.AiDm
{
    /// <summary>What the player waits for goes first; atmosphere is the first thing to be dropped.</summary>
    public enum TextTurn { Player = 0, Atmosphere = 1 }

    /// <summary>
    /// One text request at a time. A request that nobody waits for any more is never sent, so quick topic
    /// changes, a closed window or a loaded game cost no extra call.
    /// </summary>
    public sealed class TextTurnQueue
    {
        public const int MaxWaiting = 4;

        private readonly object _gate = new object();
        private readonly List<(TextTurn Kind, long Order)> _waiting = new List<(TextTurn, long)>();
        private long _order;
        private TextTurn? _running;

        /// <summary>The player is waiting for a line right now.</summary>
        public bool PlayerWaits
        {
            get { lock (_gate) return _running == TextTurn.Player || _waiting.Any(turn => turn.Kind == TextTurn.Player); }
        }

        /// <summary>Blocks the calling WORKER thread until it is this request's turn. Returns an empty reply
        /// without calling the provider when <paramref name="wanted"/> turned false in the meantime.</summary>
        public LlmResponse Run(TextTurn kind, Func<bool> wanted, Func<LlmResponse> call)
        {
            lock (_gate)
            {
                if (kind == TextTurn.Atmosphere && _waiting.Count >= MaxWaiting) return Nothing();
                var me = (Kind: kind, Order: _order++);
                _waiting.Add(me);
                // A request can lose its reader without anybody pulsing, so look again now and then.
                while (wanted() && (_running != null || _waiting.Min() != me)) Monitor.Wait(_gate, 250);
                _waiting.Remove(me);
                if (!wanted())
                {
                    Monitor.PulseAll(_gate); // whoever waited behind this one may be next
                    return Nothing();
                }
                _running = kind;
            }
            try { return call(); }
            finally
            {
                lock (_gate)
                {
                    _running = null;
                    Monitor.PulseAll(_gate);
                }
            }
        }

        private static LlmResponse Nothing() => new LlmResponse(string.Empty, null, 0);
    }
}
