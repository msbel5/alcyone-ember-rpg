using System;
using EmberCrpg.Data.Content;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Simulation.Inventory;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed record PackItem(ulong Id, string Name, string Type, float Weight, int Value, int Quantity,
        bool Equipment, bool Equipped, int Accuracy, int Damage, string UseEffect, string Description)
    {
        /// <summary>Only the things the story hands out have a picture of their own.</summary>
        public EmberCrpg.Domain.Forge.AssetGenerationRequest Picture { get; init; }
        /// <summary>It was taken without leave.</summary>
        public bool NotYours { get; init; }
        /// <summary>What can be done with its flame: "Light it", "Put it out", or null for all that has none.</summary>
        public string Flame { get; init; }
    }

    public sealed record PackSnapshot(PackItem[] Items, int Capacity, int Gold);

    public interface IPlayerPack
    {
        PackSnapshot ReadPack();
        string ApplyPackAction(PackItem selected);
        /// <summary>Lays it at the player's feet. Only in a town or a delve, where it can be found again.</summary>
        string PutDown(PackItem selected, int quantity);
        /// <summary>Lights the lantern that is carried or puts it out.</summary>
        string SwitchLantern();
    }

    public sealed partial class DomainSimulationAdapter : IPlayerPack
    {
        public PackSnapshot ReadPack()
        {
            var pack = _world?.PlayerInventory;
            if (pack == null) return new PackSnapshot(Array.Empty<PackItem>(), 0, 0);
            var rows = new PackItem[pack.Items.Count];
            var content = ContentDatabaseProvider.Current;
            for (int i = 0; i < rows.Length; i++)
            {
                var item = pack.Items[i];
                ItemDto meta = null;
                content?.Items.TryGetValue(item.TemplateId, out meta);
                var restorative = PackConsumable.For(item.TemplateId);
                var type = LanternRules.IsLantern(item) ? "Light" : item.IsEquipment ? "Weapon" : restorative.Type ?? HumanizeToken(meta?.type);
                rows[i] = new PackItem(item.Id.Value, item.DisplayName, string.IsNullOrEmpty(type) ? "Item" : type,
                    meta?.weight ?? 0f, ResolveTradeMeta(item.TemplateId).BasePrice, item.Quantity, item.IsEquipment,
                    item.IsEquipment && _world.PlayerEquipment.IsEquipped(item.Id),
                    item.AccuracyBonus, item.DamageBonus, restorative.Description, meta?.description)
                    { Picture = EmberCrpg.Simulation.Forge.StoryPictures.Keepsake(_world, item.TemplateId), NotYours = !item.Owner.IsEmpty,
                        Flame = !LanternRules.IsLantern(item) ? null : item.Id.Value == _world.LitItemId && LanternRules.Burns(_world) ? "Put it out" : "Light it" };
            }
            return new PackSnapshot(rows, pack.Capacity, _world.PlayerGold);
        }

        public string ApplyPackAction(PackItem selected)
        {
            if (selected == null || selected.Id == 0) return "Select an item first.";
            var id = new ItemId(selected.Id);
            var item = _world?.PlayerInventory?.FindById(id);
            if (item == null || item.DisplayName != selected.Name || item.IsEquipment != selected.Equipment || item.Quantity != selected.Quantity)
                return "Your pack has changed. Choose the item again.";
            string message;
            if (!item.IsEquipment)
                message = PackConsumable.Consume(_world, id);
            else
            {
                var gear = _world.PlayerEquipment;
                if (gear.IsEquipped(id) != selected.Equipped) return "Your equipment has changed.";
                var rules = new EquipmentService();
                if (LanternRules.IsLantern(item))
                {
                    message = selected.Equipped ? LanternRules.PutAway(_world) : LanternRules.Hold(_world, id);
                    LogCombat(message);
                    return message;
                }
                var result = selected.Equipped
                    ? rules.TryUnequip(gear, item.EquipmentSlot)
                    : rules.TrySwitch(_world.PlayerInventory, gear, id);
                message = result.Message;
            }
            LogCombat(message);
            return message;
        }

        public string PutDown(PackItem selected, int quantity)
            => Do(new EmberCrpg.Simulation.Interaction.DeedCommand(EmberCrpg.Simulation.Interaction.Deed.Drop, default, new ItemId(selected?.Id ?? 0UL), quantity)).Text;

        public (bool Sword, bool Inscription) ReadDelveChest() =>
            EmberCrpg.Simulation.World.DelveSiteRules.ReadChest(_world, CurrentSettlementKey);
    }
}
