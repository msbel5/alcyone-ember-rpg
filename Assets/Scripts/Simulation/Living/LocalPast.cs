using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>
    /// What one of a town can tell of its past. Everybody knows what befell their town or its land in their own years, and
    /// what their grandparents told them. Of older times only the learned, the clergy and the singers know more than that it
    /// was long ago. Nobody knows the past of other towns, and a place without a past says so.
    /// </summary>
    public static class LocalPast
    {
        private const int Remembers = 6, Told = 60; // years of age one remembers from, and how far back the family's tales go

        private static readonly ConditionalWeakTable<List<WorldHistoryEvent>, Dictionary<ulong, List<WorldHistoryEvent>>> Known =
            new ConditionalWeakTable<List<WorldHistoryEvent>, Dictionary<ulong, List<WorldHistoryEvent>>>();

        /// <summary>Two sentences at most, or null in a world without a told history.</summary>
        public static string Tell(WorldState world, SettlementId town, NpcSeedRecord teller)
        {
            var facts = world?.Overland?.FactsOf(town);
            if (facts == null || teller == null || world.Chronicle.Count == 0) return null;
            string here = NameOf(world, town);
            if (facts.IsLate)
                return $"There is no past here to speak of. The first families came for the empty land {Ago(facts.Now - facts.Founded)}, and nobody lived in {here} before them.";
            bool learned = teller.Role == NpcRole.Sage || teller.Role == NpcRole.Scholar || teller.Role == NpcRole.Priest || teller.Role == NpcRole.Bard || teller.Role == NpcRole.Noble || teller.Role == NpcRole.Mage;
            var tales = new List<(int Weight, string Tale)>();
            foreach (var past in Of(world, town))
            {
                bool lived = past.Year >= teller.BirthYear + Remembers, told = past.Year >= teller.BirthYear - Told;
                if (!lived && !told && !learned && past.Kind != WorldHistoryKind.SiteSacked) continue;
                string tale = Sentence(world, facts, town, past);
                if (tale == null) continue;
                string when = lived ? Ago(facts.Now - past.Year) : told ? "in my grandparents' time" : learned ? (facts.Now - past.Year) + " years ago" : "long ago";
                int weight = WeightOf(past.Kind) * (lived ? 3 : told ? 2 : 1) + (int)((teller.Id.Value * 31UL + (ulong)(past.Year & 0xFFFF)) % 7UL);
                tales.Add((weight, char.ToUpperInvariant(tale[0]) + tale.Substring(1).Replace("{when}", when)));
            }
            var best = tales.OrderByDescending(row => row.Weight).Select(row => row.Tale).Distinct().Take(2).ToList();
            return best.Count == 0 ? $"Nothing I could tell you. {here} is older than anybody's grandmother." : string.Join(" ", best);
        }

        /// <summary>What concerned this town, from the whole chronicle: its own name in the event, or its land.</summary>
        public static IReadOnlyList<WorldHistoryEvent> Of(WorldState world, SettlementId town)
        {
            var towns = Known.GetValue(world.Chronicle, _ => new Dictionary<ulong, List<WorldHistoryEvent>>());
            if (towns.TryGetValue(town.Value, out var own)) return own;
            RegionId? land = world.Overland != null && world.Overland.TryGetSettlement(town, out var place) ? world.Overland.TileAt(place.TilePosition.X, place.TilePosition.Y).RegionId : (RegionId?)null;
            return towns[town.Value] = world.Chronicle.Where(past => past.PrimarySettlement.Equals(town) || past.SecondarySettlement.Equals(town)
                || past.PrimarySettlement == null && land != null && (past.PrimaryRegion.Equals(land) || past.SecondaryRegion.Equals(land))).ToList();
        }

        private static int WeightOf(WorldHistoryKind kind) => kind == WorldHistoryKind.SiteSacked ? 40 : kind == WorldHistoryKind.CivilizationDestroyed ? 34 : kind == WorldHistoryKind.Famine ? 26
            : kind == WorldHistoryKind.BattleFought ? 22 : kind == WorldHistoryKind.SettlementFounded ? 20 : kind == WorldHistoryKind.MigrationWave ? 16 : 14;

        // Built from who, what and where the event names, never from its words.
        private static string Sentence(WorldState world, TownFacts facts, SettlementId town, WorldHistoryEvent past)
        {
            string here = NameOf(world, town), first = PowerOf(world, past.PrimaryFaction), second = PowerOf(world, past.SecondaryFaction);
            switch (past.Kind)
            {
                case WorldHistoryKind.SettlementFounded: return $"{here} was founded {{when}}.";
                case WorldHistoryKind.SiteSacked: return $"{first} sacked {here} {{when}}. What stands now was built after it.";
                case WorldHistoryKind.BattleFought: return $"{first} beat {second} near here {{when}}.";
                case WorldHistoryKind.CivilizationDestroyed: return $"{first} ruled this place until {second} broke them {{when}}. Their name buys nothing any more.";
                case WorldHistoryKind.Famine: return "there was a famine {when}. Whoever could walk, walked.";
                case WorldHistoryKind.MigrationWave:
                    var land = world.Overland.TileAt(PlaceOf(world, town).X, PlaceOf(world, town).Y).RegionId;
                    return past.PrimaryRegion.Equals(land) ? $"many came here from {LandOf(world, past.SecondaryRegion)} {{when}}." : $"many left for {LandOf(world, past.PrimaryRegion)} {{when}}, and their houses stand empty.";
                case WorldHistoryKind.TradeRouteOpened:
                    var other = past.PrimarySettlement.Equals(town) ? past.SecondarySettlement : past.PrimarySettlement;
                    return other.HasValue && world.Overland.TryGetSettlement(other.Value, out _) ? $"wagons began to run between here and {NameOf(world, other.Value)} {{when}}." : null;
                default: return null;
            }
        }

        private static string Ago(int years) => years <= 1 ? "last year" : years <= 60 ? years + " years ago" : "long ago";

        private static Domain.Actors.GridPosition PlaceOf(WorldState world, SettlementId town) => world.Overland.TryGetSettlement(town, out var place) ? place.TilePosition : default;
        private static string NameOf(WorldState world, SettlementId town) => world.Overland.TryGetSettlement(town, out var place) ? place.Name : "this place";
        private static string PowerOf(WorldState world, FactionId? power) => power.HasValue && world.Factions.TryGet(power.Value, out var record) ? record.Name : "Somebody";
        private static string LandOf(WorldState world, RegionId? land) => land.HasValue && world.Sites.TryGet(new SiteId(Residents.RegionOffset + land.Value.Value), out var site) ? site.Name : "far away";
    }
}
