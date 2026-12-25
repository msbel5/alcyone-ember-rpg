using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;

// Design note:
// NpcMemoryStore owns the deterministic collection of per-NPC ActorMemory objects.
// Inputs: stable NPC actor ids and memory replacement during save/load.
// Outputs: sorted saveable memory records and lazy lookup for simulation services.
// Bible reference: ARCHITECTURE.md GetNpcMemory(npc) and ActorMemory serialization.
namespace EmberCrpg.Domain.Memory
{
    /// <summary>World-level lookup for persistent NPC memory.</summary>
    public sealed class NpcMemoryStore
    {
        private readonly Dictionary<ulong, ActorMemory> _memories = new Dictionary<ulong, ActorMemory>();

        public IReadOnlyCollection<ActorMemory> Memories => _memories.Values;

        /// <summary>Those who saw a crime since somebody last asked for them. Never saved.</summary>
        public List<ActorId> NewWitnesses { get; } = new List<ActorId>();

        public ActorMemory GetOrCreate(ActorId actorId)
        {
            if (!_memories.TryGetValue(actorId.Value, out var memory))
            {
                memory = new ActorMemory(actorId) { Store = this };
                _memories.Add(actorId.Value, memory);
            }

            return memory;
        }

        public bool TryGet(ActorId actorId, out ActorMemory memory)
        {
            return _memories.TryGetValue(actorId.Value, out memory);
        }

        public void Forget(ActorId actorId) => _memories.Remove(actorId.Value);

        public IReadOnlyList<ActorMemory> GetAllSorted()
        {
            return _memories.Values.OrderBy(memory => memory.ActorId.Value).ToArray();
        }

        public void ReplaceAll(IEnumerable<ActorMemory> memories)
        {
            _memories.Clear();
            if (memories == null)
                return;

            foreach (var memory in memories)
            {
                if (memory == null) continue;
                memory.Store = this;
                _memories[memory.ActorId.Value] = memory;
            }
        }
    }
}
