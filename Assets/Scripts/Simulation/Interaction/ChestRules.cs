using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>The chests of a house. What lies in one is the people's of that house, and stays gone when it was taken.</summary>
    internal static class ChestRules
    {
        private const int ForcedChestIsHeard = 8, PickIsHeard = 2, LockedOneIn = 3;

        public static IReadOnlyList<Deed> Deeds(DeedScene at, TownThing chest)
        {
            if (at.StateOf(chest)?.Open == true) return new[] { Deed.Look, Deed.Shut }; // one looks into it as long as it stands open
            return IsLocked(at, chest) ? new[] { Deed.Open, Deed.Unlock, Deed.Pick, Deed.Force } : new[] { Deed.Open };
        }

        private static bool IsLocked(DeedScene at, TownThing chest)
        {
            var state = at.StateOf(chest);
            if (state != null && (state.Damage != FixtureDamage.None || state.Open)) return false;
            return state?.Locked ?? (chest.Id.Number % LockedOneIn == 0 && Household.KeeperOf(at.World, at.Town, chest.House) != null);
        }

        public static DeedVerdict Judge(DeedScene at, TownThing chest, DeedCommand wish)
        {
            var state = at.StateOf(chest);
            bool open = state?.Open == true, locked = IsLocked(at, chest);
            string whose = Household.NameOf(at.World, at.Town, chest.House, "chest");
            string warning = Household.KeeperOf(at.World, at.Town, chest.House) == null ? null : $"This is {whose}. Opening its lock is a crime if anybody sees you.";
            switch (wish.Verb)
            {
                case Deed.Look: return DeedVerdict.Fine;
                case Deed.Open:
                    if (open) return DeedVerdict.Refuse("open", "It is open.");
                    return locked ? DeedVerdict.Refuse("locked", "It is locked.") : DeedVerdict.Fine;
                case Deed.Shut: return open ? DeedVerdict.Fine : DeedVerdict.Refuse("shut", "It is shut.");
                case Deed.Take: return JudgeTake(at, chest, wish, state, whose);
                case Deed.Put:
                {
                    if (!open) return DeedVerdict.Refuse("shut", "Open it first.");
                    var refusal = LooseItemRules.CannotLetGo(at, wish);
                    if (refusal.HasValue) return refusal.Value;
                    var item = at.World.PlayerInventory.FindById(wish.Item);
                    return state.Contents.HasRoomFor(item.Part(item.Id, wish.Quantity, Goods.Outside(item, at.Actor.Id))) ? DeedVerdict.Fine : DeedVerdict.Refuse("full", "Nothing more fits in there.");
                }
            }
            if (!locked) return DeedVerdict.Refuse("unlocked", "It is not locked.");
            switch (wish.Verb)
            {
                case Deed.Unlock:
                    if (DoorRules.HasKey(at, chest.House)) return warning == null ? DeedVerdict.Fine : DeedVerdict.Warn(warning);
                    return DoorRules.HasSomeKey(at) ? DeedVerdict.Refuse("wrong_key", "None of your keys fits this lock.") : DeedVerdict.Refuse("no_key", "You have no key.");
                case Deed.Pick:
                    if (DoorRules.PicksOf(at) == null) return DeedVerdict.Refuse("no_tool", "You have nothing to pick a lock with.");
                    return DeedVerdict.Dice(DeedRules.Odds(at, "sleight_of_hand", "AGI", at.Actor.Stats.Agi, 10), warning);
                case Deed.Force:
                    return DeedVerdict.Dice(DeedRules.Odds(at, "athletics", "MIG", at.Actor.Stats.Mig, 10), warning == null ? null : warning + " It will be loud.");
                default: return DeedVerdict.Refuse("unknown", "A chest is not for that.");
            }
        }

        private static DeedVerdict JudgeTake(DeedScene at, TownThing chest, DeedCommand wish, FixtureState state, string whose)
        {
            if (state?.Open != true) return DeedVerdict.Refuse("shut", "Open it first.");
            var heap = state.Contents?.FindById(wish.Item);
            if (heap == null) return DeedVerdict.Refuse("gone", "That is not in there.");
            if (wish.Quantity < 1 || wish.Quantity > heap.Quantity) return DeedVerdict.Refuse("quantity", $"There are {heap.Quantity} of them.");
            if (at.World.PlayerInventory?.HasRoomFor(heap.Part(heap.Id, wish.Quantity, Goods.InHands(heap, at.Actor.Id))) != true) return DeedVerdict.Refuse("full", "Your pack has no room for that.");
            return IsFree(at, chest, heap, wish.Quantity) ? DeedVerdict.Fine : DeedVerdict.Warn($"It lies in {whose} and is not yours. Taking it is theft.");
        }

        // Nobody's, one's own, or something to eat the host has offered.
        private static bool IsFree(DeedScene at, TownThing chest, InventoryItem heap, int quantity)
            => heap.Owner.IsEmpty || heap.Owner.Equals(at.Actor.Id)
                || PackConsumable.For(heap.TemplateId).IsFood && Household.PermitOf(at.World, at.Town.KeyOf(chest.House), at.Actor.Id)?.Gifts >= quantity;

        public static DeedResult Do(DeedScene at, TownThing chest, DeedCommand wish, bool success)
        {
            string whose = Household.NameOf(at.World, at.Town, chest.House, "chest");
            var keeper = Household.KeeperOf(at.World, at.Town, chest.House);
            switch (wish.Verb)
            {
                case Deed.Look: return new DeedResult(true, "ok", IsLocked(at, chest) ? $"This is {whose}. It is locked." : at.StateOf(chest)?.Open == true ? Inside(at.StateOf(chest)) : $"This is {whose}. It is shut.");
                case Deed.Open:
                {
                    var state = DeedRules.Change(at, chest);
                    state.Contents ??= HouseStores.Fill(at, chest, keeper);
                    state.Open = true;
                    return new DeedResult(true, "ok", "You lift the lid. " + Inside(state));
                }
                case Deed.Shut:
                    DeedRules.Change(at, chest).Open = false;
                    return new DeedResult(true, "ok", "You close the lid.");
                case Deed.Take: return Take(at, chest, wish);
                case Deed.Put:
                {
                    var state = DeedRules.Change(at, chest);
                    var item = at.World.PlayerInventory.FindById(wish.Item);
                    var piece = Goods.Piece(at.World, item, wish.Quantity, Goods.Outside(item, at.Actor.Id));
                    LooseItemRules.LetGoOf(at.World, item);
                    at.World.PlayerInventory.TryRemove(wish.Item, wish.Quantity);
                    state.Contents.TryAdd(piece);
                    if (state.Missing == piece.DisplayName && keeper != null && piece.Owner.Equals(keeper.Id)) state.Missing = null; // brought back before anybody noticed
                    return new DeedResult(true, "ok", $"You put {Goods.Amount(item, wish.Quantity)} into the chest.");
                }
                default:
                {
                    if (success) DeedRules.Change(at, chest).Locked = false;
                    if (success && wish.Verb == Deed.Force) at.StateOf(chest).Damage = FixtureDamage.LockBroken;
                    bool loud = wish.Verb == Deed.Force;
                    string text = wish.Verb == Deed.Unlock ? "The key turns." : !success ? "The lock holds." : loud ? "The lock breaks." : "The lock gives way with a click.";
                    return new DeedResult(true, "ok", text, DeedRules.Commit(at, chest, PropertyCrime.BreakIn, $"open the lock of {whose}", PropertyCrimeRules.BreakInFine,
                        wish.Verb == Deed.Unlock ? null : loud ? $"somebody breaking wood in {Household.NameOf(at.World, at.Town, chest.House)}" : $"metal scratching in {Household.NameOf(at.World, at.Town, chest.House)}",
                        loud ? ForcedChestIsHeard : PickIsHeard));
                }
            }
        }

        private static string Inside(FixtureState chest) => chest.Contents.Items.Count == 0 ? "It is empty."
            : "Inside: " + string.Join(", ", System.Linq.Enumerable.Select(chest.Contents.Items, item => item.Quantity + " " + item.DisplayName.ToLowerInvariant())) + ".";

        private static DeedResult Take(DeedScene at, TownThing chest, DeedCommand wish)
        {
            var state = at.StateOf(chest);
            var heap = state.Contents.FindById(wish.Item);
            bool free = IsFree(at, chest, heap, wish.Quantity), gift = free && !heap.Owner.IsEmpty && !heap.Owner.Equals(at.Actor.Id);
            var piece = Goods.Piece(at.World, heap, wish.Quantity, gift ? default : Goods.InHands(heap, at.Actor.Id));
            string text = $"You take {Goods.Amount(heap, wish.Quantity)}.";
            var owner = at.World.Actors.TryGet(heap.Owner, out var known) ? known : null;
            state.Contents.TryRemove(wish.Item, wish.Quantity);
            at.World.PlayerInventory.TryAdd(piece);
            DeedRules.Change(at, chest);
            if (gift) Household.PermitOf(at.World, at.Town.KeyOf(chest.House), at.Actor.Id).Gifts -= wish.Quantity;
            if (free) return new DeedResult(true, "ok", text);
            state.Missing = heap.DisplayName;
            return new DeedResult(true, "ok", text, LooseItemRules.Steal(at, at.Town.KeyOf(chest.House), owner, heap, wish.Quantity));
        }
    }
}
