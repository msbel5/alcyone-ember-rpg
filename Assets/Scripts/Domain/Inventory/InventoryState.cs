using System.Collections.Generic;
using System.Linq;

// Design note:
// InventoryState owns the deterministic backpack and keeps equipment item identity unmerged.
// Inputs: item add/remove/equipment lookup requests from pure simulation services.
// Outputs: bounded inventory state suitable for combat, pickup, equipment, and save/load tests.
// Bible reference: ARCHITECTURE.md inventory kernel, PRD FR-05, Sprint 4 Phase 4.
namespace EmberCrpg.Domain.Inventory
{
    /// <summary>Mutable inventory state with stack merge support and fixed capacity.</summary>
    public sealed class InventoryState
    {
        private readonly List<InventoryItem> _items = new List<InventoryItem>();

        public InventoryState(int capacity)
        {
            Capacity = capacity;
        }

        public int Capacity { get; }
        public IReadOnlyList<InventoryItem> Items => _items;
        public bool IsFull => _items.Count >= Capacity;

        public bool TryAdd(InventoryItem item)
        {
            var existing = _items.FirstOrDefault(item.StacksWith);
            if (existing != null)
            {
                existing.AddQuantity(item.Quantity);
                return true;
            }

            if (IsFull)
                return false;

            _items.Add(item.Clone());
            return true;
        }

        /// <summary>True when <see cref="TryAdd"/> would take the item.</summary>
        public bool HasRoomFor(InventoryItem item)
            => !IsFull || _items.Any(item.StacksWith);

        /// <summary>Takes from this very item, not from the first one of its kind.</summary>
        public bool TryRemove(EmberCrpg.Domain.Core.ItemId itemId, int quantity)
        {
            var held = FindById(itemId);
            if (held == null || quantity <= 0 || held.Quantity < quantity) return false;
            held.RemoveQuantity(quantity);
            if (held.Quantity == 0) _items.Remove(held);
            return true;
        }

        public bool TryRemove(string templateId, int quantity, EquipmentState equipment = null)
        {
            // Codex audit (second pass A-P2): non-positive quantities used to
            // no-op but return true, lying to callers about a "successful"
            // removal of 0 / negative units. Reject explicitly.
            if (quantity <= 0) return false;
            var existing = _items.FirstOrDefault(candidate => candidate.TemplateId == templateId);
            if (existing == null || existing.Quantity < quantity)
                return false;
            if (equipment != null && equipment.IsEquipped(existing.Id) && quantity >= existing.Quantity)
                return false;

            existing.RemoveQuantity(quantity);
            if (existing.Quantity == 0)
                _items.Remove(existing);

            return true;
        }

        public bool TryRemoveStackable(string templateId, int quantity)
        {
            // Codex audit (second pass A-P2): mirror the TryRemove guard.
            if (quantity <= 0) return false;
            // One's own first, then what belongs to others: they lie in heaps of their own.
            var heaps = _items.Where(candidate => !candidate.IsEquipment && candidate.TemplateId == templateId).OrderBy(heap => heap.Owner.Value).ToList();
            if (heaps.Sum(heap => (long)heap.Quantity) < quantity)
                return false;

            foreach (var heap in heaps)
            {
                int part = System.Math.Min(quantity, heap.Quantity);
                heap.RemoveQuantity(part);
                if (heap.Quantity == 0) _items.Remove(heap);
                quantity -= part;
                if (quantity == 0) break;
            }

            return true;
        }

        public bool Contains(string templateId)
        {
            return _items.Any(candidate => candidate.TemplateId == templateId);
        }

        public InventoryItem FindById(EmberCrpg.Domain.Core.ItemId itemId)
        {
            return _items.FirstOrDefault(candidate => candidate.Id == itemId);
        }

        public InventoryItem FindFirstEquipment(EquipmentSlot slot)
        {
            return _items.FirstOrDefault(candidate => candidate.EquipmentSlot == slot);
        }

        public InventoryState Clone()
        {
            var clone = new InventoryState(Capacity);
            foreach (var item in _items)
                clone.TryAdd(item.Clone());
            return clone;
        }

        /// <summary>Every heap under the number this gives it, in its place. Only for <see cref="World.ItemNumbers"/>.</summary>
        internal void Renumber(System.Func<InventoryItem, EmberCrpg.Domain.Core.ItemId> number)
        {
            for (int i = 0; i < _items.Count; i++)
                if (number(_items[i]) is var id && !id.Equals(_items[i].Id)) _items[i] = _items[i].Part(id, _items[i].Quantity, _items[i].Owner);
        }
    }
}
