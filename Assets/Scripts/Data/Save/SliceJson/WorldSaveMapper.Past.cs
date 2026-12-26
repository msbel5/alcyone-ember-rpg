using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Data.Save
{
    /// <summary>What towns are laid out from, and the past of the world with the names of everyone it touched.</summary>
    public static partial class WorldSaveMapper
    {
        private static LarderSaveData[] ToLarderData(List<Domain.World.Larder> rows) => (rows ?? new List<Domain.World.Larder>()).Select(row => new LarderSaveData
        {
            town = row.Town, began = row.Began, grown = row.Grown, bought = row.Bought, eaten = row.Eaten, spoiled = row.Spoiled, food = row.Food, hungryDays = row.HungryDays, day = row.Day,
        }).ToArray();

        private static List<Domain.World.Larder> ToLarders(LarderSaveData[] rows) => (rows ?? Array.Empty<LarderSaveData>()).Where(row => row != null && row.town != 0UL && row.food >= 0).Select(row => new Domain.World.Larder
        {
            Town = row.town, Began = row.began, Grown = row.grown, Bought = row.bought, Eaten = row.eaten, Spoiled = row.spoiled, Food = row.food, HungryDays = Math.Max(0, row.hungryDays), Day = row.day,
        }).ToList();

        private static FamilyMoveSaveData[] ToFamilyMoveData(List<Domain.World.FamilyMove> rows) => (rows ?? new List<Domain.World.FamilyMove>()).Select(row => new FamilyMoveSaveData
        {
            from = row.From, to = row.To, fromHouse = row.FromHouse, toHouse = row.ToHouse, people = row.People, day = row.Day,
        }).ToArray();

        private static List<Domain.World.FamilyMove> ToFamilyMoves(FamilyMoveSaveData[] rows) => (rows ?? Array.Empty<FamilyMoveSaveData>()).Where(row => row != null && row.from != 0UL && row.to != 0UL && row.people > 0)
            .Select(row => new Domain.World.FamilyMove { From = row.from, To = row.to, FromHouse = row.fromHouse, ToHouse = row.toHouse, People = row.people, Day = row.day }).ToList();

        private static TownFactsSaveData[] ToTownFactsData(List<TownFacts> facts) => (facts ?? new List<TownFacts>()).Select(row => new TownFactsSaveData
        {
            town = row.Town.Value, lord = row.Lord, people = row.People, named = row.Named, countryfolk = row.Countryfolk,
            homes = row.Homes, emptyHomes = row.EmptyHomes, newHomes = row.NewHomes, isLate = row.IsLate,
            hasFounded = row.Founded != TownFacts.Never, founded = row.Founded == TownFacts.Never ? 0 : row.Founded,
            hasSacked = row.Sacked != TownFacts.Never, sacked = row.Sacked == TownFacts.Never ? 0 : row.Sacked,
            now = row.Now, trades = row.Trades, roads = row.Roads, water = row.Water,
            ties = row.Ties, provision = row.Provision, sacks = row.Sacks, warmth = row.Warmth, wet = row.Wet, hills = row.Hills, woods = row.Woods,
        }).ToArray();

        private static List<TownFacts> ToTownFacts(TownFactsSaveData[] rows) => (rows ?? Array.Empty<TownFactsSaveData>()).Where(row => row != null && row.town != 0UL)
            .Select(row => new TownFacts
            {
                Town = new SettlementId(row.town), Lord = row.lord, People = row.people, Named = row.named, Countryfolk = row.countryfolk,
                Homes = row.homes, EmptyHomes = row.emptyHomes, NewHomes = row.newHomes, IsLate = row.isLate,
                Founded = row.hasFounded ? row.founded : TownFacts.Never, Sacked = row.hasSacked ? row.sacked : TownFacts.Never,
                Now = row.now, Trades = row.trades, Roads = row.roads, Water = row.water,
                Ties = row.ties, Provision = row.provision, Sacks = row.sacks, Warmth = row.warmth, Wet = row.wet, Hills = row.hills, Woods = row.woods,
            }).ToList();

        // Year, kind, two towns, two regions, two powers, two figures, subject, detail. An id is 0 where the event names none.
        private static string[] ToPastData(List<WorldHistoryEvent> past) => (past ?? new List<WorldHistoryEvent>()).Select(row => string.Join("\t",
            Number(row.Year), Number((int)row.Kind), Number(row.PrimarySettlement?.Value ?? 0UL), Number(row.SecondarySettlement?.Value ?? 0UL),
            Number(row.PrimaryRegion?.Value ?? 0UL), Number(row.SecondaryRegion?.Value ?? 0UL), Number(row.PrimaryFaction?.Value ?? 0UL), Number(row.SecondaryFaction?.Value ?? 0UL),
            Number(row.PrimaryFigureId ?? 0), Number(row.SecondaryFigureId ?? 0), row.Subject.Replace('\t', ' '), row.Detail.Replace('\t', ' '))).ToArray();

        private static string Number(IFormattable value) => value.ToString(null, CultureInfo.InvariantCulture);

        /// <summary>A line that cannot be read is left out: the past explains the world, it does not hold it up.</summary>
        private static List<WorldHistoryEvent> ToPast(string[] rows)
        {
            var past = new List<WorldHistoryEvent>();
            var ids = new ulong[8];
            foreach (var row in rows ?? Array.Empty<string>())
            {
                var part = (row ?? string.Empty).Split(new[] { '\t' }, 12);
                if (part.Length < 12 || !int.TryParse(part[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out int year) || !int.TryParse(part[1], out int kind)
                    || kind == 0 || !Enum.IsDefined(typeof(WorldHistoryKind), kind) || string.IsNullOrWhiteSpace(part[10])) continue;
                bool whole = true;
                for (int i = 0; i < 8; i++) whole &= ulong.TryParse(part[i + 2], NumberStyles.None, CultureInfo.InvariantCulture, out ids[i]);
                if (whole) past.Add(new WorldHistoryEvent(year, (WorldHistoryKind)kind, part[10], part[11],
                    ids[2] == 0UL ? (RegionId?)null : new RegionId(ids[2]), ids[3] == 0UL ? (RegionId?)null : new RegionId(ids[3]),
                    ids[0] == 0UL ? (SettlementId?)null : new SettlementId(ids[0]), ids[1] == 0UL ? (SettlementId?)null : new SettlementId(ids[1]),
                    ids[4] == 0UL ? (FactionId?)null : new FactionId(ids[4]), ids[5] == 0UL ? (FactionId?)null : new FactionId(ids[5]),
                    ids[6] == 0UL ? (int?)null : (int)ids[6], ids[7] == 0UL ? (int?)null : (int)ids[7]));
            }
            return past;
        }
    }
}
