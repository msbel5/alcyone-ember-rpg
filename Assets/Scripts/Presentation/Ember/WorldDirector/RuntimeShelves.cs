using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// The shelves of a house in which something is sold, and on them one piece of each kind that is really in stock. A kind
    /// that is sold out or stolen is gone from the board, and nothing is put there because the scene is built anew.
    /// </summary>
    public sealed class RuntimeShelves : MonoBehaviour
    {
        private const float Pause = 0.25f, Near = 24f;

        private readonly Dictionary<(int Shelf, int Slot), (ItemId Item, GameObject Thing)> _laid = new Dictionary<(int, int), (ItemId, GameObject)>();
        private BuildingPlacement _house;
        private List<ShopShelf> _shelves;
        private int _index;
        private float _next;

        internal static void Hang(Transform root, BuildingPlacement house, int index)
        {
            var shelves = ShopShelves.Of(house);
            var boards = new RuntimeBoxBatch();
            var wood = RuntimeMaterialPalette.Solid(new Color(0.40f, 0.28f, 0.16f));
            foreach (var shelf in shelves)
                for (int board = 0; board < shelf.Boards; board++)
                {
                    var (x, z) = HouseShape.Place(house, shelf.Depth, shelf.Side);
                    var size = house.DoorX != 0 ? new Vector3(ShopShelves.Deep, 0.03f, shelf.Width) : new Vector3(shelf.Width, 0.03f, ShopShelves.Deep);
                    boards.Add("ShelfBoard", new Vector3(x, shelf.Lowest + board * ShopShelves.BoardStep - 0.015f, z), size, wood, solid: false);
                }
            boards.Build(root);
            var view = root.gameObject.AddComponent<RuntimeShelves>();
            view._house = house;
            view._shelves = shelves;
            view._index = index;
        }

        private void Update()
        {
            if (Time.time < _next || !(EmberDomainAdapterLocator.Current is DomainSimulationAdapter game) || game.Town == null) return;
            _next = Time.time + Pause;
            var player = UnityEngine.Camera.main;
            if (player == null || (player.transform.position - transform.position).sqrMagnitude > Near * Near) return;
            var seen = new HashSet<(int, int)>();
            for (int which = 0; which < 2; which++)
            {
                var shop = game.CounterIn(_index, which);
                if (shop == null) continue;
                foreach (var (shelf, slot, item) in ShopShelves.Laid(shop, _shelves, which))
                {
                    var place = (shelf.Number, slot);
                    seen.Add(place);
                    if (_laid.TryGetValue(place, out var there) && there.Item.Equals(item.Id)) continue;
                    if (there.Thing != null) Destroy(there.Thing);
                    _laid[place] = (item.Id, Lay(game, shelf, slot, shop, item));
                }
            }
            foreach (var gone in _laid.Keys.Where(place => !seen.Contains(place)).ToList())
            {
                Destroy(_laid[gone].Thing);
                _laid.Remove(gone);
            }
        }

        private GameObject Lay(DomainSimulationAdapter game, ShopShelf shelf, int slot, Shop shop, EmberCrpg.Domain.Inventory.InventoryItem item)
        {
            int along = slot % shelf.PerBoard, board = slot / shelf.PerBoard;
            float side = shelf.Side + (along - (shelf.PerBoard - 1) / 2f) * ShopShelves.Step;
            var (x, z) = HouseShape.Place(_house, shelf.Depth, side);
            var thing = new GameObject("ShelfItem");
            thing.transform.SetParent(transform, worldPositionStays: false);
            thing.transform.localPosition = new Vector3(x, shelf.Lowest + board * ShopShelves.BoardStep, z);
            var (inX, inZ) = HouseShape.Place(_house, shelf.Inward, 0f);
            thing.transform.localRotation = Quaternion.LookRotation(new Vector3(inX, 0f, inZ));
            RuntimeGoods.Build(thing.transform, item.TemplateId);
            thing.AddComponent<RuntimeShelfItem>().Offer(new FixtureId(game.Town.Town.Value, _house.Address, FixtureKind.Shelf, shelf.Number), shop.Keeper, item.Id);
            return thing;
        }
    }

    /// <summary>One kind of wares on a shelf. The key buys it at the counter, the other way is not to pay.</summary>
    public sealed class RuntimeShelfItem : InteractProp
    {
        private FixtureId _shelf;
        private ActorId _keeper;

        public ItemId Item { get; private set; }

        internal void Offer(FixtureId shelf, ActorId keeper, ItemId item)
        {
            _shelf = shelf;
            _keeper = keeper;
            Item = item;
        }

        private static DomainSimulationAdapter Game => EmberDomainAdapterLocator.Current as DomainSimulationAdapter;

        public override string Prompt => Game?.LabelOf(_keeper, Item) ?? string.Empty;
        public override string Obstacle => Game != null && !Game.CanTradeWith(_keeper, out var refusal) ? (Game.LabelOf(_keeper, Item) + ". " + refusal) : null;
        public override bool HasMore => true;
        public override bool KnowsItsWalls => true;
        public override bool NeedsAim => true;

        public override bool InReach(Vector3 player) => Game != null && Game.Reaches(_shelf);

        public override void Use()
        {
            Game.ChooseTrader(_keeper.Value);
            UI.InGame.Screens.TradeView.Look(Item);
            ScreenRequestSignal.Request("trade");
        }

        public override void ShowMore() => RuntimeThing.Do(new DeedCommand(Deed.Take, _shelf, Item));
    }
}
