using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>Shows what lies about in this place: one object for each heap of the world, and none without one.</summary>
    public sealed class RuntimeLooseItems : MonoBehaviour
    {
        private const float Pause = 0.15f;
        private readonly Dictionary<ItemId, GameObject> _shown = new Dictionary<ItemId, GameObject>();
        private float _next;

        private void Update()
        {
            if (Time.time < _next || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter game)) return;
            _next = Time.time + Pause;
            var here = game.World.LooseItems.Where(loose => loose.Town == game.CurrentSettlementKey).ToList();
            foreach (var gone in _shown.Keys.Where(id => !here.Exists(loose => loose.Item.Id.Equals(id))).ToList())
            {
                Destroy(_shown[gone]);
                _shown.Remove(gone);
            }
            foreach (var loose in here)
            {
                if (!_shown.TryGetValue(loose.Item.Id, out var thing)) _shown.Add(loose.Item.Id, thing = Lay(loose));
                if (LanternRules.IsLantern(loose.Item)) thing.GetComponentInChildren<RuntimeLantern>(true).Burns = LanternRules.Burns(game.World, loose);
            }
        }

        private GameObject Lay(LooseItem loose)
        {
            var thing = new GameObject("LooseItem");
            thing.transform.SetParent(transform, worldPositionStays: false);
            var spot = transform.TransformPoint(new Vector3(loose.X, loose.Y, loose.Z));
            // On whatever is under it: the boards, the street, the top of a table.
            if (Physics.Raycast(spot + Vector3.up * 0.4f, Vector3.down, out var hit, 3f, ~(1 << 2), QueryTriggerInteraction.Ignore)) spot = hit.point;
            thing.transform.position = spot;
            var goods = RuntimeGoods.Build(thing.transform, loose.Item.TemplateId);
            if (LanternRules.IsLantern(loose.Item)) RuntimeLantern.On(goods.transform);
            thing.AddComponent<RuntimeLooseItem>().Id = loose.Item.Id;
            return thing;
        }
    }

    /// <summary>A heap on the ground as the interact key finds it.</summary>
    public sealed class RuntimeLooseItem : InteractProp
    {
        public ItemId Id { get; internal set; }

        private static DomainSimulationAdapter Game => EmberDomainAdapterLocator.Current as DomainSimulationAdapter;
        private LooseItem Item => Game?.World.LooseItems.Find(loose => loose.Item.Id.Equals(Id));

        public override string Prompt => Item is { } loose ? "Take " + (loose.Item.Quantity > 1 ? loose.Item.Quantity + " " : "the ") + loose.Item.DisplayName.ToLowerInvariant() : string.Empty;
        public override bool KnowsItsWalls => true;

        public override bool InReach(Vector3 player) => Item is { } loose && Game.Hands is { } at && LooseItemRules.IsInReach(at, loose);

        public override void Use()
        {
            if (Item is { } loose) RuntimeThing.Do(new DeedCommand(Deed.Take, default, Id, loose.Item.Quantity));
        }
    }
}
