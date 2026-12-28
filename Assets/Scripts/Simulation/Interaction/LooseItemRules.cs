using System;
using System.Globalization;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>What lies about: taking it up, letting it fall, putting it on a table.</summary>
    public static class LooseItemRules
    {
        private const float Reach = 2f;

        public static LooseItem Find(DeedScene at, ItemId id)
            => at.World.LooseItems.Find(loose => loose.Town == at.Town.Town.Value && loose.Item.Id.Equals(id));

        public static bool IsInReach(DeedScene at, LooseItem loose)
        {
            float x = loose.X - at.X, z = loose.Z - at.Z;
            if (loose.Town != at.Town.Town.Value || x * x + z * z > Reach * Reach) return false;
            int house = at.House;
            return house == at.Town.Plan.HouseAt(loose.X, loose.Z, FloorOf(loose.Y)) && (house < 0 || at.HasOpenWayTo(loose.X, loose.Z, house));
        }

        private static int FloorOf(float high) => high > WorldDirector.HouseStair.Storey / 2f ? 1 : 0;

        public static DeedVerdict Judge(DeedScene at, DeedCommand wish)
        {
            if (wish.Verb == Deed.Drop) return CannotLetGo(at, wish) ?? DeedVerdict.Fine;
            if (wish.Verb != Deed.Take && wish.Verb != Deed.Look) return DeedVerdict.Refuse("unknown", "Say what you want to do it to.");
            var loose = Find(at, wish.Item);
            if (loose == null) return DeedVerdict.Refuse("gone", "That does not lie here.");
            if (!IsInReach(at, loose)) return DeedVerdict.Refuse("far", "Get closer first.");
            if (wish.Verb == Deed.Look) return DeedVerdict.Fine;
            if (wish.Quantity < 1 || wish.Quantity > loose.Item.Quantity) return DeedVerdict.Refuse("quantity", $"There are {loose.Item.Quantity} of them.");
            if (at.World.PlayerInventory?.HasRoomFor(loose.Item.Part(loose.Item.Id, wish.Quantity, Goods.InHands(loose.Item, at.Actor.Id))) != true) return DeedVerdict.Refuse("full", "Your pack has no room for that.");
            return loose.Item.Owner.IsEmpty || loose.Item.Owner.Equals(at.Actor.Id) ? DeedVerdict.Fine : DeedVerdict.Warn("That belongs to somebody else. Taking it is theft.");
        }

        /// <summary>Why this cannot leave the pack, or null.</summary>
        public static DeedVerdict? CannotLetGo(DeedScene at, DeedCommand wish)
        {
            var item = at.World.PlayerInventory?.FindById(wish.Item);
            if (item == null) return DeedVerdict.Refuse("not_carried", "You are not carrying that.");
            if (wish.Quantity < 1 || wish.Quantity > item.Quantity) return DeedVerdict.Refuse("quantity", $"You carry {item.Quantity}.");
            if (at.World.PlayerEquipment?.IsEquipped(item.Id) == true && !Inventory.LanternRules.IsLantern(item)) return DeedVerdict.Refuse("worn", "Take it off first.");
            return null;
        }

        public static DeedVerdict JudgeTable(DeedScene at, TownThing table, DeedCommand wish)
        {
            if (wish.Verb == Deed.Look) return DeedVerdict.Fine;
            return wish.Verb == Deed.Put ? CannotLetGo(at, wish) ?? DeedVerdict.Fine : DeedVerdict.Refuse("unknown", "A table is for putting things on.");
        }

        public static DeedResult Do(DeedScene at, DeedCommand wish)
        {
            if (wish.Verb == Deed.Drop) return LetGo(at, wish, at.X, 0f, at.Z, "You put {0} down."); // shortcut: from a step it slides up to the landing, give it the height of the step when somebody minds
            var loose = Find(at, wish.Item);
            if (wish.Verb == Deed.Look) return new DeedResult(true, "ok", $"{loose.Item.DisplayName}, {loose.Item.Quantity}.");
            var piece = Goods.Piece(at.World, loose.Item, wish.Quantity, Goods.InHands(loose.Item, at.Actor.Id));
            var owner = at.World.Actors.TryGet(loose.Item.Owner, out var known) && known != at.Actor ? known : null;
            string text = $"You take {Goods.Amount(loose.Item, wish.Quantity)}.";
            loose.Item.RemoveQuantity(wish.Quantity);
            if (loose.Item.Quantity == 0) at.World.LooseItems.Remove(loose);
            at.World.PlayerInventory.TryAdd(piece);
            if (Inventory.LanternRules.Burns(at.World, loose)) at.World.PlayerEquipment.Equip(EquipmentSlot.OffHand, piece.Id); // nobody puts a flame into a pack
            int house = at.House;
            return new DeedResult(true, "ok", text, owner == null ? CrimeOutcome.NoCrime : Steal(at, house < 0 ? at.Town.Town.Value : at.Town.KeyOf(house), owner, piece, wish.Quantity));
        }

        public static DeedResult PutOn(DeedScene at, TownThing table, DeedCommand wish)
            => wish.Verb == Deed.Look ? new DeedResult(true, "ok", "A table.") : LetGo(at, wish, table.X, table.Top, table.Z, "You put {0} on the table.");

        // Several things in one spot lie round it, as far as the room goes.
        private static DeedResult LetGo(DeedScene at, DeedCommand wish, float x, float y, float z, string text)
        {
            var item = at.World.PlayerInventory.FindById(wish.Item);
            var piece = Goods.Piece(at.World, item, wish.Quantity, Goods.Outside(item, at.Actor.Id));
            string done = string.Format(CultureInfo.InvariantCulture, text, Goods.Amount(item, wish.Quantity));
            var (lieX, lieZ) = (x, z);
            for (int i = 0; i < 8; i++)
            {
                (lieX, lieZ) = i == 0 ? (x, z) : (x + (float)Math.Cos(i * 2.4) * 0.35f, z + (float)Math.Sin(i * 2.4) * 0.35f);
                bool taken = at.World.LooseItems.Exists(other => other.Town == at.Town.Town.Value && FloorOf(other.Y) == at.Floor && Math.Abs(other.X - lieX) < 0.2f && Math.Abs(other.Z - lieZ) < 0.2f);
                if (!taken && at.Town.Plan.HouseAt(lieX, lieZ, at.Floor) == at.Town.Plan.HouseAt(x, z, at.Floor)) break;
            }
            LetGoOf(at.World, item);
            at.World.PlayerInventory.TryRemove(wish.Item, wish.Quantity);
            at.World.LooseItems.Add(new LooseItem { Item = piece, Town = at.Town.Town.Value, X = lieX, Y = y + at.Floor * WorldDirector.HouseStair.Storey, Z = lieZ });
            return new DeedResult(true, "ok", done);
        }

        /// <summary>What leaves the pack leaves the hand as well.</summary>
        internal static void LetGoOf(WorldState world, InventoryItem item)
        {
            if (world.PlayerEquipment?.IsEquipped(item.Id) == true) world.PlayerEquipment.Unequip(item.EquipmentSlot);
        }

        /// <summary>Whoever sees it remembers what was taken and from whom.</summary>
        public static CrimeOutcome Steal(DeedScene at, ulong house, ActorRecord owner, InventoryItem item, int quantity)
        {
            if (owner == null) return CrimeOutcome.NoCrime;
            string deed = $"take {item.DisplayName.ToLowerInvariant()} that belongs to {owner.Name}", matter = PropertyCrimeRules.MatterOf(at.World, PropertyCrime.Theft, house, deed, at.World.Time);
            var outcome = PropertyCrimeRules.Commit(at.World, PropertyCrime.Theft, house, owner, deed, PropertyCrimeRules.SmallestTheftFine * quantity, at.Cell, at.World.Time, at.Present);
            if (at.House >= 0) FirstReaction.Startle(at, at.House, PropertyCrime.Theft, matter); // in the open nobody runs from a loaf
            return outcome;
        }
    }
}
