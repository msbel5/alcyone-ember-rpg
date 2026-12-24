using System;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Process;

namespace EmberCrpg.Simulation.Inventory
{
    public sealed class SettlementCraftingService
    {
        private readonly RecipeSystem _recipeSystem = new RecipeSystem();

        public bool CanCraft(RecipeDef recipe, InventoryState inventory)
        {
            if (recipe == null || inventory == null)
                return false;

            for (int i = 0; i < recipe.Inputs.Count; i++)
            {
                var input = recipe.Inputs[i];
                if (CountQuantity(inventory, input.ItemTag) < input.Quantity)
                    return false;
            }

            return true;
        }

        public bool TryCraft(
            WorldState world,
            RecipeDef recipe,
            ActorId actorId,
            Func<string, string> displayNameResolver,
            out string message,
            SiteId town = default)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (recipe == null) throw new ArgumentNullException(nameof(recipe));
            if (displayNameResolver == null) throw new ArgumentNullException(nameof(displayNameResolver));

            world.EnsureInvariants();
            if (world.PlayerInventory == null)
            {
                message = "No player inventory is available.";
                return false;
            }

            if (!TryFindWorksite(world.Worksites, recipe.WorksiteKind, town, out var worksite))
            {
                message = "There is no " + recipe.WorksiteKind + " here.";
                return false;
            }
            if (CanCraft(recipe, world.PlayerInventory) && !HasRoomForOutput(recipe, world.PlayerInventory, displayNameResolver))
            {
                message = "Make room in your pack first.";
                return false;
            }

            if (!_recipeSystem.TryStart(recipe, world.Worksites, worksite.SiteId, worksite.Position, world.PlayerInventory, actorId, out var order))
            {
                message = BuildMissingInputs(recipe, world.PlayerInventory, displayNameResolver);
                return false;
            }

            ulong nextItemId = world.PlayerInventory.NextItemId().Value;
            world.Events ??= new WorldEventLog();
            while (!order.IsComplete)
            {
                _recipeSystem.Tick(
                    order,
                    world.PlayerInventory,
                    world.Events,
                    output => new InventoryItem(
                        new ItemId(nextItemId++),
                        output.ItemTag,
                        displayNameResolver(output.ItemTag),
                        1));
            }

            message = "Crafted " + BuildOutputSummary(recipe, displayNameResolver) + ".";
            return true;
        }

        /// <summary>True when the town (or, without one, anywhere) has a working bench for the recipe.</summary>
        public static bool HasBench(WorldState world, RecipeDef recipe, SiteId town = default)
            => TryFindWorksite(world?.Worksites, recipe.WorksiteKind, town, out _);

        // The work uses up its inputs first, so the place they took counts as room.
        private static bool HasRoomForOutput(RecipeDef recipe, InventoryState pack, Func<string, string> name)
        {
            var after = pack.Clone();
            foreach (var input in recipe.Inputs) after.TryRemoveStackable(input.ItemTag, input.Quantity);
            foreach (var output in recipe.Outputs)
                if (!after.TryAdd(new InventoryItem(after.NextItemId(), output.ItemTag, name(output.ItemTag), output.Quantity))) return false;
            return true;
        }

        private static string BuildMissingInputs(RecipeDef recipe, InventoryState inventory, Func<string, string> displayNameResolver)
        {
            for (int i = 0; i < recipe.Inputs.Count; i++)
            {
                var input = recipe.Inputs[i];
                int owned = CountQuantity(inventory, input.ItemTag);
                if (owned < input.Quantity)
                    return "Missing " + displayNameResolver(input.ItemTag) + " x" + (input.Quantity - owned) + ".";
            }

            return "The recipe cannot start.";
        }

        private static string BuildOutputSummary(RecipeDef recipe, Func<string, string> displayNameResolver)
        {
            if (recipe.Outputs.Count == 0)
                return "output";

            var output = recipe.Outputs[0];
            var label = displayNameResolver(output.ItemTag);
            return output.Quantity > 1 ? label + " x" + output.Quantity : label;
        }

        private static bool TryFindWorksite(WorksiteStore worksites, string worksiteKind, SiteId town, out WorksiteRecord record)
        {
            record = null;
            if (worksites == null || string.IsNullOrWhiteSpace(worksiteKind))
                return false;

            foreach (var row in worksites.Records)
            {
                if (!row.IsActive || (!town.IsEmpty && !row.SiteId.Equals(town)))
                    continue;
                if (!string.Equals(row.Kind.ToString(), worksiteKind, StringComparison.OrdinalIgnoreCase))
                    continue;
                record = row;
                return true;
            }

            return false;
        }

        private static int CountQuantity(InventoryState inventory, string templateId)
        {
            if (inventory == null || string.IsNullOrWhiteSpace(templateId))
                return 0;

            int total = 0;
            for (int i = 0; i < inventory.Items.Count; i++)
            {
                var item = inventory.Items[i];
                if (!item.IsEquipment && string.Equals(item.TemplateId, templateId, StringComparison.Ordinal))
                    total += item.Quantity;
            }

            return total;
        }

    }
}
