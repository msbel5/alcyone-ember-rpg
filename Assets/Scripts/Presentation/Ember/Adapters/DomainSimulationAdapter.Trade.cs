using System;
using System.Collections.Generic;
using EmberCrpg.Data.Content;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter : ITradeSource, ITradeCommandSink
    {
        private readonly SettlementTradeService _tradeService = new SettlementTradeService();

        private ActorId _chosenTrader;

        public void ChooseTrader(ulong actorId) => _chosenTrader = new ActorId(actorId);

        /// <summary>Only somebody with wares of their own trades. The rest of the town are customers too.</summary>
        public ulong TraderId => Speaker is ActorRecord speaker && speaker.IsAlive && TradeRank(speaker) is 0 or OnTheirWagon ? speaker.Id.Value : 0UL;

        /// <summary>The counter of whoever the player trades with, or null when nobody here does.</summary>
        private EmberCrpg.Domain.World.Shop CounterOf(ActorRecord trader)
            => trader == null ? null : ShopRules.Of(_world, CounterKey(trader), trader, UsualGoods());

        // Who drives a wagon has their counter on it, wherever it stands, and no town puts anything on it.
        private ulong CounterKey(ActorRecord trader) => WagonDrivers.IsDriver(trader.Id) ? WagonDrivers.Road : CurrentSettlementKey;
        private EmberCrpg.Domain.Core.SiteId StoreBehind(ActorRecord trader) => trader == null || WagonDrivers.IsDriver(trader.Id) ? default : SettlementSiteId(CurrentSettlementOrStart);

        /// <summary>Close enough to hand something over, and awake. Asked when the page opens and again for each trade.</summary>
        private bool IsAtTheCounter(ActorRecord trader, out string refusal)
        {
            refusal = trader == null ? "Nobody here has anything to sell." : !trader.IsAlive ? trader.Name + " is dead."
                : trader.ActionState.CurrentAction == ActorActionType.Sleep ? trader.Name + " is asleep. Come back in the morning."
                : trader.Position.ChebyshevDistanceTo(PlayerCombatPosition(_world.Actors.FirstByRole(ActorRole.Player))) > CounterCells ? "Step up to " + trader.Name + " first." : null;
            return refusal == null;
        }

        private const int CounterCells = 6;

        /// <summary>The counter of the first or second trader of a house, or null.</summary>
        public EmberCrpg.Domain.World.Shop CounterIn(int house, int which)
        {
            var traders = EmberCrpg.Simulation.Interaction.ShopShelves.TradersOf(_world, Town, house);
            return which < traders.Count ? ShopRules.Find(_world, CurrentSettlementKey, traders[which].Id) : null;
        }

        // Before anybody looks: what stands on a shelf is there because the trader has it, not because it is seen.
        private void OpenTheCounters()
        {
            ShopRules.MoveTheOldTill(_world);
            for (int house = 0; Town != null && house < Town.Plan.Buildings.Count; house++)
                if (Town.Plan.HasCounter(house))
                    foreach (var trader in EmberCrpg.Simulation.Interaction.ShopShelves.TradersOf(_world, Town, house)) CounterOf(trader);
        }

        /// <summary>What the player reads on a shelf: "Candle · 15 left · 1 gp each".</summary>
        public string LabelOf(ActorId keeper, ItemId item)
        {
            var heap = ShopRules.Find(_world, CurrentSettlementKey, keeper)?.Stock.FindById(item);
            return heap == null ? string.Empty : $"{heap.DisplayName} · {heap.Quantity} left · {PriceOf(heap.TemplateId, buys: true)} gp each";
        }

        public bool CanTradeWith(ActorId keeper, out string refusal)
            => IsAtTheCounter(_world.Actors.TryGet(keeper, out var trader) ? trader : null, out refusal);

        public TradeLedgerState ReadTradeState()
        {
            var trader = Trader();
            var pack = _world.PlayerInventory;
            var shop = CounterOf(trader);
            var shelf = shop?.Stock;
            return new TradeLedgerState(
                trader?.Name ?? "The shop",
                ResolveStartingSettlementName() ?? string.Empty,
                _world.PlayerGold,
                shop?.Gold ?? 0,
                BuildTradeRows(shelf, isSellSide: false, StoreBehind(trader)),
                BuildTradeRows(pack, isSellSide: true, StoreBehind(trader)),
                pack?.Items.Count ?? 0, pack?.Capacity ?? 0, shelf?.Items.Count ?? 0, shelf?.Capacity ?? 0);
        }

        public TradeActionResult ExecuteTrade(TradeActionRequest request)
        {
            bool buys = request.Kind == TradeActionKind.Buy;
            int price = PriceOf(request.TemplateId, buys);
            if (price <= 0)
                return new TradeActionResult(false, "That item has no trade value yet.");
            if (request.UnitPrice > 0 && request.UnitPrice != price)
                return new TradeActionResult(false, $"The price is {price} gp now, not {request.UnitPrice}. Look again before you agree.");

            var trader = Trader();
            if (!IsAtTheCounter(trader, out var refusal)) return new TradeActionResult(false, refusal);
            var here = StoreBehind(trader);
            var item = new ItemId(request.ItemId);
            var shop = CounterOf(trader);
            var result = buys
                ? _tradeService.TryBuy(_world, request.TemplateId, price, request.Quantity, item, here, shop)
                : _tradeService.TrySell(_world, request.TemplateId, price, request.Quantity, item, here, shop);
            ShopLog.Info($"action={request.Kind} actor={trader.Id.Value} item={request.TemplateId} quantity={request.Quantity} price={price} result={(result.Success ? "done" : "denied")} till={shop.Gold} purse={_world.PlayerGold} tick={_world.Time.TotalMinutes}");
            if (result.Success) EmberCrpg.Simulation.Overland.RoadEvents.Traded(_world, trader.Id);
            if (result.Success && _world.Actors.FirstByRole(ActorRole.Player) is ActorRecord player)
                _world.NpcMemory?.GetOrCreate(trader.Id).RecordEvent(new InteractionEvent(_world.Time, ActorMemoryEventTypes.TradedWith,
                    player.Id, buys ? "bought" : "sold", request.TemplateId, request.Quantity, trader.Position));
            return new TradeActionResult(result.Success, result.Message);
        }

        private TradeItemRow[] BuildTradeRows(InventoryState inventory, bool isSellSide, EmberCrpg.Domain.Core.SiteId town)
        {
            var rows = new List<TradeItemRow>();
            var shown = new HashSet<string>(StringComparer.Ordinal);
            if (inventory != null)
                foreach (var item in inventory.Items)
                {
                    if (item == null) continue;
                    bool equipped = item.IsEquipment && _world.PlayerEquipment != null && _world.PlayerEquipment.IsEquipped(item.Id);
                    // The town's own goods stand on the same shelf, as one row and as the same units.
                    int extra = !isSellSide && shown.Add(item.TemplateId) ? SettlementTradeService.TownStock(_world, town, item.TemplateId) : 0;
                    Add(item.TemplateId, item.DisplayName, item.Quantity + extra, equipped, item.Id.Value);
                }
            if (!isSellSide)
                foreach (var tag in SettlementTradeService.TownGoods)
                    if (!shown.Contains(tag) && SettlementTradeService.TownStock(_world, town, tag) is int stock && stock > 0)
                        Add(tag, null, stock, false, 0UL);
            rows.Sort(CompareTradeRows);
            return rows.ToArray();

            void Add(string templateId, string name, int quantity, bool equipped, ulong itemId)
            {
                int price = PriceOf(templateId, !isSellSide);
                if (price <= 0 && !isSellSide) return; // nobody can name a price for it, so it is not for sale
                var meta = ResolveTradeMeta(templateId, name);
                rows.Add(new TradeItemRow(templateId, meta.DisplayName, HumanizeToken(meta.Category), quantity, price,
                    price > 0 && (isSellSide || _world.PlayerGold >= price), equipped, itemId));
            }
        }

        /// <summary>What one unit costs the player, or what they get for it. 0 when it has no market.</summary>
        private int PriceOf(string templateId, bool buys)
        {
            int basis = MarketPrice(templateId, SettlementSiteId(CurrentSettlementOrStart));
            if (basis <= 0) return 0;
            int presence = _world?.Actors?.FirstByRole(ActorRole.Player)?.Stats.Pre ?? 50;
            if (!buys) return _tradeService.ComputeSellPrice(basis, presence);
            // F23: a good name moves prices, reputation 5 and more buys 10% cheaper.
            if ((_world?.PlayerReputation ?? 0) >= 5) basis = Math.Max(1, basis * 90 / 100);
            return Math.Max(_tradeService.ComputeBuyPrice(basis, presence), _tradeService.ComputeSellPrice(basis, presence) + 1);
        }

        /// <summary>What one unit is worth in that town, whoever asks. The town's own market moves its price every day, scarce goods up
        /// and plentiful ones down, but never past half or double: nobody pays more, they would wait for the next caravan.</summary>
        private int MarketPrice(string templateId, EmberCrpg.Domain.Core.SiteId town)
        {
            var basePrice = ResolveTradeMeta(templateId).BasePrice;
            if (basePrice <= 0) return 0;
            int live = _world?.Prices?.GetPrice(town, templateId) ?? 0;
            return live > 0 ? Math.Max((basePrice + 1) / 2, Math.Min(basePrice * 2, live)) : basePrice;
        }

        /// <summary>The market starts from the usual price. Without it the daily step would climb up from nothing.</summary>
        private void ListTownPrices()
        {
            var here = SettlementSiteId(CurrentSettlementOrStart);
            if (_world.Prices == null || here.IsEmpty) return;
            foreach (var tag in SettlementTradeService.TownGoods)
                if (ResolveTradeMeta(tag).BasePrice is int price && price > 0 && !_world.Prices.Contains(here, tag))
                    _world.Prices.SetPrice(here, tag, price);
        }

        private static readonly EmberCrpg.Simulation.Diagnostics.EmberLogger ShopLog = EmberCrpg.Simulation.Diagnostics.EmberLog.For("shop");
        private List<TradeSeedItem> _usualGoods;

        // What comes into a town with a trader. Each trade picks its own out of it, see ShopRules.
        private IReadOnlyList<TradeSeedItem> UsualGoods()
        {
            if (_usualGoods != null) return _usualGoods;
            var content = ContentDatabaseProvider.Current;
            var defaults = content?.EconomyConfig?.default_store_inventory;
            if (defaults == null || defaults.Count == 0)
                return null;

            var seed = new List<TradeSeedItem>(defaults.Count);
            for (int i = 0; i < defaults.Count; i++)
            {
                var row = defaults[i];
                if (row == null || string.IsNullOrWhiteSpace(row.item_def_id) || row.quantity <= 0)
                    continue;
                var meta = ResolveTradeMeta(row.item_def_id);
                if (meta.BasePrice <= 0 || string.IsNullOrWhiteSpace(meta.DisplayName))
                    continue;
                seed.Add(new TradeSeedItem(row.item_def_id, meta.DisplayName, row.quantity, Commodity(content, row.item_def_id)?.category));
            }

            return _usualGoods = seed;
        }

        private TradeMeta ResolveTradeMeta(string templateId, string fallbackName = null)
        {
            if (string.IsNullOrWhiteSpace(templateId))
                return new TradeMeta(fallbackName ?? "Unknown Item", "Misc", 0);

            var content = ContentDatabaseProvider.Current;
            if (content != null && content.Items.TryGetValue(templateId, out var item) && item != null)
                return new TradeMeta(item.name, item.type, item.value > 0 ? item.value : Commodity(content, templateId)?.base_price ?? 0);

            // Bread, cheese, wine and the like are only market goods, they have no item sheet of their own.
            var goods = Commodity(content, templateId);
            if (goods != null) return new TradeMeta(goods.name, goods.category, goods.base_price);

            int fallbackPrice = SpecialPrice(templateId);
            return new TradeMeta(
                string.IsNullOrWhiteSpace(fallbackName) ? HumanizeToken(templateId) : fallbackName,
                "Misc",
                fallbackPrice);
        }

        private static CommodityDto Commodity(ContentDatabase content, string templateId)
        {
            var commodities = content?.EconomyConfig?.commodities;
            if (commodities == null) return null;
            for (int i = 0; i < commodities.Count; i++)
            {
                var commodity = commodities[i];
                if (commodity != null && string.Equals(commodity.item_id, templateId, StringComparison.Ordinal))
                    return commodity;
            }
            return null;
        }

        private static int SpecialPrice(string templateId)
        {
            switch (templateId)
            {
                case "fuel": return 3; // the furnace burns it, so the shop sells it
                case WorldItemCatalog.WornIronSwordTemplateId: return 36;
                case WorldItemCatalog.ForgedIronSwordTemplateId: return 60; // two ingots, the smith's labour and a little on top
                case WorldItemCatalog.GateWritTemplateId: return 18;
                case WorldItemCatalog.EmberShardTemplateId: return 12;
                case WorldItemCatalog.AshTrainingBladeTemplateId: return 24;
                default: return 0;
            }
        }

        /// <summary>The one the player chose while talking, else whoever keeps the shop in this town.</summary>
        private ActorRecord Trader()
        {
            if (!_chosenTrader.IsEmpty && _world.Actors.TryGet(_chosenTrader, out var chosen) && chosen.IsAlive && IsInThisPlace(chosen)) return chosen;
            ActorRecord keeper = null;
            int best = int.MaxValue;
            foreach (var actor in _world.Actors.Records)
                if (actor != null && actor.IsAlive && TradeRank(actor) < best) { keeper = actor; best = TradeRank(actor); }
            return keeper;
        }

        private const int OnTheirWagon = 1000; // they trade with whoever steps up, but the shop of the town is not theirs

        // 0 is a merchant. A place without one has a neighbour behind the counter, never a stranger from elsewhere.
        private int TradeRank(ActorRecord actor)
        {
            var seed = ResolveNpcForActor(actor);
            if (seed == null) return actor.Role == ActorRole.Merchant && _world.NpcSeeds.Count == 0 ? 0 : int.MaxValue; // only in a scene without a town
            if (WagonDrivers.IsDriver(actor.Id)) return WagonDrivers.WagonOf(_world, actor.Id) != null && IsInThisPlace(actor) ? OnTheirWagon : int.MaxValue;
            if (!seed.Home.Equals(CurrentSettlementOrStart) || EmberCrpg.Simulation.Overland.Wayfarers.IsAway(_world, actor.Id)) return int.MaxValue;
            switch (seed.Role)
            {
                case NpcRole.Merchant: return 0;
                case NpcRole.Blacksmith: return 1;
                case NpcRole.Innkeeper: return 2;
                case NpcRole.Guard: case NpcRole.Knight: case NpcRole.Outlaw: case NpcRole.Bandit: return int.MaxValue;
                default: return 3;
            }
        }

        private static int CompareTradeRows(TradeItemRow left, TradeItemRow right)
        {
            int byName = string.CompareOrdinal(left.Name, right.Name);
            if (byName != 0) return byName;
            return string.CompareOrdinal(left.TemplateId, right.TemplateId);
        }

        private static string HumanizeToken(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            var parts = value.Split('_');
            for (int i = 0; i < parts.Length; i++)
            {
                if (string.IsNullOrEmpty(parts[i])) continue;
                var part = parts[i];
                parts[i] = char.ToUpperInvariant(part[0]) + part.Substring(1);
            }
            return string.Join(" ", parts);
        }

        private readonly struct TradeMeta
        {
            public readonly string DisplayName;
            public readonly string Category;
            public readonly int BasePrice;

            public TradeMeta(string displayName, string category, int basePrice)
            {
                DisplayName = displayName ?? string.Empty;
                Category = category ?? string.Empty;
                BasePrice = basePrice;
            }
        }
    }
}
