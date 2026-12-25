#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Inventory
{
    /// <summary>FRP-34 GOODS-01, 02 and 03: every trader has wares and a till of their own, and nothing appears twice.</summary>
    public sealed class ShopTests
    {
        private static ActorRecord TradeWith(DomainSimulationAdapter adapter, WorldState world, NpcRole role)
        {
            var trader = Resident(adapter, world, role);
            var middle = adapter.BillboardOriginCell();
            adapter.StandAt(trader.Position.X - middle.X, trader.Position.Y - middle.Y);
            adapter.ChooseTrader(trader.Id.Value);
            return trader;
        }

        private static TradeActionResult Trade(DomainSimulationAdapter adapter, TradeActionKind kind, string id, int quantity = 1)
        {
            var rows = adapter.ReadTradeState();
            var row = (kind == TradeActionKind.Buy ? rows.MerchantItems : rows.PlayerItems).FirstOrDefault(item => item.TemplateId == id);
            return adapter.ExecuteTrade(Request(kind, id, quantity, row.UnitPrice, row.ItemId));
        }

        private static TradeActionRequest Request(TradeActionKind kind, string id, int quantity, int price, ulong item) => new TradeActionRequest(kind, id, item, quantity, price);

        private static (long Gold, int Units) Everything(WorldState world, string id) => (
            (long)world.PlayerGold + world.MerchantGold + world.Shops.Sum(shop => shop.Gold),
            world.PlayerInventory.Items.Concat(world.MerchantInventory.Items).Concat(world.Shops.SelectMany(shop => shop.Stock.Items)).Where(item => item.TemplateId == id).Sum(item => item.Quantity)
                + world.Stockpiles.Sum(pile => pile.Get(id)));

        [Test]
        public void TwoTradersOfOneTown_HaveTheirOwnWares_AndTheirOwnTill()
        {
            var adapter = Begin(out var world);
            world.PlayerGold = 1000;
            var merchant = TradeWith(adapter, world, NpcRole.Merchant);
            var first = ShopRules.Find(world, adapter.CurrentSettlementKey, merchant.Id);
            var other = ShopRules.Find(world, adapter.CurrentSettlementKey, Resident(adapter, world, NpcRole.Innkeeper).Id);
            Assert.That(first, Is.Not.Null.And.Not.SameAs(other));
            var total = Everything(world, "salt");
            int inn = other.Stock.Items.Where(item => item.TemplateId == "salt").Sum(item => item.Quantity), till = other.Gold;

            int salt = adapter.ReadTradeState().MerchantItems.Single(row => row.TemplateId == "salt").Quantity;
            Assert.That(Trade(adapter, TradeActionKind.Buy, "salt", salt).Success, Is.True, "all of it");
            Assert.That(adapter.ReadTradeState().MerchantItems.Any(row => row.TemplateId == "salt"), Is.False);
            Assert.That(Trade(adapter, TradeActionKind.Buy, "salt").Success, Is.False);
            Assert.That((other.Stock.Items.Where(item => item.TemplateId == "salt").Sum(item => item.Quantity), other.Gold), Is.EqualTo((inn, till)), "the inn has nothing to do with it");
            Assert.That(Everything(world, "salt"), Is.EqualTo(total));

            TradeWith(adapter, world, NpcRole.Innkeeper);
            Assert.That(Trade(adapter, TradeActionKind.Sell, "salt", 2).Success, Is.True);
            Assert.That(other.Stock.Items.Where(item => item.TemplateId == "salt").Sum(item => item.Quantity), Is.EqualTo(inn + 2));
            Assert.That(other.Gold, Is.LessThan(till));
            Assert.That(Everything(world, "salt"), Is.EqualTo(total));

            var later = Reload(adapter, out var again);
            Assert.That(ShopRules.Find(again, later.CurrentSettlementKey, merchant.Id).Stock.Contains("salt"), Is.False, "a load is no delivery");
            Assert.That(Everything(again, "salt"), Is.EqualTo(total));
            Assert.That(again.Shops.Select(shop => (shop.Town, shop.Keeper, shop.Gold)), Is.EqualTo(world.Shops.Select(shop => (shop.Town, shop.Keeper, shop.Gold))));
        }

        [Test]
        public void WhoeverIsNotThere_TradesNothing()
        {
            var adapter = Begin(out var world);
            var merchant = TradeWith(adapter, world, NpcRole.Merchant);
            var before = Everything(world, "candle");
            int gold = world.PlayerGold;
            var row = adapter.ReadTradeState().MerchantItems.Single(item => item.TemplateId == "candle");
            var request = Request(TradeActionKind.Buy, "candle", 1, row.UnitPrice, row.ItemId);
            foreach (var bad in new[] { Request(TradeActionKind.Buy, "candle", 0, row.UnitPrice, row.ItemId), Request(TradeActionKind.Buy, "candle", -3, row.UnitPrice, row.ItemId),
                Request(TradeActionKind.Buy, "candle", int.MaxValue, row.UnitPrice, row.ItemId), Request(TradeActionKind.Buy, "candle", 1, row.UnitPrice + 1, row.ItemId) })
                Assert.That(adapter.ExecuteTrade(bad).Success, Is.False);
            merchant.MoveTo(merchant.Position.Translate(20, 0));
            Assert.That(adapter.ExecuteTrade(request).Message, Does.StartWith("Step up to " + merchant.Name));
            Hurt(merchant, 0);
            Assert.That(adapter.ExecuteTrade(request).Success, Is.False);
            Assert.That((Everything(world, "candle"), world.PlayerGold), Is.EqualTo((before, gold)));
        }

        /// <summary>GOODS-03: the one shelf and purse of an older game go to one trader, once, however often it is opened.</summary>
        [Test]
        public void TheOldTill_IsMovedOnce()
        {
            var adapter = Begin(out var world);
            world.Shops.Clear(); // as a game before v5 left it
            world.MerchantGold = 731;
            world.MerchantStoreSeeded = true;
            world.MerchantInventory = new InventoryState(32);
            world.MerchantInventory.TryAdd(WorldItemCatalog.CreateGateWrit());
            world.MerchantInventory.TryAdd(new InventoryItem(new ItemId(5001), "rope", "Rope", 7));
            var innkeeper = Resident(adapter, world, NpcRole.Innkeeper); // the last one the player traded with
            world.NpcMemory.GetOrCreate(innkeeper.Id).RecordEvent(new Domain.Memory.InteractionEvent(world.Time, Domain.Memory.ActorMemoryEventTypes.TradedWith, Player(world).Id, "bought", "rope", 1, innkeeper.Position));

            long gold = 0;
            for (int time = 0; time < 3; time++)
            {
                adapter = Reload(adapter, out world);
                var heir = ShopRules.Find(world, adapter.CurrentSettlementKey, innkeeper.Id);
                Assert.That(heir.Gold, Is.EqualTo(731), "time " + time);
                Assert.That(heir.Stock.Items.Single(item => item.TemplateId == "rope").Quantity, Is.EqualTo(7));
                Assert.That(world.Shops.Count(shop => shop.Stock.Contains(WorldItemCatalog.GateWritTemplateId)), Is.EqualTo(1));
                Assert.That((world.MerchantGold, world.MerchantInventory.Items.Count), Is.EqualTo((0, 0)));
                var ids = world.Shops.SelectMany(shop => shop.Stock.Items).Select(item => item.Id).ToList();
                Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count));
                long sum = world.Shops.Sum(shop => (long)shop.Gold);
                if (time > 0) Assert.That(sum, Is.EqualTo(gold));
                gold = sum;
            }
        }

        [Test]
        public void ACaravan_FillsHalfOfWhatIsMissing_AndSaysSo()
        {
            var adapter = Begin(out var world);
            var merchant = Resident(adapter, world, NpcRole.Merchant);
            var shop = ShopRules.Find(world, adapter.CurrentSettlementKey, merchant.Id);
            int usual = shop.Usual.Single(row => row.TemplateId == "candle").Quantity;
            shop.Stock.TryRemove(shop.Stock.Items.Single(item => item.TemplateId == "candle").Id, usual);
            for (int day = 0; day < 3; day++) adapter.WaitHours(24);
            int told = world.Events.Events.Count(e => e.Kind == WorldEventKind.ShopSupplied && e.Reason.Contains("source:caravan") && e.ActorId.Equals(merchant.Id));
            if (told == 0) Assert.That(shop.Stock.Contains("candle"), Is.False, "days alone bring nothing");
            ShopRules.Deliver(world, Residents.SiteOf(new SettlementId(adapter.CurrentSettlementKey)), world.Time);
            Assert.That(shop.Stock.Items.Single(item => item.TemplateId == "candle").Quantity, Is.GreaterThanOrEqualTo((usual + 1) / 2).And.LessThanOrEqualTo(usual));
            Assert.That(world.Events.Events.Count(e => e.Kind == WorldEventKind.ShopSupplied && e.Reason.Contains("source:caravan") && e.ActorId.Equals(merchant.Id)), Is.EqualTo(told + 1));
        }

        /// <summary>GOODS-02: what stands on the shelf is the heap of the book. Without paying it is a theft, and gone from both.</summary>
        [Test]
        public void TheShelf_ShowsTheRealHeap_AndTheftIsFoundOut()
        {
            var adapter = Begin(out var world);
            var trader = ShopShelves.TradersOf(world, adapter.Town, adapter.Town.Plan.Shop)[0];
            var shop = adapter.CounterIn(adapter.Town.Plan.Shop, 0);
            var shelves = ShopShelves.Of(adapter.Town.Plan.Buildings[adapter.Town.Plan.Shop]);
            var laid = ShopShelves.Laid(shop, shelves, 0).ToList();
            Assert.That(laid.Select(row => row.Item.Id), Is.SubsetOf(shop.Stock.Items.Select(item => item.Id)));
            Assert.That(laid.Select(row => (row.Shelf.Number, row.Slot)).Distinct().Count(), Is.EqualTo(laid.Count));
            TestContext.WriteLine($"{laid.Count} of {shop.Stock.Items.Count} kinds are in sight on {shelves.Count} shelves");

            foreach (var person in world.Actors.Records.ToList()) if (person.Role != ActorRole.Player) person.MoveTo(person.Position.Translate(300, 0));
            var (shelf, _, heap) = laid[0];
            var place = TownThings.OfHouse(adapter.Town, adapter.Town.Plan.Shop).Single(thing => thing.Id.Kind == FixtureKind.Shelf && thing.Id.Number == shelf.Number);
            Interaction.DeedStage.Beside(adapter, place);
            int before = heap.Quantity;
            var asked = adapter.Do(new DeedCommand(Deed.Take, place.Id, heap.Id));
            Assert.That((asked.Reason, heap.Quantity), Is.EqualTo(("consent", before)));
            Assert.That(adapter.Do(new DeedCommand(Deed.Take, place.Id, heap.Id, 1, agreed: true)).Done, Is.True);
            Assert.That(world.PlayerInventory.Items.Single(item => item.TemplateId == heap.TemplateId && item.Owner.Equals(trader.Id)).Quantity, Is.EqualTo(1));
            Assert.That(shop.Stock.Items.Where(item => item.TemplateId == heap.TemplateId).Sum(item => item.Quantity), Is.EqualTo(before - 1));
            trader.MoveTo(trader.Home);
            HouseholdSystem.Tick(world, world.Time);
            Assert.That(world.NpcMemory.GetOrCreate(trader.Id).Events.Count(e => e.EventType == PropertyCrimeRules.Missed), Is.EqualTo(1));
        }
    }
}
#endif
