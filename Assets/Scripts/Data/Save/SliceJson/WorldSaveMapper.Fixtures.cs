using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Data.Save
{
    /// <summary>What was touched in the towns, who was asked in and what lies about.</summary>
    public static partial class WorldSaveMapper
    {
        private static FixtureSaveData[] ToFixtureData(FixtureStore store) => (store ?? new FixtureStore()).Rows.Select(row => new FixtureSaveData
        {
            id = row.Id.Value, keeperId = row.Keeper.Value, changedBy = row.ChangedBy.Value,
            open = row.Open, locked = row.Locked == null ? 0 : row.Locked.Value ? 1 : 2, damage = (int)row.Damage, mended = row.Mended,
            changedAt = row.ChangedAt, knockedAt = row.KnockedAt,
            filled = row.Contents != null, contents = row.Contents == null ? null : ToInventoryData(row.Contents), missing = row.Missing,
        }).ToArray();

        private static FixtureStore ToFixtures(FixtureSaveData[] rows)
        {
            var store = new FixtureStore();
            foreach (var row in rows ?? Array.Empty<FixtureSaveData>())
                if (row != null) store.Add(new FixtureState(new FixtureId(row.id))
                {
                    Keeper = new ActorId(row.keeperId), ChangedBy = new ActorId(row.changedBy),
                    Open = row.open, Locked = row.locked == 0 ? (bool?)null : row.locked == 1, Damage = (FixtureDamage)row.damage, Mended = row.mended,
                    ChangedAt = row.changedAt, KnockedAt = row.knockedAt,
                    Contents = row.filled ? ToInventoryState(row.contents, FixtureState.Room) : null,
                    Missing = string.IsNullOrEmpty(row.missing) ? null : row.missing,
                });
            return store;
        }

        private static HousePermitSaveData[] ToPermitData(List<HousePermit> permits) => (permits ?? new List<HousePermit>()).Select(row => new HousePermitSaveData
        {
            house = row.House, guestId = row.Guest.Value, givenBy = row.GivenBy.Value, untilMinutes = row.UntilMinutes, gifts = row.Gifts,
        }).ToArray();

        private static List<HousePermit> ToPermits(HousePermitSaveData[] rows) => (rows ?? Array.Empty<HousePermitSaveData>()).Where(row => row != null)
            .Select(row => new HousePermit
            {
                House = row.house, Guest = new ActorId(row.guestId), GivenBy = new ActorId(row.givenBy), UntilMinutes = row.untilMinutes, Gifts = row.gifts,
            }).ToList();

        private static ShopSaveData[] ToShopData(List<Shop> shops) => (shops ?? new List<Shop>()).Select(shop => new ShopSaveData
        {
            town = shop.Town, keeperId = shop.Keeper.Value, stock = ToInventoryData(shop.Stock), gold = shop.Gold, usualGold = shop.UsualGold, suppliedAt = shop.SuppliedAt,
            usualIds = shop.Usual.Select(row => row.TemplateId).ToArray(), usualNames = shop.Usual.Select(row => row.Name).ToArray(), usualQuantities = shop.Usual.Select(row => row.Quantity).ToArray(),
        }).ToArray();

        private static List<Shop> ToShops(ShopSaveData[] rows) => (rows ?? Array.Empty<ShopSaveData>()).Where(row => row != null).Select(row =>
        {
            var shop = new Shop(row.town, new ActorId(row.keeperId), ToInventoryState(row.stock, Shop.Shelves), row.gold) { UsualGold = row.usualGold, SuppliedAt = row.suppliedAt };
            for (int i = 0; row.usualIds != null && i < row.usualIds.Length && i < row.usualNames.Length && i < row.usualQuantities.Length; i++)
                shop.Usual.Add(new ShopOrder(row.usualIds[i], row.usualNames[i], row.usualQuantities[i]));
            return shop;
        }).ToList();

        private static LooseItemSaveData[] ToLooseItemData(List<LooseItem> items) => (items ?? new List<LooseItem>()).Where(row => row?.Item != null)
            .Select(row => new LooseItemSaveData { item = ItemSaveMapper.ToData(row.Item), town = row.Town, x = row.X, y = row.Y, z = row.Z }).ToArray();

        private static List<LooseItem> ToLooseItems(LooseItemSaveData[] rows) => (rows ?? Array.Empty<LooseItemSaveData>()).Where(row => row?.item != null)
            .Select(row => new LooseItem { Item = ItemSaveMapper.ToItem(row.item), Town = row.town, X = row.x, Y = row.y, Z = row.z }).ToList();
    }
}
