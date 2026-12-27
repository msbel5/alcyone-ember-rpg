using System;
using System.Collections.Generic;
using EmberCrpg.Data.Recipes;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Living.Actions;

namespace EmberCrpg.Simulation.Inventory
{
    public readonly struct TradeSeedItem
    {
        public readonly string TemplateId;
        public readonly string DisplayName;
        public readonly int Quantity;
        /// <summary>"food", "ore" and the like, as the market calls it.</summary>
        public readonly string Category;

        public TradeSeedItem(string templateId, string displayName, int quantity, string category = null)
        {
            Category = category ?? string.Empty;
            TemplateId = templateId ?? string.Empty;
            DisplayName = displayName ?? string.Empty;
            Quantity = quantity;
        }
    }

    public readonly struct TradeOperationResult
    {
        public readonly bool Success;
        public readonly string Message;

        public TradeOperationResult(bool success, string message)
        {
            Success = success;
            Message = message ?? string.Empty;
        }
    }

    /// <summary>
    /// One shop: its own shelf, plus what the town makes and needs for its work. Those town goods exist once, in the
    /// town store, so a smith, a cook and a customer all draw on the same units. A trade that cannot be completed in
    /// full changes nothing on either side.
    /// </summary>
    /// <remarks>Without a shop both use the one shelf and purse of older games, which only the slice scenes still have.</remarks>
    public sealed class SettlementTradeService
    {
        private static readonly HashSet<string> TownTags = CollectTownTags();

        /// <summary>Its grain, and the goods that go into and come out of its workshops.</summary>
        public static IReadOnlyCollection<string> TownGoods => TownTags;

        private static HashSet<string> CollectTownTags()
        {
            var tags = new HashSet<string>(StringComparer.Ordinal) { TownStore.Grain };
            foreach (var recipe in ProductionRecipeRegistry.AllRecipes())
            {
                foreach (var input in recipe.Inputs) tags.Add(input.ItemTag);
                foreach (var output in recipe.Outputs) tags.Add(output.ItemTag);
            }
            return tags;
        }

        /// <summary>Units in the town store that nobody has claimed yet. A town does not sell the bread of the next days.</summary>
        public static int TownStock(WorldState world, SiteId town, string templateId)
        {
            var pile = StoreOf(world, town, templateId);
            return pile == null ? 0 : Math.Max(0, pile.Get(templateId) - (world.Reservations?.ReservedCount(town.Value, templateId) ?? 0)
                - (templateId == TownStore.Grain && Residents.TryTownOf(town, out var settlement) ? TownStore.Keeps(world, settlement) : 0));
        }

        private static StockpileComponent StoreOf(WorldState world, SiteId town, string templateId)
            => templateId != null && TownTags.Contains(templateId) ? FoodOperations.FindPile(world, town.Value) : null;

        public void EnsureMerchantStock(WorldState world, IReadOnlyList<TradeSeedItem> seedItems)
        {
            if (world == null || world.MerchantStoreSeeded || world.MerchantInventory == null || seedItems == null)
                return;

            for (int i = 0; i < seedItems.Count; i++)
            {
                var seed = seedItems[i];
                if (string.IsNullOrWhiteSpace(seed.TemplateId) || string.IsNullOrWhiteSpace(seed.DisplayName) || seed.Quantity <= 0)
                    continue;
                if (world.MerchantInventory.Contains(seed.TemplateId))
                    continue;
                if (!world.MerchantInventory.TryAdd(new InventoryItem(world.MintItem(), seed.TemplateId, seed.DisplayName, seed.Quantity)))
                    break;
            }

            world.MerchantStoreSeeded = true;
        }

        public int ComputeBuyPrice(int basePrice, int presence)
        {
            return ApplyFactor(basePrice, 1.20 - PresenceDelta(presence));
        }

        public int ComputeSellPrice(int basePrice, int presence)
        {
            return ApplyFactor(basePrice, 0.55 + PresenceDelta(presence) * 0.5);
        }

