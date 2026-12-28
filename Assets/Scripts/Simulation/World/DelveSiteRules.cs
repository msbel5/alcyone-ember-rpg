using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Inventory;

namespace EmberCrpg.Simulation.World
{
    /// <summary>Chest, key, door and trap rules for the delve the player stands in. The answer always
    /// comes from <see cref="WorldState.DelveSites"/>, never from what the pack happens to hold.</summary>
    public static class DelveSiteRules
    {
        public const int TrapDamage = 8;

        /// <summary>The Warden of the short adventure. A prepared player needs one to two minutes (LiveFightRulesTests).</summary>
        public const int WardenHealth = 180;

        /// <summary>The Warden of the large world once the copper is read. Whoever comes to it has three delves and their swords
        /// behind them (WardenDuelTests).</summary>
        public const int LastWardenHealth = 300;

        public static bool IsDelve(WorldState world, ulong site)
        {
            if (world?.Overland == null) return false;
            foreach (var settlement in world.Overland.Settlements)
                if (settlement.Id.Value == site) return settlement.Kind == SettlementKind.Dungeon;
            return false;
        }

        /// <summary>Read-only view: an untouched delve has no row yet.</summary>
        public static DelveSiteState Read(WorldState world, ulong site)
        {
            if (world?.DelveSites != null)
                foreach (var row in world.DelveSites)
                    if (row.SettlementId == site) return row;
            return new DelveSiteState(site);
        }

        public static (bool Sword, bool Inscription) ReadChest(WorldState world, ulong site)
        {
            if (!IsDelve(world, site)) return default;
            var quest = world.MainQuest;
            return (!Read(world, site).SwordTaken,
                quest?.Act == 1 && quest.ClaimedDelveIds?.Contains(site) != true);
        }

        /// <summary>The sword stays in the chest when the pack has no room.</summary>
        public static bool TryTakeSword(WorldState world, ulong site, out InventoryItem sword, out string refusal)
        {
            sword = null;
            if (world?.PlayerInventory == null) { refusal = "No pack to carry loot."; return false; }
            if (!IsDelve(world, site)) { refusal = "There is no chest here."; return false; }
            if (Read(world, site).SwordTaken)
            {
                refusal = "The chest is empty. You already took its sword.";
                return false;
            }
            if (world.PlayerInventory.IsFull)
            {
                refusal = "Your pack is full. The sword stays in the chest.";
                return false;
            }
            world.PlayerInventory.TryAdd(sword = WorldItemCatalog.CreateWornIronSword(world.MintItem()));
            Touch(world, site).SwordTaken = true;
            refusal = null;
            return true;
        }

        public static bool KeyWaits(WorldState world, ulong site)
        {
            var state = Read(world, site);
            return !state.KeyTaken && !state.DoorOpen;
        }

        public static bool TryTakeKey(WorldState world, ulong site, out string line)
        {
            var pack = world?.PlayerInventory;
            if (pack == null) { line = "No pack for the key."; return false; }
            if (!KeyWaits(world, site)) { line = "The pedestal is empty."; return false; }
            if (pack.Contains(WorldItemCatalog.TarnishedKeyTemplateId))
            {
                line = "You already carry a tarnished key.";
                return false;
            }
            if (pack.IsFull)
            {
                line = "Your pack is full. The key stays on its pedestal.";
                return false;
            }
            pack.TryAdd(WorldItemCatalog.CreateTarnishedKey(world.MintItem()));
            Touch(world, site).KeyTaken = true;
            line = "You take the Tarnished Key. Somewhere below, a lock waits.";
            return true;
        }

        /// <summary>Opens the sealed door with the sworn pact or with the key. An open door asks for
        /// nothing again, and the short adventure keeps the key until the sage has read the names.</summary>
        public static bool TryOpenDoor(WorldState world, ulong site, out string line)
        {
            line = null;
            if (world?.PlayerInventory == null) return false;
            if (Read(world, site).DoorOpen) return true;
            var quest = world.MainQuest;
            if (world.IsShortAdventure && quest != null)
            {
                if (quest.Act != 3 || site != quest.FinalDelveId) return false;
                if (quest.TryKeepPact(site))
                {
                    Touch(world, site).DoorOpen = true;
                    line = "The Warden takes your oath and opens the seal. The three climb the old stair home. Return to town.";
                    return true;
                }
            }
            if (!world.PlayerInventory.TryRemove(WorldItemCatalog.TarnishedKeyTemplateId, 1)) return false;
            Touch(world, site).DoorOpen = true;
            line = "The Tarnished Key turns. The boss door grinds open.";
            return true;
        }

        /// <summary>The seal has fallen shut again, and the key lies where it lay the first time.</summary>
        public static void ShutAgain(WorldState world, ulong site)
        {
            var state = Touch(world, site);
            state.DoorOpen = state.KeyTaken = false;
        }

        /// <summary>It is open without a key, and nothing will shut it.</summary>
        public static void OpenForGood(WorldState world, ulong site) => Touch(world, site).DoorOpen = true;

        /// <summary>What the closed seal tells somebody without a key or an oath. Nothing the story needs dies with
        /// the people who know it: the stone names the way out, and it gives the reading when no sage lives.</summary>
        public static string ReadSeal(WorldState world, ulong site, bool sageLives)
        {
            var quest = world?.MainQuest;
            if (Quest.LastWatch.Waits(world, site)) return Quest.LastWatch.BeforeTheSeal(world, site);
            if (quest == null || !world.IsShortAdventure || site != quest.FinalDelveId)
                return "Locked. Somewhere in these halls lies its key.";
            if (quest.Act == 1)
                return "Three names are cut into the seal. There is a strip of copper in the first room.";
            if (quest.Act == 2 && (sageLives || !quest.TryConsultSage(out _)))
                return "The seal needs a name. Take the copper strip from the first room to the town sage.";
            if (quest.HeardWitness) return "Locked. The names on the seal are the names on the copper. Find the key, or keep an oath.";
            quest.HeardWitness = true;
            return "The names on the copper are the names on the seal. Below them is written: the watch ends when another takes it. "
                + (sageLives ? "The sage may know such an oath. Or find the key." : "The town may still know such an oath. Or find the key.");
        }

        /// <summary>A plate fires once and then stays down, on later visits too.</summary>
        public static bool TrySpringTrap(WorldState world, ulong site)
        {
            if (world == null || Read(world, site).TrapSprung) return false;
            Touch(world, site).TrapSprung = true;
            return true;
        }

        private static DelveSiteState Touch(WorldState world, ulong site)
        {
            world.DelveSites ??= new List<DelveSiteState>();
            foreach (var row in world.DelveSites)
                if (row.SettlementId == site) return row;
            var added = new DelveSiteState(site);
            world.DelveSites.Add(added);
            return added;
        }
    }
}
