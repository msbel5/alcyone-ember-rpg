using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Inventory
{
    public sealed class SettlementTradeServiceTests
    {
        [Test]
        public void EnsureMerchantStock_SeedsDefaultsOnlyOnce()
        {
            var world = new WorldFactory().Create(7);
            var service = new SettlementTradeService();
            var seed = new[]
            {
                new TradeSeedItem("rope", "Rope", 3),
                new TradeSeedItem("torch", "Torch", 5),
            };

            service.EnsureMerchantStock(world, seed);
            var firstCount = world.MerchantInventory.Items.Count;
            service.EnsureMerchantStock(world, seed);

            Assert.That(world.MerchantStoreSeeded, Is.True);
            Assert.That(firstCount, Is.EqualTo(world.MerchantInventory.Items.Count));
            Assert.That(world.MerchantInventory.Contains("rope"), Is.True);
            Assert.That(world.MerchantInventory.Contains("torch"), Is.True);
        }

        [Test]
        public void TryBuy_MovesItemAndGold()
        {
            var world = new WorldFactory().Create(7);
            var service = new SettlementTradeService();

            var result = service.TryBuy(world, WorldItemCatalog.GateWritTemplateId, 18);

            Assert.That(result.Success, Is.True);
            Assert.That(world.PlayerGold, Is.EqualTo(222));
            Assert.That(world.MerchantGold, Is.EqualTo(1218));
            Assert.That(world.PlayerInventory.Contains(WorldItemCatalog.GateWritTemplateId), Is.True);
        }

        [Test]
        public void TrySell_RespectsEquipmentAndTransfersGold()
        {
            var world = new WorldFactory().Create(7);
            world.PlayerInventory.TryAdd(new InventoryItem(new ItemId(9001UL), "torch", "Torch", 2));
            var service = new SettlementTradeService();

            var sold = service.TrySell(world, "torch", 1);

            Assert.That(sold.Success, Is.True);
            Assert.That(world.PlayerGold, Is.EqualTo(241));
            Assert.That(world.MerchantGold, Is.EqualTo(1199));
            Assert.That(world.MerchantInventory.Contains("torch"), Is.True);
        }

        private static readonly SiteId Town = new SiteId(77UL);

        private static WorldState TownWith(int ingots, int gold, int packRoom = 10)
        {
            var world = new WorldState
            {
                PlayerInventory = new InventoryState(packRoom), MerchantInventory = new InventoryState(8), PlayerGold = gold, MerchantGold = 100,
            };
            world.EnsureInvariants();
            var pile = new StockpileComponent(Town);
            pile.Add("iron_ingot", ingots);
            world.Stockpiles.Add(pile);
            return world;
        }

        private static (int, int, int, int, int) Books(WorldState world) => (world.PlayerGold, world.MerchantGold,
            world.PlayerInventory.Items.Count, world.MerchantInventory.Items.Count, world.Stockpiles[0].Get("iron_ingot"));

        /// <summary>FRP-08 ECO-02: a trade that cannot be completed leaves both sides as they were.</summary>
        [Test]
        public void ATradeThatCannotBeCompleted_ChangesNothing()
        {
            var service = new SettlementTradeService();
            var world = TownWith(ingots: 3, gold: 39);
            var before = Books(world);
            Assert.That(service.TryBuy(world, "iron_ingot", 20, 2, default, Town).Message, Does.Contain("not have enough gold"));
            Assert.That(service.TryBuy(world, "iron_ingot", 1, 4, default, Town).Message, Is.EqualTo("Only 3 left in stock."));
            Assert.That(service.TryBuy(world, "iron_ingot", 1, 0, default, Town).Success, Is.False);
            Assert.That(service.TryBuy(world, "iron_ingot", int.MaxValue, 3, default, Town).Success, Is.False, "a huge total does not wrap round");
            Assert.That(service.TrySell(world, "iron_ingot", 1, 1, default, Town).Success, Is.False, "nothing in the pack to sell");
            Assert.That(Books(world), Is.EqualTo(before));

            var full = TownWith(ingots: 3, gold: 100, packRoom: 1);
            full.PlayerInventory.TryAdd(new InventoryItem(new ItemId(1UL), "torch", "Torch", 1));
            before = Books(full);
            Assert.That(service.TryBuy(full, "iron_ingot", 20, 1, default, Town).Message, Does.Contain("no room"));
            Assert.That(service.TrySell(full, "torch", 101, 1, default, Town).Message, Does.Contain("cannot cover"));
            Assert.That(Books(full), Is.EqualTo(before));
        }

        [Test]
        public void TheLastOneIsSoldOnce_AndNeverWhenSomebodyInTownHasClaimedIt()
        {
            var service = new SettlementTradeService();
            var world = TownWith(ingots: 2, gold: 100);
            Assert.That(world.Reservations.TryReserve(Town.Value, "iron_ingot", 5UL, 600, 2, out _), Is.True);
            Assert.That(SettlementTradeService.TownStock(world, Town, "iron_ingot"), Is.EqualTo(1));
            Assert.That(service.TryBuy(world, "iron_ingot", 20, 1, default, Town).Success, Is.True);
            Assert.That(service.TryBuy(world, "iron_ingot", 20, 1, default, Town).Message, Is.EqualTo("That item is no longer in stock."));
            Assert.That(Books(world), Is.EqualTo((80, 120, 1, 0, 1)));

            Assert.That(service.TrySell(world, "iron_ingot", 10, 1, default, Town).Success, Is.True, "it goes back to the forge, not onto a shelf");
            Assert.That(Books(world), Is.EqualTo((90, 110, 0, 0, 2)));
        }

        [Test]
        public void SellingPicksTheCopyThatIsNotWorn()
        {
            var world = TownWith(ingots: 0, gold: 0);
            var worn = WorldItemCatalog.CreateForgedIronSword(new ItemId(1UL));
            var spare = WorldItemCatalog.CreateForgedIronSword(new ItemId(2UL));
            world.PlayerInventory.TryAdd(worn);
            world.PlayerInventory.TryAdd(spare);
            Assert.That(new EquipmentService().TryEquip(world.PlayerInventory, world.PlayerEquipment, worn.Id).Success, Is.True);
            var service = new SettlementTradeService();
            Assert.That(service.TrySell(world, worn.TemplateId, 10).Success, Is.True);
            Assert.That(world.PlayerInventory.Items[0].Id, Is.EqualTo(worn.Id));
            Assert.That(service.TrySell(world, worn.TemplateId, 10).Message, Does.Contain("Unequip"));
            Assert.That(world.MerchantInventory.Items[0].DamageBonus, Is.EqualTo(spare.DamageBonus), "a sword stays a sword on the shelf");
        }

        [Test]
        public void ABetterPresenceNeverMakesThingsDearer()
        {
            var service = new SettlementTradeService();
            Assert.That(service.ComputeBuyPrice(100, 80), Is.LessThan(service.ComputeBuyPrice(100, 20)));
            Assert.That(service.ComputeSellPrice(100, 80), Is.GreaterThan(service.ComputeSellPrice(100, 20)));
            Assert.That(service.ComputeSellPrice(100, 100), Is.LessThan(service.ComputeBuyPrice(100, 100)), "buying and selling back is no income");
        }
    }
}
