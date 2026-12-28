using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>
    /// Finds what a typed wish means here: the door the player stands at, the bread in the open chest. It chooses only among
    /// what is within reach, so a sentence can do nothing the key could not do. What it finds goes to DeedRules like
    /// everything else.
    /// </summary>
    public static class DeedFinder
    {
        /// <summary>False when the sentence is not about anything here and is better left to talk. Else either a command, or
        /// the reason why there is none.</summary>
        public static bool TryFind(DeedScene at, DeedWish wish, out DeedCommand command, out string answer)
        {
            command = default;
            answer = null;
            if (wish.Verb == Deed.Take) return TryFindTake(at, wish, out command, out answer);
            if (wish.Thing == FixtureKind.Animal)
            {
                var animal = AnimalRules.Named(at, wish.Words);
                if (animal == null) answer = "There is no such animal within reach.";
                else command = new DeedCommand(wish.Verb, AnimalRules.IdOf(at.Town, animal), agreed: wish.Agreed);
                return true;
            }
            if (wish.Thing == FixtureKind.Crop)
            {
                var crop = CropRules.Near(at, ripe: wish.Verb != Deed.Look);
                if (crop.IsEmpty) crop = CropRules.Near(at, ripe: false); // and that says when it will be ripe
                if (crop.IsEmpty) answer = "Nothing grows within reach.";
                else command = new DeedCommand(wish.Verb, crop, agreed: wish.Agreed);
                return true;
            }
            if (wish.Thing == FixtureKind.Seal)
            {
                if (SealRules.Deeds(at).Count == 0) return false; // no such stone here, and words about life and doors are talk
                command = new DeedCommand(wish.Verb, SealRules.IdOf(at.Town.Town.Value), agreed: wish.Agreed);
                return true;
            }
            var item = default(InventoryItem);
            if (wish.Verb == Deed.Put || wish.Verb == Deed.Drop)
            {
                item = Named(at.World.PlayerInventory?.Items, wish.Words);
                if (item == null) return false; // "I drop the subject"
                if (wish.Verb == Deed.Drop)
                {
                    command = new DeedCommand(Deed.Drop, default, item.Id, Count(wish, item), wish.Agreed);
                    return true;
                }
            }
            if (!TryFindThing(at, wish, out var thing))
            {
                answer = wish.Thing == FixtureKind.Bed && at.House >= 0 && at.Floor == 0 && at.Town.Plan.UpperOf(at.House) >= 0 ? "The beds of this house are upstairs."
                    : $"There is no {wish.Thing.ToString().ToLowerInvariant()} within reach.";
                return true;
            }
            var verb = wish.Verb == Deed.Open && thing.Id.Kind == FixtureKind.Chest && at.StateOf(thing)?.Open == true ? Deed.Look : wish.Verb; // searching an open chest
            command = new DeedCommand(verb, thing.Id, item?.Id ?? default, item == null ? 1 : Count(wish, item), wish.Agreed);
            return true;
        }

        private static bool TryFindThing(DeedScene at, DeedWish wish, out TownThing found)
        {
            var things = TownThings.Near(at).FindAll(thing => thing.Id.Kind == wish.Thing);
            if (wish.Verb == Deed.Rise) things.RemoveAll(seat => at.StateOf(seat)?.Open != true);
            var named = UseIn(wish.Words);
            if (named.HasValue) things.RemoveAll(thing => at.Town.Plan.UseOf(thing.House) != named.Value || thing.House < 0);
            // "the locked door" is not the open one beside it.
            if (Regex.IsMatch(wish.Words, @"\blocked\b") && things.Exists(IsShut)) things.RemoveAll(thing => !IsShut(thing));
            found = things.Count > 0 ? things[0] : default;
            return things.Count > 0;

            bool IsShut(TownThing thing) => at.StateOf(thing)?.Open != true;
        }

        private static readonly (string Word, HouseUse Use)[] HouseWords =
        {
            (@"inn|tavern", HouseUse.Inn), (@"temple|shrine", HouseUse.Temple), (@"shop|forge|smithy", HouseUse.Shop), (@"market", HouseUse.Market), (@"granary|grain store", HouseUse.Granary),
            (@"watch ?house|guard ?house", HouseUse.Watch), (@"study|library", HouseUse.Study), (@"harbour store|warehouse", HouseUse.Harbour),
        };

        private static HouseUse? UseIn(string words)
        {
            foreach (var row in HouseWords) if (Regex.IsMatch(words, $@"\b(?:{row.Word})\b")) return row.Use;
            return null;
        }

        // What lies about comes before what lies in a chest that stands open.
        private static bool TryFindTake(DeedScene at, DeedWish wish, out DeedCommand command, out string answer)
        {
            command = default;
            answer = null;
            var choices = new List<(DeedCommand Command, string Name)>();
            foreach (var loose in at.World.LooseItems)
                if (LooseItemRules.IsInReach(at, loose) && DeedWords.Mentions(wish.Words, loose.Item.DisplayName))
                    choices.Add((new DeedCommand(Deed.Take, default, loose.Item.Id, Count(wish, loose.Item), wish.Agreed), loose.Item.DisplayName));
            var chests = TownThings.Near(at).FindAll(thing => thing.Id.Kind == FixtureKind.Chest);
            foreach (var chest in chests)
                if (at.StateOf(chest) is { Open: true, Contents: { } contents })
                    foreach (var item in contents.Items)
                        if (DeedWords.Mentions(wish.Words, item.DisplayName)) choices.Add((new DeedCommand(Deed.Take, chest.Id, item.Id, Count(wish, item), wish.Agreed), item.DisplayName));
            if (CropRules.Near(at, ripe: true) is { IsEmpty: false } crop && (wish.Thing == FixtureKind.Crop || DeedWords.Mentions(wish.Words, CropRules.NameOf(at, crop))))
                choices.Add((new DeedCommand(Deed.Take, crop, agreed: wish.Agreed), CropRules.NameOf(at, crop)));
            if (choices.Count == 0)
            {
                if (wish.Thing != FixtureKind.Crop && !HouseStores.KnowsOf(wish.Words)) return false; // "I take my leave"
                answer = chests.Exists(chest => at.StateOf(chest)?.Open != true) ? "You see nothing like that. The chest is shut." : "You see nothing like that within reach.";
                return true;
            }
            var names = choices.Select(choice => choice.Name).Distinct().ToList();
            if (names.Count > 1) answer = "Which one? " + string.Join(", ", names) + ".";
            else command = choices[0].Command;
            return true;
        }

        private static InventoryItem Named(IReadOnlyList<InventoryItem> goods, string words) => goods?.FirstOrDefault(item => DeedWords.Mentions(words, item.DisplayName));

        // More than there is stays more than there is: the rules say no to that.
        private static int Count(DeedWish wish, InventoryItem item) => wish.Quantity == 0 ? item.Quantity : wish.Quantity;
    }
}
