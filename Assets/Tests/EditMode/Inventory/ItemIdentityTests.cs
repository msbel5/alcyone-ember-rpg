#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Interaction.DeedStage;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Inventory
{
    /// <summary>FRP-39, ITEM-01 to 03 and 05: every thing in the world has a number of its own, so a hand finds the thing it reaches for.</summary>
    public sealed class ItemIdentityTests
    {
        private static readonly SettlementTradeService Trade = new SettlementTradeService();

        private static IEnumerable<InventoryItem> Everything(WorldState world) => Heaps(world).Concat(world.Shops.SelectMany(shop => shop.Stock.Items))
            .Concat(world.MerchantInventory.Items).Concat(world.Pickups.Where(pickup => !pickup.IsCollected).Select(pickup => pickup.Item));

        private static void AssertEachHasItsOwnNumber(WorldState world, string when)
        {
            var twice = Everything(world).GroupBy(item => item.Id.Value).Where(group => group.Count() > 1).Select(group => $"{group.Key}: {string.Join(" and ", group.Select(item => item.DisplayName))}").ToList();
            Assert.That(twice, Is.Empty, when);
            Assert.That(Everything(world).All(item => !item.Id.IsEmpty), Is.True, when);
        }

        private static Shop CandleCounter(WorldState world, DomainSimulationAdapter adapter)
        {
            var shop = new Shop(adapter.CurrentSettlementKey, new ActorId(17UL), new InventoryState(Shop.Shelves), 100);
            shop.Stock.TryAdd(new InventoryItem(new ItemId(5001UL), "candle", "Candle", 3));
            world.Shops.Add(shop);
            return shop;
        }

        // Codex's way to the fault, R4-01: 240 gold, two candles for two gold each, laid down seven metres apart.
        [Test]
        public void TwoCandlesFromOneCounter_LieInTwoPlaces_AndBothAreTakenUpAgain([Values(false, true)] bool coldStart, [Values(false, true)] bool secondFirst)
        {
            var adapter = Begin(out var world);
            var shop = CandleCounter(world, adapter);
            int before = CountOf(world, "candle");
            world.PlayerGold = 240;
            var spots = new[] { (X: 0f, Z: 6f), (X: 7f, Z: 6f) };
            foreach (var (x, z) in spots)
            {
                Assert.That(Trade.TryBuy(world, "candle", 2, 1, new ItemId(5001UL), default, shop).Success, Is.True);
                adapter.StandAt(x, z);
                var candle = world.PlayerInventory.Items.First(item => item.TemplateId == "candle" && item.Owner.IsEmpty);
                Assert.That(Do(adapter, Deed.Drop, default, candle.Id).Done, Is.True);
            }
            if (coldStart) { adapter = Reload(adapter, out world); shop = world.Shops.Last(); }
            var lying = world.LooseItems.Where(loose => loose.Item.TemplateId == "candle").ToList();
            Assert.That((world.PlayerGold, shop.Stock.Items.Sum(item => item.Quantity), lying.Count, lying.Select(loose => loose.Item.Id).Distinct().Count()), Is.EqualTo((236, 1, 2, 2)));
            AssertEachHasItsOwnNumber(world, "after two purchases");

            foreach (var loose in secondFirst ? Enumerable.Reverse(lying) : lying)
            {
                var far = lying.First(other => other != loose);
                adapter.StandAt(loose.X, loose.Z);
                if (world.LooseItems.Contains(far)) Assert.That(Do(adapter, Deed.Take, default, far.Item.Id).Reason, Is.EqualTo("far"), "nobody reaches seven metres");
                Assert.That(Do(adapter, Deed.Take, default, loose.Item.Id).Done, Is.True, "the one that lies here");
                Assert.That(Do(adapter, Deed.Take, default, loose.Item.Id).Reason, Is.EqualTo("gone"), "once");
            }
            Assert.That((CountOf(world, "candle"), world.LooseItems.Count, world.PlayerGold), Is.EqualTo((before + 2, 0, 236)));
        }

        [Test]
        public void ARefusedTrade_SpendsNoNumber_AndAWholeHeapKeepsItsOwn()
        {
            var adapter = Begin(out var world);
            var shop = CandleCounter(world, adapter);
            world.PlayerGold = 1;
            string stands = adapter.ExportStateJson();
            Assert.That(Trade.TryBuy(world, "candle", 2, 1, new ItemId(5001UL), default, shop).Success, Is.False);
            Assert.That(Trade.TryBuy(world, "candle", 1, 4, new ItemId(5001UL), default, shop).Success, Is.False);
            Assert.That(Trade.TrySell(world, "candle", 1, 1, new ItemId(5001UL), default, shop).Success, Is.False);
            Assert.That(adapter.ExportStateJson(), Is.EqualTo(stands), "asking for a price moves nothing");
            world.PlayerGold = 6;
            Assert.That(Trade.TryBuy(world, "candle", 2, 3, new ItemId(5001UL), default, shop).Success, Is.True);
            Assert.That(world.PlayerInventory.FindById(new ItemId(5001UL))?.Quantity, Is.EqualTo(3), "the heap that was on the counter is the heap in the pack");
            Assert.That(shop.Stock.Items, Is.Empty);
        }

        // Counters, tables, chests, the street and the pack in any order, for as long as one likes.
        [Test]
        public void WhateverHandsDo_NoTwoThingsShareANumber_AndNothingIsLost([Values(1, 2, 3)] int seed)
        {
            var adapter = Begin(out var world);
            var dice = new Random(seed);
            SendEverybodyAway(adapter);
            world.PlayerGold = 5000;
            foreach (var shop in world.Shops) shop.Gold = 5000;
            int house = Home(adapter, somebodyIn: false);
            var chest = Thing(adapter, house, FixtureKind.Chest);
            Beside(adapter, chest);
            Do(adapter, Deed.Open, chest.Id);
            int All() => Everything(world).Sum(item => item.Quantity);
            int things = All();
            ulong first = world.MintItem().Value;
            for (int turn = 0; turn < 300; turn++)
            {
                var pack = world.PlayerInventory.Items.Where(item => !world.PlayerEquipment.IsEquipped(item.Id)).ToList();
                var shop = world.Shops[dice.Next(world.Shops.Count)];
                int what = dice.Next(6);
                if (what == 0 && shop.Stock.Items.Count > 0)
                {
                    var item = shop.Stock.Items[dice.Next(shop.Stock.Items.Count)];
                    Trade.TryBuy(world, item.TemplateId, 1, 1 + dice.Next(item.Quantity), item.Id, default, shop);
                }
                else if (what == 1 && pack.Count > 0) { var item = pack[dice.Next(pack.Count)]; Trade.TrySell(world, item.TemplateId, 1, 1 + dice.Next(item.Quantity), item.Id, default, shop); }
                else if (what == 2 && pack.Count > 0) { var item = pack[dice.Next(pack.Count)]; adapter.StandAt(dice.Next(-6, 7), dice.Next(4, 9)); Do(adapter, Deed.Drop, default, item.Id, 1 + dice.Next(item.Quantity)); }
                else if (what == 3 && world.LooseItems.Count > 0) { var loose = world.LooseItems[dice.Next(world.LooseItems.Count)]; adapter.StandAt(loose.X, loose.Z); Do(adapter, Deed.Take, default, loose.Item.Id, 1 + dice.Next(loose.Item.Quantity)); }
                else if (what == 4 && pack.Count > 0) { var item = pack[dice.Next(pack.Count)]; Beside(adapter, chest); Do(adapter, Deed.Put, chest.Id, item.Id, 1 + dice.Next(item.Quantity)); }
                else if (what == 5 && world.Fixtures.Find(chest.Id)?.Contents?.Items is { Count: > 0 } inside) { var item = inside[dice.Next(inside.Count)]; Beside(adapter, chest); Do(adapter, Deed.Take, chest.Id, item.Id, 1 + dice.Next(item.Quantity)); }
                AssertEachHasItsOwnNumber(world, $"turn {turn}, deed {what}");
                Assert.That(All(), Is.EqualTo(things), $"turn {turn}, deed {what}");
                if (turn % 100 != 99) continue;
                adapter = Reload(adapter, out world);
                AssertEachHasItsOwnNumber(world, "after a load");
                Assert.That(All(), Is.EqualTo(things));
            }
            Assert.That(world.MintItem().Value - first, Is.GreaterThan(20UL), "something was really going on");
        }

        // Two heaps with one number, as the version before left them behind.
        [Test]
        public void AnOlderSave_WithOneNumberTwice_IsPutInOrder_Once()
        {
            var adapter = Begin(out var world);
            ulong town = adapter.CurrentSettlementKey;
            var owner = world.Actors.Records.First(actor => actor.Role == Domain.Actors.ActorRole.Merchant).Id;
            world.LooseItems.Add(new LooseItem { Item = new InventoryItem(new ItemId(5002UL), "candle", "Candle", 1), Town = town, X = 0f, Z = 6f });
            world.LooseItems.Add(new LooseItem { Item = new InventoryItem(new ItemId(5002UL), "candle", "Candle", 2, EquipmentSlot.None, 0, 0, owner), Town = town, X = 7f, Z = 6f });
            world.PlayerInventory.TryAdd(new InventoryItem(new ItemId(5002UL), "rope", "Rope", 1));
            string old = Regex.Replace(Regex.Replace(adapter.ExportStateJson(), "\"lastItemId\"\\s*:\\s*\\d+,?", string.Empty), "\"schemaVersion\"\\s*:\\s*\\d+", "\"schemaVersion\": 5");

            string first = null;
            for (int opened = 0; opened < 2; opened++)
            {
                world = new WorldFactory().Create(roomSeed: 7);
                adapter = new DomainSimulationAdapter(world);
                adapter.RestoreStateJson(old);
                adapter.AdvanceTick(0);
                AssertEachHasItsOwnNumber(world, "opened");
                string numbers = string.Join("|", world.LooseItems.Select(loose => $"{loose.Item.Id} {loose.Item.Quantity} {loose.Item.Owner} {loose.X}"));
                Assert.That(numbers, Is.EqualTo(first ?? numbers), "the same answer each time the old file is opened");
                first = numbers;
            }
            Assert.That(world.PlayerInventory.FindById(new ItemId(5002UL))?.TemplateId, Is.EqualTo("rope"), "what one carries keeps its number");
            Assert.That(world.LooseItems.Select(loose => (loose.Item.Quantity, loose.Item.Owner)), Is.EqualTo(new[] { (1, default(ActorId)), (2, owner) }), "nothing is joined, lost or given to somebody else");
            string stands = adapter.ExportStateJson();
            adapter = Reload(adapter, out world);
            Assert.That(adapter.ExportStateJson(), Is.EqualTo(stands), "and nothing is left to put in order");
            foreach (var loose in world.LooseItems.ToList())
            {
                adapter.StandAt(loose.X, loose.Z);
                Assert.That(Do(adapter, Deed.Take, default, loose.Item.Id, loose.Item.Quantity).Done, Is.True);
            }
        }
    }
}
#endif
