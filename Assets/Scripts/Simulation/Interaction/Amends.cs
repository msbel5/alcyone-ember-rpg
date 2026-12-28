using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>
    /// The player owns up to somebody and makes it good: brings back what is theirs, or pays for what was broken. It settles the matter
    /// between the two and with everybody who only saw it. What the watch has already written down stays written down.
    /// </summary>
    public static class Amends
    {
        public const string Memory = "amends";

        /// <summary>What the player carries that belongs to this person.</summary>
        public static List<InventoryItem> GoodsOf(WorldState world, ActorRecord owner) => world.PlayerInventory.Items.Where(item => item.Owner.Equals(owner.Id)).ToList();

        /// <summary>What the player broke in this person's house and nobody has mended or paid for.</summary>
        public static List<FixtureState> DamageTo(WorldState world, ActorRecord owner)
        {
            var player = CompanionService.FindPlayer(world);
            return player == null ? new List<FixtureState>() : world.Fixtures.Rows.Where(row => row.Trace != null && row.Trace.By.Equals(player.Id) && row.Keeper.Equals(owner.Id) && row.Damage != FixtureDamage.None).ToList();
        }

        public static int PriceOf(IEnumerable<FixtureState> damage) => damage.Sum(row => row.Trace.Fine);

        /// <summary>Everything of theirs goes back to where it lay: into their chest, else over their counter.</summary>
        public static string GiveBack(WorldState world, ActorRecord owner)
        {
            var goods = GoodsOf(world, owner);
            if (goods.Count == 0) return "You have nothing of mine.";
            foreach (var item in goods)
            {
                var piece = Goods.Piece(world, item, item.Quantity, owner.Id);
                LooseItemRules.LetGoOf(world, item);
                world.PlayerInventory.TryRemove(item.Id, item.Quantity);
                var chest = world.Fixtures.Rows.FirstOrDefault(row => row.Keeper.Equals(owner.Id) && row.Contents?.TryAdd(piece) == true);
                if (chest == null) ShopRules.OfKeeper(world, owner.Id)?.Stock.TryAdd(Goods.Piece(world, piece, piece.Quantity, default)); // shortcut: whoever has neither chest nor counter uses it up
            }
            foreach (var row in world.Fixtures.Rows) if (row.Keeper.Equals(owner.Id)) row.Missing = null; // nothing is left to be missed
            string what = string.Join(" and ", goods.Select(item => item.DisplayName.ToLowerInvariant()).Distinct());
            foreach (ulong house in HousesOf(world, owner)) Settle(world, "theft/" + house.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/");
            Keep(world, owner, "brought back my " + what);
            return $"My {what}. So it was you. You brought it back, and that counts for something. We will not speak of it again.";
        }

        /// <summary>The whole price or nothing. They send for somebody, and it is mended the same day.</summary>
        public static string PayForRepair(WorldState world, ActorRecord owner)
        {
            var damage = DamageTo(world, owner);
            int price = PriceOf(damage);
            if (damage.Count == 0) return "There is nothing broken here that you would have to pay for.";
            if (world.PlayerGold < price) return $"That costs {price} gold, and you have {world.PlayerGold}. Come back when you have it.";
            world.PlayerGold -= price;
            string what = string.Join(" and ", damage.Select(row => row.Id.Kind.ToString().ToLowerInvariant()).Distinct());
            foreach (var row in damage)
            {
                Settle(world, row.Trace.Matter);
                row.Trace = null;
                row.Damage = FixtureDamage.None;
                row.Mended++;
                row.Open = false;
                row.Locked = null;
                row.ChangedAt = world.Time.TotalMinutes;
                row.ChangedBy = owner.Id;
            }
            Keep(world, owner, $"paid for my broken {what}");
            return $"{price} gold. That covers the joiner and my trouble. So it was you. You could have said nothing, and you did not. We are even.";
        }

        private static IEnumerable<ulong> HousesOf(WorldState world, ActorRecord owner) => world.Fixtures.Rows.Where(row => row.Keeper.Equals(owner.Id)).Select(row => row.Id.HouseKey).Distinct();

        private static void Keep(WorldState world, ActorRecord owner, string words)
            => world.NpcMemory.GetOrCreate(owner.Id).RecordEvent(new InteractionEvent(world.Time, Memory, CompanionService.FindPlayer(world)?.Id ?? default, words, string.Empty, 0, owner.Position));

        // Nobody runs to the watch with it any more, and nobody holds it against the player.
        private static void Settle(WorldState world, string matter)
        {
            foreach (var person in world.Actors.Records)
                if (world.NpcMemory.TryGet(person.Id, out var memory) && memory.Remembers(PlayerCrimeRules.Seen))
                    foreach (var known in memory.Events.Where(known => known.EventType == PlayerCrimeRules.Seen && known.ItemTemplateId.StartsWith(matter, StringComparison.Ordinal)).ToList())
                        PlayerCrimeRules.Settle(world, known.ItemTemplateId);
        }
    }
}
