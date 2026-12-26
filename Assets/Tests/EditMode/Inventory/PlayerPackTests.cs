#if UNITY_EDITOR
using EmberCrpg.Data.Save;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.World;
using System.Linq;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Inventory
{
    public sealed class PlayerPackTests
    {
        [Test]
        public void LivePackReportsEquipmentAndRejectsStaleClicks()
        {
            var world = new WorldFactory().Create(12);
            var adapter = new DomainSimulationAdapter(world);
            var item = adapter.ReadPack().Items[0];
            Assert.That(item.Equipped, Is.True);
            adapter.ApplyPackAction(item);
            Assert.That(adapter.ReadPack().Items[0].Equipped, Is.False);
            adapter.ApplyPackAction(item);
            Assert.That(adapter.ReadPack().Items[0].Equipped, Is.False);
            adapter.ApplyPackAction(adapter.ReadPack().Items[0]);
            Assert.That(adapter.ReadPack().Items[0].Equipped, Is.True);
        }

        [Test]
        public void TheStartingBlade_ComesOffAndOn_AndCountsOnceInTheSameThrow()
        {
            var adapter = Begin(out var world);
            EnterTheDelve(adapter, world);
            var foe = Dweller(adapter, world);
            foe.MoveTo(Player(world).Position.Translate(1, 0));
            var blade = adapter.ReadPack().Items.Single(i => i.Equipped);
            string armed = adapter.ExportStateJson();
            Assert.That(adapter.ApplyPackAction(blade), Does.StartWith("Unequipped"));
            string bare = adapter.ExportStateJson();

            // One save, one future: the first blow after a load meets the same dice, only the hand differs.
            int Blow(string save, int swings)
            {
                adapter.RestoreStateJson(save);
                var same = world.Actors.Get(foe.Id);
                for (int i = 0; i < swings; i++) { Hurt(same, same.Vitals.Health.Max); adapter.StrikeAimed(same.Id, 10); }
                return WorldCombatFeedbackFeed.MyBlow == Blow_Hit ? WorldCombatFeedbackFeed.MyBlowDamage : 0;
            }
            int both = 0;
            for (int throws = 1; throws <= 20; throws++)
            {
                int with = Blow(armed, throws), without = Blow(bare, throws);
                TestContext.WriteLine($"throw {throws}: bare {without}, armed {with}");
                if (without == 0) continue;
                both++;
                Assert.That(with - without, Is.EqualTo(blade.Damage).Within(1), "the bonus enters once, then the place it lands on scales it");
            }
            Assert.That(both, Is.GreaterThan(3));

            adapter = Reload(adapter, out world);
            Assert.That(adapter.ReadPack().Items.Any(i => i.Equipped), Is.False, "bare hands stay bare");
            adapter.ApplyPackAction(adapter.ReadPack().Items.Single(i => i.Id == blade.Id));
            adapter = Reload(adapter, out world);
            Assert.That(adapter.ReadPack().Items.Single(i => i.Equipment).Equipped, Is.True, "one blade, in the right place");
        }

        private const Blow Blow_Hit = EmberCrpg.Presentation.Ember.WorldDirector.Blow.Hit;

        [Test]
        public void OfTwoAlike_TheSecondIsWorn_WhileTheFirstIsSold()
        {
            var adapter = Begin(out var world);
            var first = WorldItemCatalog.CreateForgedIronSword(world.MintItem());
            world.PlayerInventory.TryAdd(first);
            var second = WorldItemCatalog.CreateForgedIronSword(world.MintItem());
            world.PlayerInventory.TryAdd(second);
            Assert.That(adapter.ReadPack().Items.Count(i => i.Name == first.DisplayName), Is.EqualTo(2), "two swords are two things");
            adapter.ApplyPackAction(adapter.ReadPack().Items.Single(i => i.Id == second.Id.Value));
            AtTheCounter(adapter, world);
            var sale = adapter.ExecuteTrade(new TradeActionRequest(TradeActionKind.Sell, first.TemplateId, first.Id.Value));
            Assert.That(sale.Success, Is.True, sale.Message);
            adapter = Reload(adapter, out world);
            Assert.That(adapter.ReadPack().Items.Single(i => i.Name == second.DisplayName).Id, Is.EqualTo(second.Id.Value));
            Assert.That(adapter.ReadPack().Items.Single(i => i.Equipped).Id, Is.EqualTo(second.Id.Value));
        }

        [Test]
        public void AFullPack_LeavesTheSword_AndASoldOneNeverComesBack()
        {
            var adapter = Begin(out var world);
            ulong home = adapter.CurrentSettlementKey;
            for (int i = 0; !world.PlayerInventory.IsFull; i++)
                world.PlayerInventory.TryAdd(new InventoryItem(world.MintItem(), i == 0 ? "rye_bread" : "stone_" + i, "Thing " + i, i == 0 ? 2 : 1)); // one loaf is eaten on the way
            EnterTheDelve(adapter, world);
            Assert.That(adapter.LootDungeonChest(), Does.Contain("full"));
            Assert.That(adapter.ReadDelveChest().Sword, Is.True);
            Player(world).ApplyNeeds(Player(world).Needs.WithHunger(new NeedValue(60)));
            Assert.That(adapter.ApplyPackAction(adapter.ReadPack().Items.Single(i => i.Name == "Thing 0")), Does.Contain("hunger"));
            Assert.That(adapter.LootDungeonChest(), Does.Contain("Worn Iron Sword"));
            Assert.That(adapter.LootDungeonChest(), Does.Contain("empty"), "a second click takes no second sword");
            int count = adapter.ReadPack().Items.Length;

            Travel(adapter, world, home);
            var sword = adapter.ReadPack().Items.Single(i => i.Name == "Worn Iron Sword");
            adapter.ApplyPackAction(sword); // it went straight to the hand, and nobody sells off the belt
            int gold = world.PlayerGold;
            AtTheCounter(adapter, world);
            var sell = new TradeActionRequest(TradeActionKind.Sell, WorldItemCatalog.WornIronSwordTemplateId, sword.Id);
            Assert.That(adapter.ExecuteTrade(sell).Success, Is.True);
            int paid = world.PlayerGold;
            Assert.That(paid, Is.GreaterThan(gold));
            Assert.That(adapter.ExecuteTrade(sell).Success, Is.False);

            adapter = Reload(adapter, out world);
            EnterTheDelve(adapter, world);
            Assert.That(adapter.ReadDelveChest(), Is.EqualTo((false, false)));
            Assert.That(adapter.LootDungeonChest(), Does.Contain("empty"));
            Assert.That((adapter.ReadPack().Items.Length, world.PlayerGold), Is.EqualTo((count - 1, paid)));
        }

        [Test]
        public void SwitchUsesSelectedInstanceAndRoundTripsCombatBonuses()
        {
            var world = new WorldFactory().Create(99);
            var pack = world.PlayerInventory;
            var gear = world.PlayerEquipment;
            var rules = new EquipmentService();
            var first = WorldItemCatalog.CreateForgedIronSword(new ItemId(3002));
            var second = WorldItemCatalog.CreateForgedIronSword(new ItemId(3003));
            pack.TryAdd(first);
            pack.TryAdd(second);
            Assert.That(rules.TrySwitch(pack, gear, second.Id).Success, Is.True);
            Assert.That(rules.TrySwitch(pack, gear, new ItemId(9999)).Success, Is.False);
            Assert.That(gear.IsEquipped(second.Id), Is.True);
            Assert.That(gear.IsEquipped(first.Id), Is.False);
            Assert.That(rules.GetCombatStats(pack, gear).DamageBonus, Is.EqualTo(7));

            var restored = WorldSaveMapper.ToWorld(WorldSaveMapper.ToData(world), new WorldFactory().Create(99));
            Assert.That(restored.PlayerEquipment.IsEquipped(second.Id), Is.True);
            Assert.That(rules.TryUnequip(restored.PlayerEquipment, EquipmentSlot.Weapon).Success, Is.True);
            Assert.That(rules.GetCombatStats(restored.PlayerInventory, restored.PlayerEquipment).DamageBonus, Is.Zero);
        }

        [Test]
        public void ChestAndKeyAvoidIdsAlreadyUsedByTrade()
        {
            var world = new WorldFactory().Create(99);
            var pack = world.PlayerInventory;
            var blade = WorldItemCatalog.CreateForgedIronSword(new ItemId(3002));
            pack.TryAdd(blade);
            var loot = WorldItemCatalog.CreateWornIronSword(world.MintItem());
            pack.TryAdd(loot);
            var key = WorldItemCatalog.CreateTarnishedKey(world.MintItem());
            Assert.That(loot.Id, Is.Not.EqualTo(blade.Id));
            Assert.That(pack.FindById(key.Id), Is.Null);
            Assert.That(pack.FindById(loot.Id).DamageBonus, Is.EqualTo(5));
        }

        [Test]
        public void ConsumeRestorativesOnlyWhenNeededAndPersistRemainingStack()
        {
            var world = new WorldFactory().Create(99);
            var actor = world.Actors.FirstByRole(ActorRole.Player);
            var potion = new InventoryItem(new ItemId(42), "healing_potion", "Healing Potion", 2);
            world.PlayerInventory.TryAdd(potion);
            PackConsumable.Consume(world, potion.Id);
            Assert.That(world.PlayerInventory.FindById(potion.Id).Quantity, Is.EqualTo(2));
            actor.ApplyVitals(actor.Vitals.WithHealth(actor.Vitals.Health.Damage(5)));
            PackConsumable.Consume(world, potion.Id);
            Assert.That(actor.Vitals.Health.Current, Is.EqualTo(actor.Vitals.Health.Max));
            var restored = WorldSaveMapper.ToWorld(WorldSaveMapper.ToData(world), new WorldFactory().Create(99));
            Assert.That(restored.PlayerInventory.FindById(potion.Id).Quantity, Is.EqualTo(1));
        }

        [Test]
        public void EatingConsumesOneRationAndReducesHunger()
        {
            var world = new WorldFactory().Create(99);
            var actor = world.Actors.FirstByRole(ActorRole.Player);
            actor.ApplyNeeds(actor.Needs.WithHunger(new NeedValue(75)));
            var food = new InventoryItem(new ItemId(43), "dried_meat", "Dried Meat", 1);
            world.PlayerInventory.TryAdd(food);
            PackConsumable.Consume(world, food.Id);
            Assert.That(actor.Needs.Hunger.Value, Is.EqualTo(55));
            Assert.That(world.PlayerInventory.Contains(food.TemplateId), Is.False);
        }
    }
}
#endif
