using System.Linq;
using EmberCrpg.Data.Save;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.World
{
    /// <summary>DELVE-01, DELVE-02 and BAG-03: what the player used in a delve stays used.</summary>
    public sealed class DelveSiteRulesTests
    {
        private const ulong Town = 1UL, NearDelve = 2UL, FarDelve = 3UL;

        private static WorldState NewWorld()
        {
            var world = new WorldFactory().Create(roomSeed: 17);
            var sites = new[]
            {
                new OverlandSettlement(new SettlementId(Town), SettlementKind.Town, new GridPosition(1, 1), "Hearthome", "town"),
                new OverlandSettlement(new SettlementId(NearDelve), SettlementKind.Dungeon, new GridPosition(2, 1), "Gloomwarren", "dungeon"),
                new OverlandSettlement(new SettlementId(FarDelve), SettlementKind.Dungeon, new GridPosition(3, 3), "Ashpit", "dungeon"),
            };
            var tiles = Enumerable.Range(0, 16).Select(i => new RegionTile(i % 4, i / 4, new RegionId(1UL), EmberCrpg.Domain.Overland.BiomeKind.Plains,
                sites.Where(s => s.TilePosition.X == i % 4 && s.TilePosition.Y == i / 4).Select(s => s.Id).ToArray(), 0u)).ToArray();
            world.Overland = new OverlandMap(4, 4, tiles, sites);
            return world;
        }

        private static WorldState Reload(WorldState world) =>
            WorldSaveMapper.ToWorld(WorldSaveMapper.ToData(world), new WorldFactory().Create(roomSeed: 17));

        private static void FillPack(WorldState world)
        {
            while (!world.PlayerInventory.IsFull)
            {
                var id = world.PlayerInventory.NextItemId();
                world.PlayerInventory.TryAdd(new InventoryItem(id, "stone_" + id.Value, "Stone", 1));
            }
        }

        [Test]
        public void SoldSword_NeverComesBack_AndEachDelveKeepsItsOwn()
        {
            var world = NewWorld();
            Assert.That(DelveSiteRules.TryTakeSword(world, NearDelve, out var sword, out _), Is.True);
            world.MerchantGold = 100;
            Assert.That(new SettlementTradeService().TrySell(world, sword.TemplateId, 10).Success, Is.True);

            Assert.That(DelveSiteRules.ReadChest(world, NearDelve).Sword, Is.False);
            Assert.That(DelveSiteRules.TryTakeSword(world, NearDelve, out _, out _), Is.False);

            var overland = world.Overland;
            world = Reload(world);
            world.Overland = overland;
            Assert.That(DelveSiteRules.TryTakeSword(world, NearDelve, out _, out _), Is.False);
            Assert.That(DelveSiteRules.TryTakeSword(world, FarDelve, out _, out _), Is.True);
            Assert.That(DelveSiteRules.TryTakeSword(world, Town, out _, out _), Is.False, "a town has no delve chest");
        }

        [Test]
        public void FullPack_LeavesSwordAndKeyWhereTheyAre()
        {
            var world = NewWorld();
            FillPack(world);
            int before = world.PlayerInventory.Items.Count;
            Assert.That(DelveSiteRules.TryTakeSword(world, NearDelve, out _, out var line), Is.False);
            Assert.That(line, Does.Contain("full"));
            Assert.That(DelveSiteRules.TryTakeKey(world, NearDelve, out line), Is.False);
            Assert.That(line, Does.Contain("full"));
            Assert.That(world.PlayerInventory.Items.Count, Is.EqualTo(before));
            Assert.That(DelveSiteRules.ReadChest(world, NearDelve).Sword, Is.True);
            Assert.That(DelveSiteRules.KeyWaits(world, NearDelve), Is.True);

            world.PlayerInventory.TryRemove(world.PlayerInventory.Items.Last().TemplateId, 1);
            Assert.That(DelveSiteRules.TryTakeKey(world, NearDelve, out _), Is.True, "room in the pack is a fresh chance");
        }

        [Test]
        public void ShortAdventureDoor_WaitsForTheSage_ThenStaysOpenAcrossALoad()
        {
            var world = NewWorld();
            world.IsShortAdventure = true;
            world.MainQuest.Configure(1, NearDelve);
            Assert.That(DelveSiteRules.TryTakeKey(world, NearDelve, out _), Is.True);
            Assert.That(DelveSiteRules.TryOpenDoor(world, NearDelve, out _), Is.False, "act 1");
            Assert.That(world.PlayerInventory.Contains(WorldItemCatalog.TarnishedKeyTemplateId), Is.True, "the key is not spent early");

            world.MainQuest.Act = 3;
            Assert.That(DelveSiteRules.TryOpenDoor(world, NearDelve, out _), Is.True);
            Assert.That(world.PlayerInventory.Contains(WorldItemCatalog.TarnishedKeyTemplateId), Is.False);

            world = Reload(world);
            Assert.That(DelveSiteRules.TryOpenDoor(world, NearDelve, out var line), Is.True);
            Assert.That(line, Is.Null, "an open door has nothing to announce");
            Assert.That(DelveSiteRules.KeyWaits(world, NearDelve), Is.False);
        }

        [Test]
        public void Oath_OpensOnlyTheFinalDoor_AndKeepsTheKey()
        {
            var world = NewWorld();
            world.IsShortAdventure = true;
            world.MainQuest.Configure(1, NearDelve);
            world.MainQuest.Act = 3;
            world.MainQuest.HeardWitness = true;
            Assert.That(DelveSiteRules.TryTakeKey(world, NearDelve, out _), Is.True);
            Assert.That(world.MainQuest.TryOfferPact(false), Is.True);
            Assert.That(DelveSiteRules.TryOpenDoor(world, FarDelve, out _), Is.False);
            Assert.That(DelveSiteRules.TryOpenDoor(world, NearDelve, out _), Is.True);
            Assert.That(world.MainQuest.KeptPact, Is.True);
            Assert.That(world.PlayerInventory.Contains(WorldItemCatalog.TarnishedKeyTemplateId), Is.True);
        }

        [Test]
        public void Trap_FiresOnce_AndStaysDownAfterALoad()
        {
            var world = NewWorld();
            Assert.That(DelveSiteRules.TrySpringTrap(world, NearDelve), Is.True);
            Assert.That(DelveSiteRules.TrySpringTrap(world, NearDelve), Is.False);
            world = Reload(world);
            Assert.That(DelveSiteRules.TrySpringTrap(world, NearDelve), Is.False);
            Assert.That(DelveSiteRules.TrySpringTrap(world, FarDelve), Is.True);
        }

        [Test]
        public void SaveFromBeforeDelveState_KeepsLootedChestsEmpty()
        {
            var world = NewWorld();
            world.MainQuest.ClaimedDelveIds.Add(NearDelve);
            world.MainQuest.FinalDelveId = FarDelve;
            var data = WorldSaveMapper.ToData(world);
            data.schemaVersion = 2;
            data.delveSites = null;
            data.mainQuestUnlockedDoor = true;

            var loaded = WorldSaveMapper.ToWorld(data, new WorldFactory().Create(roomSeed: 17));
            loaded.Overland = world.Overland;
            Assert.That(DelveSiteRules.ReadChest(loaded, NearDelve).Sword, Is.False);
            Assert.That(DelveSiteRules.ReadChest(loaded, FarDelve).Sword, Is.True);
            Assert.That(DelveSiteRules.Read(loaded, FarDelve).DoorOpen, Is.True);
        }

        [Test]
        public void KeyIsAlwaysReachableBeforeTheSeal_OverManySeeds()
        {
            var generator = new MultiRoomDungeonGenerator();
            for (int seed = 0; seed < 300; seed++)
            {
                var layout = generator.Generate(seed * 7919);
                int boss = DelvePlan.BossRoomId(layout), key = DelvePlan.KeyRoomId(layout);
                var open = DelvePlan.DoorsBeforeTheSeal(layout).Keys;
                Assert.That(boss, Is.Not.EqualTo(layout.StartRoomId), $"seed {seed}");
                Assert.That(open, Has.Member(key).And.No.Member(boss), $"seed {seed}");
                Assert.That(open.Count, Is.EqualTo(layout.Rooms.Count - 1), $"seed {seed}: only the vault is sealed");
                Assert.That(layout.Doors.Count(d => d.FromRoomId != boss && d.ToRoomId != boss), Is.GreaterThan(0),
                    $"seed {seed}: the plate needs a corridor that is not the sealed one");
            }
        }
    }
}
