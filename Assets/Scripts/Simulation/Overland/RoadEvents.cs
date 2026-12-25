using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Rng;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>
    /// What happens on a road between two places: a rider without a horse, water over the road, a fire beside it, a wagon on
    /// its way to a market and a face one knows in a harbour. Whether and when is settled when the party sets foot on a stretch, from the world's own
    /// number, the place and the day, so the same road brings the same. Each kind comes at most once on a journey, days
    /// apart, and every one of them can be passed by. Who one meets is somebody of this world and remembers it afterwards.
    /// </summary>
    public static partial class RoadEvents
    {
        public const string Rider = "rider", Water = "water", Fire = "fire", Face = "face", Trader = "trader";
        private const int Apart = 4 * RoadNetwork.DayMinutes; // from one to the next
        // A wagon that really is on this road comes before what the dice may bring on any.
        private static readonly (string Kind, int Chance)[] Kinds = { (Trader, 80), (Fire, 30), (Rider, 30), (Water, 35), (Face, 80) };

        /// <summary>The party begins a stretch. Settles what it will meet on it.</summary>
        public static void Prepare(WorldState world)
        {
            var journey = world.Journey;
            (journey.Coming, journey.ComingAt, journey.ComingWho) = (null, 0, 0UL);
            var leg = journey.Now;
            // The road between two neighbours stays as quiet as it always was.
            if (leg == null || world.IsShortAdventure || journey.Legs.Count < 2) return;
            if (journey.Events.Count > 0 && journey.Spent - Row(journey.Events[journey.Events.Count - 1]).Spent < Apart) return;
            long begins = world.Time.TotalMinutes - journey.Minutes;
            foreach (var (kind, chance) in Kinds)
            {
                if (journey.Events.Any(row => Row(row).Kind == kind) || Dice(world, leg, begins, kind).RollPercent() > chance) continue;
                int at = Minute(world, journey, leg, begins, kind);
                ulong who = at < 0 || kind == Water ? 0UL : Who(world, kind);
                if (at < 0 || kind != Water && who == 0UL) continue;
                (journey.Coming, journey.ComingAt, journey.ComingWho) = (kind, at, who);
                return;
            }
        }

        /// <summary>Time has passed since the halt. What was still to come comes all the same, to the same person, and at the
        /// next hour that suits it. Only when that is gone the road is looked at anew.</summary>
        public static void Reconsider(WorldState world)
        {
            var journey = world.Journey;
            if (journey.Coming != null && journey.Now != null)
            {
                string kind = journey.Coming;
                ulong who = kind == Water ? 0UL : journey.ComingWho == 0UL ? Who(world, kind) : IsStillToBeMet(world, kind, journey.ComingWho) ? journey.ComingWho : 0UL;
                long begins = world.Time.TotalMinutes - journey.Minutes;
                int at = kind != Water && who == 0UL ? -1 : journey.ComingAt > journey.Minutes && Suits(kind, begins + journey.ComingAt) ? journey.ComingAt : Minute(world, journey, journey.Now, begins, kind);
                if (at >= 0)
                {
                    (journey.ComingAt, journey.ComingWho) = (at, who);
                    return;
                }
            }
            Prepare(world);
        }

        private static bool Suits(string kind, long minute)
        {
            int hour = (int)(minute / 60 % 24);
            return kind == Face || (kind == Rider || kind == Trader ? hour >= 7 && hour < 18 : hour >= 20 || hour < 4);
        }

        /// <summary>The minute of this stretch at which it happens, or -1 when the hours or the land do not fit.</summary>
        private static int Minute(WorldState world, Journey journey, JourneyLeg leg, long begins, string kind)
        {
            if (kind == Face) return leg.Wait >= 120 && journey.Minutes < 60 ? 60 : -1;
            if (leg.Kind == WayKind.Ship || kind == Trader && leg.Kind != WayKind.Road) return -1;
            var biome = world.Overland.TryGetTile(leg.X, leg.Y, out var tile) ? tile.Biome : BiomeKind.Plains;
            if (kind == Water && (leg.Kind != WayKind.Road || biome == BiomeKind.Desert || biome == BiomeKind.Mountain || biome == BiomeKind.Ash)) return -1;
            int from = Math.Max(journey.Minutes + 30, 30), until = leg.Minutes - 30;
            // Resuming near the end must not schedule a meeting at or beyond the next tile.
            if (from > until) return -1;
            for (int tries = 0, at = from + Dice(world, leg, begins, kind + "at").NextInt(Math.Max(1, until - from)); tries < 24; tries++, at += 60)
            {
                if (at >= until) at = from + (at - until) % Math.Max(1, until - from);
                if (Suits(kind, begins + at)) return at;
            }
            return -1;
        }

        private static XorShiftRng Dice(WorldState world, JourneyLeg leg, long minute, string what)
        {
            uint seed = 2166136261u;
            foreach (char letter in what) seed = (seed ^ letter) * 16777619u;
            unchecked
            {
                seed ^= (uint)(world.WorldProfile?.Seed ?? (uint)world.RoomSeed) * 2654435761u ^ (uint)leg.X * 2246822519u ^ (uint)leg.Y * 3266489917u ^ (uint)(minute / RoadNetwork.DayMinutes) * 668265263u;
                seed = (seed ^ (seed >> 15)) * 2246822519u;
                seed = (seed ^ (seed >> 13)) * 3266489917u;
            }
            return new XorShiftRng(seed == 0u ? 1u : seed);
        }

        private static (int Spent, string Kind, string Outcome) Row(string row)
        {
            var parts = row.Split('|');
            return parts.Length >= 3 && int.TryParse(parts[0], out int spent) ? (spent, parts[1], parts[2]) : (0, string.Empty, string.Empty);
        }

        /// <summary>
        /// Somebody of this world who can be there: for a rider one of the place the party is bound for, for a fire the
        /// outlaw who roams nearest, for a face the one the player met last, for a wagon whoever drives it. The same for the
        /// same state of the world.
        /// </summary>
        private static ulong Who(WorldState world, string kind)
        {
            if (kind == Trader) return WagonDrivers.Near(world, world.Journey.Now.X, world.Journey.Now.Y) is { } wagon ? WagonDrivers.BodyOf(wagon.Id).Value : 0UL;
            return Somebody(world, kind)?.Id.Value ?? 0UL;
        }

        private static ActorRecord Somebody(WorldState world, string kind)
        {
            var journey = world.Journey;
            bool Free(ActorRecord actor) => IsFree(world, actor);
            if (kind == Rider)
            {
                var home = new SettlementId(journey.To);
                var there = world.Actors.Records.Where(actor => Free(actor) && actor.Role == ActorRole.Talker && Residents.SeedOf(world, actor.Id)?.Home.Equals(home) == true).ToList();
                return there.Count == 0 ? null : there[Dice(world, journey.Now, (long)journey.To, kind).NextInt(there.Count)];
            }
            if (kind == Fire)
            {
                ActorRecord nearest = null;
                double least = Roams;
                var here = journey.Spot(world.Overland);
                foreach (var outlaw in world.Actors.RecordsByRole(ActorRole.Enemy))
                {
                    if (!Free(outlaw) || Residents.SeedOf(world, outlaw.Id)?.Role != NpcRole.Outlaw || outlaw.Home.Equals(outlaw.DayAnchor)) continue; // the ones with a lair stay in it
                    double away = WorldSpot.At(outlaw.Position).MetresTo(here, world.Overland);
                    if (away < least) (nearest, least) = (outlaw, away);
                }
                return nearest;
            }
            ActorRecord known = null;
            long met = -1;
            foreach (var memory in world.NpcMemory.Memories)
                foreach (var fact in memory.Events)
                    if (fact.EventType == "met_player" && fact.Timestamp.TotalMinutes > met && world.Actors.TryGet(memory.ActorId, out var actor) && Free(actor) && actor.Role != ActorRole.Enemy)
                        (known, met) = (actor, fact.Timestamp.TotalMinutes);
            return known;
        }

        private static bool IsFree(WorldState world, ActorRecord actor)
            => actor.IsAlive && actor.Role != ActorRole.Player && !CompanionService.IsCompanion(world, actor.Id) && !Wayfarers.IsAway(world, actor.Id) && !WagonDrivers.IsDriver(actor.Id);

        private static bool IsStillToBeMet(WorldState world, string kind, ulong who)
            => kind == Trader ? Who(world, kind) == who : world.Actors.TryGet(new ActorId(who), out var known) && IsFree(world, known);

        private const double Roams = 5d * WorldSpot.TileMetres;

        // ----- it has come

        /// <summary>The minute is there. Whoever it is about is taken from their day and stands beside the road, in the flesh, and
        /// nobody finds them at home meanwhile. False when they cannot be met any more.</summary>
        /// <param name="ground">The land they stand on, or null in a world without a geography.</param>
        public static bool Begin(WorldState world, WorldGround ground)
        {
            var journey = world.Journey;
            string kind = journey.Coming;
            ulong who = kind == Water ? 0UL : journey.ComingWho == 0UL ? Who(world, kind) : IsStillToBeMet(world, kind, journey.ComingWho) ? journey.ComingWho : 0UL;
            (journey.Coming, journey.ComingAt, journey.ComingWho) = (null, 0, 0UL);
            if (kind != Water && who == 0UL) return false;
            (journey.Waiting, journey.WaitingWho, journey.Status) = (kind, who, JourneyStatus.Event);
            PutThem(world, ground);
            return true;
        }

        private static void PutThem(WorldState world, WorldGround ground)
        {
            var journey = world.Journey;
            string kind = KindOf(journey);
            if (kind == Water) return;
            var here = journey.Spot(world.Overland);
            // A halt before this one was ever about somebody: an older save. They are chosen now, and stay the same.
            if (journey.WaitingWho == 0UL) journey.WaitingWho = Who(world, kind);
            if (kind == Trader && world.Caravans.Find(row => row != null && WagonDrivers.BodyOf(row.Id).Value == journey.WaitingWho) is { } wagon) WagonDrivers.Meet(world, wagon);
            if (!world.Actors.TryGet(new ActorId(journey.WaitingWho), out var who)) return;
            var town = kind == Face && world.Overland.TryGetTile(here.X, here.Y, out var tile) && tile.SettlementIds.Count > 0 ? tile.SettlementIds[0] : default;
            var (east, north) = here.To(new WorldSpot(journey.Now.X, journey.Now.Y), world.Overland);
            double bearing = Math.Atan2(east, north);
            var row = Wayfarers.Stand(world, who, town.IsEmpty ? SpotBesideTheRoad(world, ground) : OnTheQuay(world, town), town.Value);
            if (kind == Trader)
            {
                row.Wagon = WagonDrivers.WagonOf(world, who.Id)?.Id.Value ?? row.Wagon;
                row.Cart = here.Moved(Math.Sin(bearing) * CartAhead, Math.Cos(bearing) * CartAhead, world.Overland).Cell; // on the road, which is level and dry
            }
            // An arrow's cut. First aid mends some of it, and only once.
            if (kind == Rider && who.Vitals.Health is var health && health.Current * 5 > health.Max * 2) who.ApplyVitals(who.Vitals.WithHealth(new VitalStat(Math.Max(1, health.Max * 2 / 5), health.Max)));
        }

        /// <summary>Where somebody stands whom the party meets at the spot it is on now. The same spot has the same place.</summary>
        public static GridPosition SpotBesideTheRoad(WorldState world, WorldGround ground)
        {
            var here = world.Journey.Spot(world.Overland);
            var (east, north) = here.To(new WorldSpot(world.Journey.Now.X, world.Journey.Now.Y), world.Overland);
            return Wayfarers.SpotAhead(ground, world.Overland, here, Math.Atan2(east, north));
        }

        private const double CartAhead = 15d;

        // Among the crates by the square of the harbour, a few steps from where the party comes in.
        private static GridPosition OnTheQuay(WorldState world, SettlementId town)
        {
            if (!NeedConsumptionSystem.TryGetSiteCentre(world, Residents.SiteOf(town), out var centre)) return default;
            var free = TownPlan.Of(world.Overland, town).Free(new GridPosition(5, -4));
            return centre.Translate(free.X, free.Y);
        }
    }
}
