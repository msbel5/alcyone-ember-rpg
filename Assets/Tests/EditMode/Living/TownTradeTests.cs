#if UNITY_EDITOR
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Data.Quests;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>FRP-08 ECO-01..03 through the same doors the screens use, in the world the player starts in.</summary>
    public sealed class TownTradeTests
    {
        private static SiteId Here(DomainSimulationAdapter adapter)
            => EmberCrpg.Simulation.Living.Residents.SiteOf(new SettlementId(adapter.CurrentSettlementKey));

        private static TradeItemRow OnSale(ITradeSource shop, string item) => shop.ReadTradeState().MerchantItems.First(r => r.TemplateId == item);

        [Test]
        public void ThePriceIsAskedAgain_WhenThePlayerAgrees()
        {
            var adapter = TownDayTests.ShortAdventure(out var world);
            Presentation.AdventureStage.AtTheCounter(adapter, world);
            var ingot = OnSale(adapter, "iron_ingot");
            int usual = ingot.UnitPrice, gold = world.PlayerGold;
            world.Prices.SetPrice(Here(adapter), "iron_ingot", world.Prices.GetPrice(Here(adapter), "iron_ingot") + 6);
            var stale = adapter.ExecuteTrade(new TradeActionRequest(TradeActionKind.Buy, "iron_ingot", ingot.ItemId, 2, usual));
            Assert.That(stale.Success, Is.False);
            Assert.That(stale.Message, Does.Contain("not " + usual));
            Assert.That((world.PlayerGold, OnSale(adapter, "iron_ingot").Quantity), Is.EqualTo((gold, ingot.Quantity)));

            int now = OnSale(adapter, "iron_ingot").UnitPrice;
            Assert.That(now, Is.GreaterThan(usual));
            var agreed = adapter.ExecuteTrade(new TradeActionRequest(TradeActionKind.Buy, "iron_ingot", ingot.ItemId, 2, now));
            Assert.That(agreed.Success, Is.True, agreed.Message);
            Assert.That((world.PlayerGold, OnSale(adapter, "iron_ingot").Quantity), Is.EqualTo((gold - 2 * now, ingot.Quantity - 2)));
            var state = adapter.ReadTradeState();
            Assert.That((state.PackUsed, state.PackRoom), Is.EqualTo((world.PlayerInventory.Items.Count, world.PlayerInventory.Capacity)));

            for (int i = 0; i < 3 * 1440; i++) adapter.AdvanceTick(adapter.TickIndex + 1);
            Assert.That(OnSale(adapter, "iron_ingot").UnitPrice, Is.InRange(usual / 3, usual * 3), "three nights do not make iron worthless or priceless");
        }

        [Test]
        public void OnlySomebodyWithWaresTrades_AndTheyRememberIt()
        {
            var adapter = TownDayTests.ShortAdventure(out var world);
            var here = new SettlementId(adapter.CurrentSettlementKey);
            foreach (var seed in world.NpcSeeds.Where(s => s.Home.Equals(here)))
            {
                var body = world.Actors.Records.First(a => a.Name == seed.Name);
                var talk = adapter.GetDialogSource(body.Id);
                Assert.That(talk.TraderId, Is.EqualTo(seed.Role == NpcRole.Merchant ? body.Id.Value : 0UL), seed.Role + " " + seed.Name);
                adapter.EndConversation();
            }
            var second = world.NpcSeeds.Last(s => s.Home.Equals(here) && s.Role == NpcRole.Merchant);
            var merchant = world.Actors.Records.First(a => a.Name == second.Name);
            var middle = adapter.BillboardOriginCell();
            adapter.StandAt(merchant.Position.X - middle.X, merchant.Position.Y - middle.Y);
            adapter.ChooseTrader(merchant.Id.Value);
            Assert.That(adapter.ReadTradeState().MerchantName, Is.EqualTo(second.Name));
            var bread = adapter.ExecuteTrade(new TradeActionRequest(TradeActionKind.Buy, "rye_bread"));
            Assert.That(bread.Success, Is.True, bread.Message + " | " + string.Join(", ", adapter.ReadTradeState().MerchantItems.Select(r => r.TemplateId + " " + r.UnitPrice)));
            Assert.That(world.NpcMemory.TryGet(merchant.Id, out var memory) && memory.Events.Any(e => e.EventType == ActorMemoryEventTypes.TradedWith), Is.True);
            adapter.ChooseTrader(0UL);
            Assert.That(adapter.ReadTradeState().MerchantName, Is.Not.Empty.And.Not.EqualTo("The shop"));
        }

        [Test]
        public void WhatThePlayerForges_IsWornSoldAndStillThereAfterALoad()
        {
            var adapter = TownDayTests.ShortAdventure(out var world);
            var recipe = adapter.ReadCraftingState().Recipes.First(r => r.RecipeId == "1001");
            Assert.That(recipe.CanCraft, Is.False);
            Assert.That(recipe.AvailabilityLabel, Does.Contain("Iron Ore"));
            Assert.That(adapter.ReadCraftingState().Recipes.First(r => r.RecipeId == "1002").AvailabilityLabel, Is.EqualTo("There is no bakery here"));

            world.PlayerInventory.TryAdd(new InventoryItem(world.PlayerInventory.NextItemId(), "iron_ore", "Iron Ore", 4));
            world.PlayerInventory.TryAdd(new InventoryItem(world.PlayerInventory.NextItemId(), "fuel", "Fuel", 2));
            for (int i = 0; i < 2; i++) Assert.That(adapter.ExecuteCraft("1001").Success, Is.True);
            Assert.That(adapter.ExecuteCraft("1001").Success, Is.False, "the materials are gone");

            var errand = new QuestState(1, world.Time);
            errand.SetCompleted(success: true);
            world.Quests.Add(QuestCatalog.ForgeIronIngotId, errand);
            var smith = world.NpcSeeds.First(s => s.Home.Value == adapter.CurrentSettlementKey && s.Role == NpcRole.Blacksmith);
            var talk = adapter.GetDialogSource(world.Actors.Records.First(a => a.Name == smith.Name).Id);
            talk.SelectTopic(QuestInteractionService.SmithCommissionTopicId);
            adapter.EndConversation();
            var sword = adapter.ReadPack().Items.First(i => i.Equipment && i.Name.Contains("Forged"));
            Assert.That(world.PlayerInventory.Contains("iron_ingot"), Is.False);

            adapter.ApplyPackAction(sword);
            Assert.That(adapter.ReadPack().Items.First(i => i.Id == sword.Id).Equipped, Is.True);
            var worn = new TradeActionRequest(TradeActionKind.Sell, world.PlayerInventory.FindById(new ItemId(sword.Id)).TemplateId, sword.Id);
            Assert.That(adapter.ExecuteTrade(worn).Success, Is.False, "not off the player's belt");

            var laterWorld = new WorldFactory().Create(roomSeed: 99);
            var later = new DomainSimulationAdapter(laterWorld);
            later.RestoreStateJson(adapter.ExportStateJson());
            Presentation.AdventureStage.AtTheCounter(later, laterWorld);
            var same = later.ReadPack().Items.First(i => i.Id == sword.Id);
            Assert.That((same.Name, same.Equipped, same.Damage, same.Accuracy), Is.EqualTo((sword.Name, true, sword.Damage, sword.Accuracy)));
            later.ApplyPackAction(same);
            int gold = later.ReadPack().Gold;
            var sold = later.ExecuteTrade(worn);
            Assert.That(sold.Success, Is.True, sold.Message);
            Assert.That(later.ReadPack().Gold, Is.GreaterThan(gold));
            Assert.That(later.ExecuteTrade(worn).Success, Is.False, "it is sold once");
        }

        [Test]
        public void ASaveInTheMiddleOfTheHarvest_CountsEveryGrainOnce_AndHasOneFuture()
        {
            var adapter = TownDayTests.ShortAdventure(out var world);
            var book = new WheatBook(world);
            void Pass(DomainSimulationAdapter game, WorldState of, WheatBook into, int minutes)
            {
                for (int i = 0; i < minutes; i++)
                {
                    game.AdvanceTick(game.TickIndex + 1);
                    into?.Read(of);
                }
            }
            for (int i = 0; i < 3 * 1440 && !world.Actors.Records.Any(a => a.ActionState.CarriedUnits > 0); i++) Pass(adapter, world, book, 1);
            Assert.That(world.Actors.Records.Any(a => a.ActionState.CarriedUnits > 0), Is.True, "a farmer has the crop in their arms");
            Assert.That(WheatBook.Held(world), Is.EqualTo(book.Expected), book.ToString());

            var save = adapter.ExportStateJson();
            int held = WheatBook.Held(world);
            var coldWorld = new WorldFactory().Create(roomSeed: 99);
            var cold = new DomainSimulationAdapter(coldWorld);
            cold.RestoreStateJson(save);
            Assert.That(WheatBook.Held(coldWorld), Is.EqualTo(held), "the load neither lost nor doubled what they carried");

            Pass(adapter, world, null, 700); // the running game goes on, then loads the same save
            adapter.RestoreStateJson(save);
            Assert.That(WheatBook.Held(world), Is.EqualTo(held));

            var coldBook = new WheatBook(coldWorld);
            Pass(cold, coldWorld, coldBook, 1440);
            Pass(adapter, world, null, 1440);
            Assert.That(WheatBook.Held(coldWorld), Is.EqualTo(coldBook.Expected), coldBook.ToString());
            Assert.That(coldBook.Harvested, Is.GreaterThan(0));
            Assert.That(adapter.ExportStateJson(), Is.EqualTo(cold.ExportStateJson()), "the same save has the same next day, loaded cold or into a running game");
        }
    }
}
#endif