        public TradeOperationResult TryBuy(WorldState world, string templateId, int unitPrice, int quantity = 1,
            ItemId itemId = default, SiteId town = default, Shop shop = null)
        {
            if (world == null || world.PlayerInventory == null || shop == null && world.MerchantInventory == null)
                return new TradeOperationResult(false, "Trade state is unavailable.");
            if (quantity < 1 || unitPrice < 1)
                return new TradeOperationResult(false, "Choose how many you want.");

            var shelf = shop?.Stock ?? world.MerchantInventory;
            var item = Find(shelf, templateId, itemId, null);
            int fromShelf = Math.Min(quantity, item?.Quantity ?? 0);
            int fromTown = quantity - fromShelf;
            var stockpile = StoreOf(world, town, templateId);
            int townStock = TownStock(world, town, templateId);
            if (fromTown > townStock)
            {
                int left = (item?.Quantity ?? 0) + townStock;
                return new TradeOperationResult(false, left == 0 ? "That item is no longer in stock." : "Only " + left + " left in stock.");
            }
            long total = (long)unitPrice * quantity;
            if (world.PlayerGold < total)
                return new TradeOperationResult(false, "You do not have enough gold.");

            var name = item?.DisplayName ?? NameFor(world, templateId);
            var wanted = item ?? new InventoryItem(default, templateId, name, quantity); // the town store knows goods and no things
            if (!world.PlayerInventory.HasRoomFor(wanted))
                return new TradeOperationResult(false, "Your pack has no room for that purchase.");

            // Everything was checked above, so from here on nothing can fail half way. A whole heap stays the heap it was, and
            // stolen goods stay stolen in every hand.
            var bought = wanted.Part(item != null && fromTown == 0 && quantity == item.Quantity ? item.Id : world.MintItem(), quantity, wanted.Owner);
            if (fromShelf > 0) shelf.TryRemove(item.Id, fromShelf);
            if (fromTown > 0) stockpile.Remove(templateId, fromTown);
            world.PlayerInventory.TryAdd(bought);
            world.PlayerGold -= (int)total;
            if (shop != null) shop.Gold += (int)total; else world.MerchantGold += (int)total;
            world.LastNarrative = "Bought " + Amount(name, quantity) + " for " + total + " gp.";
            return new TradeOperationResult(true, world.LastNarrative);
        }

        public TradeOperationResult TrySell(WorldState world, string templateId, int unitPrice, int quantity = 1,
            ItemId itemId = default, SiteId town = default, Shop shop = null)
        {
            if (world == null || world.PlayerInventory == null || shop == null && world.MerchantInventory == null)
                return new TradeOperationResult(false, "Trade state is unavailable.");
            if (quantity < 1 || unitPrice < 1)
                return new TradeOperationResult(false, "Choose how many you want.");

            var item = Find(world.PlayerInventory, templateId, itemId, world.PlayerEquipment);
            if (item == null)
                return new TradeOperationResult(false, "You are no longer carrying that item.");
            if (item.IsEquipment && world.PlayerEquipment != null && world.PlayerEquipment.IsEquipped(item.Id))
                return new TradeOperationResult(false, "Unequip that item before selling it.");
            if (item.Quantity < quantity)
                return new TradeOperationResult(false, "You only carry " + item.Quantity + ".");
            long total = (long)unitPrice * quantity;
            if ((shop?.Gold ?? world.MerchantGold) < total)
                return new TradeOperationResult(false, "The merchant cannot cover that price.");

            if (shop != null && !item.Owner.IsEmpty && item.Owner.Equals(shop.Keeper))
                return new TradeOperationResult(false, "That is mine, and it was not for sale. Put it back.");
            var shelf = shop?.Stock ?? world.MerchantInventory;
            // The town store keeps no names, so what was stolen is not mixed into it.
            var stockpile = item.Owner.IsEmpty ? StoreOf(world, town, templateId) : null;
            if (stockpile == null && !shelf.HasRoomFor(item))
                return new TradeOperationResult(false, "The merchant has no room for more stock.");

            var sold = stockpile != null ? item : Interaction.Goods.Piece(world, item, quantity, item.Owner);
            world.PlayerInventory.TryRemove(item.Id, quantity);
            if (stockpile != null) stockpile.Add(templateId, quantity);
            else shelf.TryAdd(sold);
            world.PlayerGold += (int)total;
            if (shop != null) shop.Gold -= (int)total; else world.MerchantGold -= (int)total;
            world.LastNarrative = "Sold " + Amount(sold.DisplayName, quantity) + " for " + total + " gp.";
            return new TradeOperationResult(true, world.LastNarrative);
        }

        private static string Amount(string name, int quantity) => quantity == 1 ? name : quantity + " " + name;

        // The town store keeps tags, not items. A copy anybody holds knows its proper name.
        internal static string NameFor(WorldState world, string templateId)
        {
            var known = Find(world.PlayerInventory, templateId, default, null);
            if (known != null) return known.DisplayName;
            var words = templateId.Split('_');
            for (int i = 0; i < words.Length; i++)
                if (words[i].Length > 0) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words);
        }

        private static double PresenceDelta(int presence)
        {
            var normalized = (presence - 50) * 0.004;
            if (normalized < -0.18) return -0.18;
            if (normalized > 0.18) return 0.18;
            return normalized;
        }

        private static int ApplyFactor(int basePrice, double factor)
        {
            var price = (int)Math.Floor(basePrice * factor);
            return price < 1 ? 1 : price;
        }

        // The very item when it is named, else the first of its kind, one that is not worn if there is a choice.
        private static InventoryItem Find(InventoryState inventory, string templateId, ItemId itemId, EquipmentState worn)
        {
            if (string.IsNullOrWhiteSpace(templateId)) return null;
            InventoryItem first = null;
            foreach (var item in inventory.Items)
            {
                if (item == null || !string.Equals(item.TemplateId, templateId, StringComparison.Ordinal)) continue;
                if (!itemId.IsEmpty && !item.Id.Equals(itemId)) continue;
                if (worn == null || !worn.IsEquipped(item.Id)) return item;
                first ??= item;
            }
            return first;
        }
    }
}
