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
    /// <summary>What came of one blow: nobody saw it, those who saw it knew already, someone new saw it, or the
    /// watch knows and the fine stands.</summary>
    public enum CrimeOutcome { NoCrime, Unseen, Known, Seen, Fined }

    /// <summary>
    /// What a town makes of a blow the player struck at a peaceful person. The crime, the people who saw it, the
    /// report and the fine are separate steps: nobody saw it, nobody tells. Many saw it, it is still one crime.
    /// The player's own saved record holds what was judged and how many fines were paid.
    /// </summary>
    public static class PlayerCrimeRules
    {
        public const string Seen = ActorMemory.PlayerCrime;
        public const int AssaultFine = 40;
        public const int MurderFine = 120;
        public const int SightCells = 8;
        /// <summary>After dark a face is only known from this close.</summary>
        public const int NightFaceCells = 3;

        private const string Judged = "judged/", Paid = "fine_paid/", GaveUp = "gave_up/", Settled = "settled/";
        private static readonly string[] Accusations = { "told/assault/", "told/murder/", "told/theft/", "told/breakin/", "told/damage/" };

        /// <summary>Call after every blow. One victim, one day, one crime, however many blows fall. Killing them
        /// is a second one. The watch knows at once when the victim cries out or a guard stands there; anyone
        /// else has to walk to a guard first. Between two places nobody hears a cry: whoever lives through it
        /// tells the watch when they are home.</summary>
        public static CrimeOutcome Commit(WorldState world, ActorRecord victim, GridPosition culprit, GameTime now,
            Func<ActorRecord, bool> present = null)
        {
            var player = CompanionService.FindPlayer(world);
            if (player == null || victim == null || victim.Role == ActorRole.Enemy || victim.Role == ActorRole.Player)
                return CrimeOutcome.NoCrime;
            world.NpcMemory ??= new NpcMemoryStore();
            var law = world.NpcMemory.GetOrCreate(player.Id);
            bool killed = !victim.IsAlive;
            string incident = string.Join("/", killed ? "murder" : "assault", victim.Id.Value.ToString(CultureInfo.InvariantCulture),
                (now.TotalMinutes / GameTime.MinutesPerDay).ToString(CultureInfo.InvariantCulture),
                FinesPaid(law).ToString(CultureInfo.InvariantCulture));

            bool seen = false, news = false, fined = false, heard = world.OpenLand == null;
            var alarm = new List<ActorRecord>();
            foreach (var witness in world.Actors.Records)
            {
                if (!CanBearWitness(witness)) continue;
                bool victimSelf = witness.Id.Equals(victim.Id);
                if (!victimSelf && ((present != null && !present(witness)) || !Sees(world, witness, culprit))) continue;
                seen = true;
                news |= Remember(world, witness, player.Id, culprit, victim.Name, incident, killed ? MurderFine : AssaultFine, now, victim);
                if (heard && victimSelf || (witness.Role == ActorRole.Guard && !CompanionService.IsCompanion(world, witness.Id)))
                    alarm.Add(witness);
            }
            foreach (var witness in alarm) fined |= FileReport(world, witness, now);
            return fined ? CrimeOutcome.Fined : news ? CrimeOutcome.Seen : seen ? CrimeOutcome.Known : CrimeOutcome.Unseen;
        }

        internal static bool CanBearWitness(ActorRecord person)
            => person != null && person.IsAlive && person.Role != ActorRole.Enemy && person.Role != ActorRole.Player;

        /// <summary>Awake, near enough and with no wall and no shut door between.</summary>
        internal static bool Sees(WorldState world, ActorRecord witness, GridPosition culprit, int cells = SightCells)
            => witness.ActionState.CurrentAction != ActorActionType.Sleep && witness.Position.ChebyshevDistanceTo(culprit) <= cells
                && Sight.Clear(world.NavView, witness.Position, culprit);

        /// <summary>One witness keeps one memory of it, with the face only if they could make it out, and another one when they make it
        /// out later. True when it is new to them.</summary>
        internal static bool Remember(WorldState world, ActorRecord witness, ActorId culprit, GridPosition stands, string subject, string incident,
            int fine, GameTime now, ActorRecord victim = null, bool face = false)
        {
            var memory = world.NpcMemory.GetOrCreate(witness.Id);
            bool knowsFace = face || witness == victim || witness.Position.ChebyshevDistanceTo(stands) <= NightFaceCells || (now.Hour >= 6 && now.Hour < 20)
                || Inventory.LanternRules.Burns(world); // whoever carries a light is seen by it
            if (memory.Events.Any(e => e.EventType == Seen && e.ItemTemplateId == incident && (!knowsFace || !e.ActorSeen.IsEmpty))) return false;
            var place = victim?.Position ?? stands;
            memory.RecordEvent(new InteractionEvent(now, Seen, knowsFace ? culprit : default, subject, incident, fine, place));
            if (world.OpenLand == null) // out there it is no talk of any town yet
                world.Events?.Append(new WorldEvent(now, WorldEventKind.WitnessRecorded, witness.Id,
                    TownOf(world, witness), "witnessed player_crime"));
            return true;
        }

        /// <summary>A crime this person saw, whose culprit they know, and which nobody has been fined for yet.</summary>
        public static bool TryPending(WorldState world, ActorId witness, out InteractionEvent crime)
        {
            crime = default;
            if (world?.NpcMemory == null || !world.NpcMemory.TryGet(witness, out var memory) || !memory.Remembers(Seen)) return false;
            foreach (var known in memory.Events)
            {
                if (known.EventType != Seen || known.ActorSeen.IsEmpty || memory.HasDialogueSeen(GaveUp + known.ItemTemplateId)
                    || world.NpcMemory.GetOrCreate(known.ActorSeen).HasDialogueSeen(Judged + known.ItemTemplateId)) continue;
                crime = known;
                return true;
            }
            return false;
        }

        /// <summary>Made good between the two it concerns. Nobody carries it to the watch any more, and nobody holds it against the player.</summary>
        internal static void Settle(WorldState world, string incident)
        {
            var player = CompanionService.FindPlayer(world);
            if (player == null) return;
            world.NpcMemory.GetOrCreate(player.Id).MarkDialogueSeen(Judged + incident);
            world.NpcMemory.GetOrCreate(player.Id).MarkDialogueSeen(Settled + incident);
        }

        /// <summary>The watch hears everything this witness knows. Each crime is fined once, however often it is told.</summary>
        public static bool FileReport(WorldState world, ActorRecord witness, GameTime now)
        {
            bool filed = false;
            while (TryPending(world, witness.Id, out var crime))
            {
                world.NpcMemory.GetOrCreate(crime.ActorSeen).MarkDialogueSeen(Judged + crime.ItemTemplateId);
                world.PlayerBountyGold += crime.Amount;
                world.PlayerReputation -= crime.Amount >= MurderFine ? 5 : 2;
                world.Events?.Append(new WorldEvent(now, WorldEventKind.WitnessRecorded, witness.Id,
                    TownOf(world, witness), "reported player_crime"));
                filed = true;
            }
            return filed;
        }

        // The talk begins where it is told, among the people of the witness. A town is wider than its site.
        private static SiteId TownOf(WorldState world, ActorRecord witness)
            => Residents.SeedOf(world, witness.Id) is { } seed ? Residents.SiteOf(seed.Home) : PredationSystem.FallbackSite(world, witness.Position);

        /// <summary>No guard could be reached. This witness keeps the memory but stops running after the watch.</summary>
        public static void GiveUpReporting(WorldState world, ActorRecord witness)
        {
            while (TryPending(world, witness.Id, out var crime))
                world.NpcMemory.GetOrCreate(witness.Id).MarkDialogueSeen(GaveUp + crime.ItemTemplateId);
        }

        /// <summary>The whole fine or nothing. Paying closes the matter with the watch, not with the people who saw it.</summary>
        public static bool TryPayFine(WorldState world, ActorRecord guard, GameTime now, out string line)
        {
            int fine = world.PlayerBountyGold;
            var player = CompanionService.FindPlayer(world);
            if (fine <= 0 || player == null) { line = "There is no fine to pay."; return false; }
            if (world.PlayerGold < fine) { line = $"The fine is {fine} gold. You have {world.PlayerGold}."; return false; }
            world.PlayerGold -= fine;
            world.PlayerBountyGold = 0;
            var law = world.NpcMemory.GetOrCreate(player.Id);
            law.MarkDialogueSeen(Paid + (FinesPaid(law) + 1).ToString(CultureInfo.InvariantCulture));
            world.NpcMemory.GetOrCreate(guard.Id).RecordEvent(new InteractionEvent(now, "fine_paid", player.Id,
                player.Name, string.Empty, fine, guard.Position));
            line = $"{fine} gold ({world.PlayerGold + fine} → {world.PlayerGold}). The matter is closed. Do not make me regret it.";
            return true;
        }

        /// <summary>True while this person saw the player do harm that has not been paid for.</summary>
        public static bool Holds(WorldState world, ActorId person)
        {
            var player = CompanionService.FindPlayer(world);
            if (player == null || world.NpcMemory == null || !world.NpcMemory.TryGet(person, out var memory)) return false;
            var law = world.NpcMemory.GetOrCreate(player.Id);
            string settled = "/" + FinesPaid(law).ToString(CultureInfo.InvariantCulture);
            return memory.Events.Any(e => e.EventType == Seen && !e.ActorSeen.IsEmpty
                && e.ItemTemplateId.EndsWith(settled, StringComparison.Ordinal) && !law.HasDialogueSeen(Settled + e.ItemTemplateId));
        }

        /// <summary>What this guard was told about the player, with the name of who told it, or null.</summary>
        public static string Accusation(WorldState world, ActorId guard)
        {
            if (world.NpcMemory == null || !world.NpcMemory.TryGet(guard, out var memory)) return null;
            return memory.Events.LastOrDefault(e => e.EventType == "heard_news"
                && Accusations.Any(kind => e.ItemTemplateId.StartsWith(kind, StringComparison.Ordinal))).SubjectId;
        }

        public static bool IsVictim(InteractionEvent crime, ActorId person)
            => crime.ItemTemplateId.StartsWith("assault/" + person.Value.ToString(CultureInfo.InvariantCulture) + "/", StringComparison.Ordinal);

        public static bool IsMurder(InteractionEvent crime) => crime.ItemTemplateId.StartsWith("murder/", StringComparison.Ordinal);

        internal static int FinesPaid(WorldState world, ActorRecord player) => FinesPaid(world.NpcMemory.GetOrCreate(player.Id));

        private static int FinesPaid(ActorMemory law) => law.DialogueSeen.Count(e => e.StartsWith(Paid, StringComparison.Ordinal));
    }
}
