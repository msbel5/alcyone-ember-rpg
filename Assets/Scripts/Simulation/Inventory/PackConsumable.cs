using System;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Inventory
{
    /// <summary>Only restoratives with implemented effects offer a Use action.</summary>
    public readonly struct PackConsumable
    {
        public readonly string Type;
        public readonly string Description;
        private readonly int _amount;
        private readonly bool _mana;

        private PackConsumable(string type, int amount, bool mana = false)
        {
            Type = type;
            _amount = amount;
            _mana = mana;
            Description = type == "Food"
                ? $"Restores up to {amount} stamina and relieves hunger."
                : $"Restores up to {amount} {(mana ? "mana" : "health")}.";
        }

        public static PackConsumable For(string templateId)
        {
            switch (templateId)
            {
                case "potion_of_healing":
                case "healing_potion": return new PackConsumable("Potion", 20);
                case "potion_of_greater_healing": return new PackConsumable("Potion", 40);
                case "potion_of_superior_healing": return new PackConsumable("Potion", 60);
                case "mana_potion": return new PackConsumable("Potion", 20, true);
                case "rye_bread":
                case "bread":
                case "aged_cheese":
                case "dried_meat": return new PackConsumable("Food", 10);
                case "trail_rations":
                case "elven_bread":
                case "elven_waybread":
                case "stew":
                case "restorative_stew": return new PackConsumable("Food", 20);
                default: return default;
            }
        }

        public bool IsFood => Type == "Food";

        public static string Consume(WorldState world, ItemId itemId)
        {
            var item = world?.PlayerInventory?.FindById(itemId);
            if (item == null || item.IsEquipment) return "That item is unavailable.";
            var effect = For(item.TemplateId);
            if (effect._amount <= 0) return "You cannot consume that.";
            if (world.Actors == null || !world.Actors.TryFirstByRole(ActorRole.Player, out var player) || !player.IsAlive)
                return "You cannot use this now.";

            var vitals = player.Vitals;
            bool food = effect.Type == "Food";
            var pool = food ? vitals.Fatigue : effect._mana ? vitals.Mana : vitals.Health;
            var after = pool.Restore(effect._amount);
            int restored = after.Current - pool.Current;
            var hunger = player.Needs.Hunger;
            int fed = food ? Math.Min(hunger.Value, effect._amount * 2) : 0;
            var label = food ? "stamina" : effect._mana ? "mana" : "health";
            if (restored == 0 && fed == 0) return $"Your {label} is full. You keep the {item.DisplayName}.";
            if (!world.PlayerInventory.TryRemoveStackable(item.TemplateId, 1))
                return "That item is no longer in your pack.";

            player.ApplyVitals(food ? vitals.WithFatigue(after)
                : effect._mana ? vitals.WithMana(after) : vitals.WithHealth(after));
            if (fed > 0) player.ApplyNeeds(player.Needs.WithHunger(hunger.Decrease(fed)));
            var result = $"+{restored} {label}" + (fed > 0 ? $", −{fed} hunger" : "");
            return $"Used {item.DisplayName}. {result}.";
        }
    }
}
