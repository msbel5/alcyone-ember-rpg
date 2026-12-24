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

            var label = effect.IsFood ? "stamina" : effect._mana ? "mana" : "health";
            var (restored, fed) = effect.GiveTo(player, justAsk: true);
            if (restored == 0 && fed == 0) return $"Your {label} is full. You keep the {item.DisplayName}.";
            if (!world.PlayerInventory.TryRemove(itemId, 1))
                return "That item is no longer in your pack.";

            effect.GiveTo(player);
            var result = $"+{restored} {label}" + (fed > 0 ? $", −{fed} hunger" : "");
            return $"Used {item.DisplayName}. {result}.";
        }

        /// <summary>A rest, or a drink of water. Returns the stamina that came back.</summary>
        public static int Refresh(ActorRecord player, int stamina, bool drink = false)
            => new PackConsumable(drink ? Water : "Rest", stamina).GiveTo(player).Restored;

        private const string Water = "Water";

        // Whatever does a body good goes through here: food and rest give stamina back, a potion health or mana.
        private (int Restored, int Eased) GiveTo(ActorRecord player, bool justAsk = false)
        {
            var vitals = player.Vitals;
            bool potion = Type == "Potion";
            var pool = !potion ? vitals.Fatigue : _mana ? vitals.Mana : vitals.Health;
            var after = pool.Restore(_amount);
            var need = Type == Water ? player.Needs.Thirst : player.Needs.Hunger;
            int eased = IsFood || Type == Water ? Math.Min(need.Value, _amount * 2) : 0;
            if (justAsk) return (after.Current - pool.Current, eased);
            player.ApplyVitals(!potion ? vitals.WithFatigue(after) : _mana ? vitals.WithMana(after) : vitals.WithHealth(after));
            if (eased > 0) player.ApplyNeeds(IsFood ? player.Needs.WithHunger(need.Decrease(eased)) : player.Needs.WithThirst(need.Decrease(eased)));
            return (after.Current - pool.Current, eased);
        }
    }
}
