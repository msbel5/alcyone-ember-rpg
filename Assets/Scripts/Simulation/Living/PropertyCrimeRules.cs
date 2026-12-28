using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Living
{
    public enum PropertyCrime { Theft, BreakIn, Damage }

    /// <summary>
    /// Taking, breaking in and breaking things, judged like a blow (see <see cref="PlayerCrimeRules"/>): whoever sees it
    /// remembers it, and the watch hears of it from them. Whoever only hears it knows that and where, and no face. What
    /// nobody saw is missed later by the one it belonged to, again without a name.
    /// </summary>
    public static class PropertyCrimeRules
    {
        public const string Heard = ActorMemory.HeardNoise, Missed = "missed_goods", Found = "found_broken";
        public const int BreakInFine = 25, DamageFine = 15, SmallestTheftFine = 10;

        /// <param name="deed">What was done, for whoever saw it: "take rye bread that belongs to Mira".</param>
        /// <param name="sound">What it sounds like next door, or null when it is quiet.</param>
        /// <param name="earshot">Cells from which it is heard. A wall takes half of them. Whoever hears it looks up, so with nothing in
        /// between it is seen from as far.</param>
        /// <param name="through">The other side of the window that breaks: whoever sees that spot sees who stands behind it.</param>
        public static CrimeOutcome Commit(WorldState world, PropertyCrime kind, ulong house, ActorRecord owner, string deed, int fine,
            GridPosition culprit, GameTime now, Func<ActorRecord, bool> present = null, string sound = null, int earshot = 0, GridPosition? through = null)
        {
            var player = CompanionService.FindPlayer(world);
            if (player == null || owner == null) return CrimeOutcome.NoCrime;
            string incident = MatterOf(world, kind, house, deed, now);

            bool Sees(ActorRecord person) => (present == null || present(person)) && (through is { } gap && PlayerCrimeRules.Sees(world, person, gap)
                || PlayerCrimeRules.Sees(world, person, culprit, Math.Max(PlayerCrimeRules.SightCells, earshot)));
            if (sound != null) MakeNoise(world, sound, culprit, earshot, now, person => (present == null || present(person)) && !Sees(person), HeardOf(incident));
            return Witnessed(world, player.Id, Sees, culprit, deed, incident, fine, now);
        }

        /// <summary>The root of everything that is seen, heard, found, told and fined about one crime.</summary>
        public static string MatterOf(WorldState world, PropertyCrime kind, ulong house, string deed, GameTime now)
        {
            world.NpcMemory ??= new NpcMemoryStore();
            return string.Join("/", kind.ToString().ToLowerInvariant(), house.ToString(CultureInfo.InvariantCulture), (now.TotalMinutes / GameTime.MinutesPerDay).ToString(CultureInfo.InvariantCulture), Fold(deed),
                PlayerCrimeRules.FinesPaid(world, CompanionService.FindPlayer(world)).ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>Somebody of the house comes upon what a crime has left. They learn that it happened and not who did it, and their town hears
        /// of it. Whoever saw it done has nothing left to find out.</summary>
        public static void FindTrace(WorldState world, ActorRecord finder, FixtureState thing, GameTime now)
        {
            thing.Trace.FoundAt = now.TotalMinutes;
            var memory = world.NpcMemory.GetOrCreate(finder.Id);
            string matter = thing.Trace.Matter;
            if (memory.Events.Any(e => e.EventType == PlayerCrimeRules.Seen && !e.ActorSeen.IsEmpty && e.ItemTemplateId == matter)) return;
            string what = thing.Id.Kind.ToString().ToLowerInvariant();
            memory.RecordEvent(new InteractionEvent(now, Found, default, thing.Damage == FixtureDamage.Broken ? $"my {what} smashed" : thing.Damage == FixtureDamage.LockBroken ? $"the lock of my {what} broken" : $"that somebody had been at my {what}", matter, 0, finder.Position));
            world.Events?.Append(new WorldEvent(now, WorldEventKind.ChronicleEvent, default, Residents.SiteOf(new Domain.Worldgen.SettlementId(thing.Id.Town)), News));
        }

        public const string News = "house_broken", NewsLine = "Somebody has been at a house here in the dark, and nobody knows who.";

        /// <summary>The mark of a noise in the memory of whoever heard this crime.</summary>
        internal static string HeardOf(string incident) => "heard/" + incident;

        /// <summary>Everybody who sees it keeps it, and a guard among them settles it at once.</summary>
        internal static CrimeOutcome Witnessed(WorldState world, ActorId culprit, Func<ActorRecord, bool> sees, GridPosition stands, string deed, string incident, int fine,
            GameTime now, bool face = false)
        {
            bool seen = false, news = false, fined = false;
            var alarm = new List<ActorRecord>();
            foreach (var witness in world.Actors.Records)
            {
                if (!PlayerCrimeRules.CanBearWitness(witness) || !sees(witness)) continue;
                seen = true;
                news |= PlayerCrimeRules.Remember(world, witness, culprit, stands, deed, incident, fine, now, face: face);
                if (witness.Role == ActorRole.Guard && !CompanionService.IsCompanion(world, witness.Id)) alarm.Add(witness);
            }
            foreach (var witness in alarm) fined |= PlayerCrimeRules.FileReport(world, witness, now);
            return fined ? CrimeOutcome.Fined : news ? CrimeOutcome.Seen : seen ? CrimeOutcome.Known : CrimeOutcome.Unseen;
        }

        // Whoever does not see where it comes from hears it and learns the place, never a face. It wakes the sleepers. Once for
        // each occasion.
        private static void MakeNoise(WorldState world, string sound, GridPosition at, int earshot, GameTime now, Func<ActorRecord, bool> present, string occasion)
        {
            world.NpcMemory ??= new NpcMemoryStore();
            foreach (var listener in world.Actors.Records)
            {
                if (!PlayerCrimeRules.CanBearWitness(listener) || CompanionService.IsCompanion(world, listener.Id) || !present(listener)) continue;
                int far = listener.Position.On(0).ChebyshevDistanceTo(at.On(0)) + (at.Floor == listener.Position.Floor ? 0 : Ceiling);
                if (far > earshot) continue;
                if (far * 2 > earshot && !Sight.Clear(world.NavView, listener.Position, at)) continue;
                var memory = world.NpcMemory.GetOrCreate(listener.Id);
                if (memory.Events.Any(e => e.EventType == Heard && e.ItemTemplateId == occasion)) continue;
                memory.RecordEvent(new InteractionEvent(now, Heard, default, sound, occasion, 0, at));
            }
        }

        private const int Ceiling = 3; // cells farther off a noise seems that comes through the floor

        /// <summary>The one it belonged to finds it gone. Whoever saw it taken has nothing left to find out.</summary>
        public static void Miss(WorldState world, ActorRecord owner, ulong house, string what, GameTime now)
        {
            var memory = world.NpcMemory.GetOrCreate(owner.Id);
            string saw = "theft/" + house.ToString(CultureInfo.InvariantCulture) + "/";
            if (memory.Events.Any(e => e.EventType == PlayerCrimeRules.Seen && !e.ActorSeen.IsEmpty && e.ItemTemplateId.StartsWith(saw, StringComparison.Ordinal))) return;
            memory.RecordEvent(new InteractionEvent(now, Missed, default, what, saw + now.TotalMinutes.ToString(CultureInfo.InvariantCulture), 0, owner.Position));
        }

        /// <summary>True for a remembered crime against property: its subject is the whole deed and not the name of a victim.</summary>
        public static bool Is(InteractionEvent crime) => crime.EventType == PlayerCrimeRules.Seen
            && (Starts(crime, PropertyCrime.Theft) || Starts(crime, PropertyCrime.BreakIn) || Starts(crime, PropertyCrime.Damage));

        private static bool Starts(InteractionEvent crime, PropertyCrime kind)
            => crime.ItemTemplateId.StartsWith(kind.ToString().ToLowerInvariant() + "/", StringComparison.Ordinal);

        // Two different things taken from one house on one day are two thefts, the same thing twice is one.
        private static string Fold(string deed) => Fnv1a.Fold64(Fnv1a.OffsetBasis64, deed).ToString("x", CultureInfo.InvariantCulture);
    }
}
