using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.AiDm;

namespace EmberCrpg.Simulation.Living
{
    /// <summary>People of one place tell each other what they saw or did themselves, whether the player is there
    /// or not. Hearsay is never told on, so a story does not grow or run in circles. Player words, failed stealth
    /// checks and model completions can never become public facts.</summary>
    public static class NpcExchangeService
    {
        private const int EarshotCells = 4;

        public static int Exchange(WorldState world, GameTime now)
        {
            int conversations = 0;
            var homes = Residents.Homes(world);
            var busy = new HashSet<ulong>(); // one talk an hour is enough for anybody
            foreach (var speaker in world.Actors.Records)
            {
                if (busy.Contains(speaker?.Id.Value ?? 0UL) || !CanChat(speaker)
                    || !world.NpcMemory.TryGet(speaker.Id, out var diary)) continue;
                foreach (var fact in Untold(diary, now))
                {
                    var listener = Listener(world, speaker, fact, homes, busy);
                    if (listener == null) continue;
                    Tell(world, speaker, listener, fact, now);
                    busy.Add(speaker.Id.Value);
                    busy.Add(listener.Id.Value);
                    conversations++;
                    break;
                }
            }
            return conversations;
        }

        /// <summary>The witness stands before a guard. The guard learns it from them by name, and it is filed once.</summary>
        public static void ReportToWatch(WorldState world, ActorRecord witness, ActorRecord guard, GameTime now)
        {
            if (PlayerCrimeRules.TryPending(world, witness.Id, out var crime)) Tell(world, witness, guard, crime, now);
        }

        private static void Tell(WorldState world, ActorRecord speaker, ActorRecord listener, InteractionEvent fact, GameTime now)
        {
            var heard = world.NpcMemory.GetOrCreate(listener.Id);
            var diary = world.NpcMemory.GetOrCreate(speaker.Id);
            var site = PredationSystem.FallbackSite(world, speaker.Position);
            string news = $"{speaker.Name} told me: “{Say(world, speaker, fact)}”";
            bool dispute = OtherAccount(heard, fact, out var theirs);
            if (dispute)
            {
                news += " " + AskTheDm(world, listener, fact, site, now);
                heard.MarkDialogueSeen(ToldKey(theirs)); // both sides are out: the listener does not bring it up again
            }
            diary.MarkDialogueSeen(ToldKey(fact));
            diary.RecordEvent(new InteractionEvent(now, "shared_news", listener.Id,
                $"I told {listener.Name} what happened." + (dispute ? " They saw it differently." : ""), ToldKey(fact), 0, speaker.Position));
            heard.RecordEvent(new InteractionEvent(now, "heard_news", speaker.Id, news, ToldKey(fact), 0, listener.Position));
            world.Events?.Append(new WorldEvent(now, WorldEventKind.ActorTalked, speaker.Id,
                site, SharedReason + listener.Id.Value.ToString(CultureInfo.InvariantCulture)));
            // An eyewitness who tells a guard has reported it. What a guard hears from anyone else proves nothing.
            if (fact.EventType == PlayerCrimeRules.Seen && listener.Role == ActorRole.Guard)
                PlayerCrimeRules.FileReport(world, speaker, now);
        }

        private const string SharedReason = "news_shared listener:";

        /// <summary>What a passer-by hears when this event is an exchange of news, and who it was told to; or null.</summary>
        public static string Overheard(WorldState world, WorldEvent evt, out string listener)
        {
            listener = null;
            if (evt?.Reason == null || !evt.Reason.StartsWith(SharedReason, StringComparison.Ordinal)
                || !ulong.TryParse(evt.Reason.Substring(SharedReason.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                || !world.NpcMemory.TryGet(new ActorId(id), out var memory)) return null;
            var heard = memory.Events.LastOrDefault(e => e.EventType == "heard_news" && e.ActorSeen.Equals(evt.ActorId));
            listener = world.Actors.TryGet(new ActorId(id), out var other) ? other.Name : null;
            int open = heard.SubjectId?.IndexOf('“') ?? -1, close = heard.SubjectId?.IndexOf('”') ?? -1;
            return open < 0 || close < open ? null : heard.SubjectId.Substring(open + 1, close - open - 1);
        }

        // Asleep, in a fight or running to the watch: not now. Someone at work can still exchange a word.
        private static bool CanChat(ActorRecord actor)
        {
            if (actor == null || !actor.IsAlive || actor.Role == ActorRole.Player || actor.Role == ActorRole.Enemy) return false;
            switch (actor.ActionState.CurrentAction)
            {
                case ActorActionType.Sleep:
                case ActorActionType.Hunt:
                case ActorActionType.StrikeQuarry:
                case ActorActionType.Pursue:
                case ActorActionType.Confront:
                case ActorActionType.Flee:
                case ActorActionType.ReportCrime: return false;
                default: return true;
            }
        }

        // The weightiest matter first, then the newest. A day later it is no longer news.
        private static IEnumerable<InteractionEvent> Untold(ActorMemory diary, GameTime now) => diary.Events
            .Where(e => Weight(e) > 0 && e.Timestamp.TotalMinutes <= now.TotalMinutes
                && now.TotalMinutes - e.Timestamp.TotalMinutes <= GameTime.MinutesPerDay && !diary.HasDialogueSeen(ToldKey(e)))
            .OrderByDescending(Weight).ThenByDescending(e => e.Timestamp.TotalMinutes).ToList();

        private static int Weight(InteractionEvent fact)
        {
            switch (fact.EventType)
            {
                case PlayerCrimeRules.Seen: return 4;
                case "witnessed_attack":
                case PropertyCrimeRules.Found:
                case PropertyCrimeRules.Missed: return 3;
                case PropertyCrimeRules.Heard: return 2;
                case "companion_joined":
                case "companion_left": return 2;
                case "player_action_succeeded": return fact.ItemTemplateId == "Distraction" || fact.ItemTemplateId == "FirstAid" ? 1 : 0;
                case "player_action_failed": return fact.ItemTemplateId == "Recruit" ? 1 : 0;
                default: return 0;
            }
        }

        private static string ToldKey(InteractionEvent fact) => "told/" + (fact.EventType == PlayerCrimeRules.Seen
            ? fact.ItemTemplateId
            : fact.EventType + "/" + fact.Timestamp.TotalMinutes.ToString(CultureInfo.InvariantCulture)
                + "/" + fact.ActorSeen.Value.ToString(CultureInfo.InvariantCulture));

        /// <summary>The closest person of the same place who can hear it, does not know it, and may be told.</summary>
        private static ActorRecord Listener(WorldState world, ActorRecord speaker, InteractionEvent fact,
            Dictionary<ulong, SettlementId> homes, HashSet<ulong> busy)
        {
            // A friend on the road keeps the player's doings to themselves.
            if (fact.EventType == PlayerCrimeRules.Seen && CompanionService.IsCompanion(world, speaker.Id)) return null;
            ActorRecord nearest = null;
            int best = EarshotCells;
            foreach (var other in world.Actors.Records)
            {
                if (!CanChat(other) || other.Id.Equals(speaker.Id) || busy.Contains(other.Id.Value)) continue;
                int distance = speaker.Position.ChebyshevDistanceTo(other.Position);
                if (distance > best || (distance == best && nearest != null && other.Id.Value >= nearest.Id.Value)) continue;
                if (homes.TryGetValue(speaker.Id.Value, out var here) && homes.TryGetValue(other.Id.Value, out var there) && !here.Equals(there)
                    && !CompanionService.IsCompanion(world, speaker.Id) && !CompanionService.IsCompanion(world, other.Id)) continue;
                // Nobody admits to a guard that they were paid to distract the watch.
                if (other.Role == ActorRole.Guard && fact.ItemTemplateId == "Distraction") continue;
                if (!Sight.Clear(world.NavView, speaker.Position, other.Position)) continue;
                if (world.NpcMemory.TryGet(other.Id, out var memory) && KnowsTheSame(memory, fact)) continue;
                nearest = other;
                best = distance;
            }
            return nearest;
        }

        private static bool SameMatter(InteractionEvent a, InteractionEvent b) => a.EventType == b.EventType
            && (a.EventType == PlayerCrimeRules.Seen ? a.ItemTemplateId == b.ItemTemplateId
                : a.EventType == "witnessed_attack" && a.Timestamp.TotalMinutes == b.Timestamp.TotalMinutes);

        private static bool KnowsTheSame(ActorMemory memory, InteractionEvent fact)
            => memory.Events.Any(e => (SameMatter(e, fact) && e.ActorSeen.Equals(fact.ActorSeen))
                || (e.EventType == "heard_news" && e.ItemTemplateId == ToldKey(fact)));

        // They saw the same thing happen and name someone else, or one of them could not see who it was.
        private static bool OtherAccount(ActorMemory memory, InteractionEvent fact, out InteractionEvent other)
        {
            other = memory.Events.FirstOrDefault(e => SameMatter(e, fact) && !e.ActorSeen.Equals(fact.ActorSeen));
            return !string.IsNullOrEmpty(other.EventType);
        }

        private static string Say(WorldState world, ActorRecord speaker, InteractionEvent fact)
        {
            switch (fact.EventType)
            {
                case PlayerCrimeRules.Seen:
                    string who = fact.ActorSeen.IsEmpty ? "someone I could not make out"
                        : world.NpcMemory.GetOrCreate(speaker.Id).HasDialogueSeen("met_player")
                            ? CompanionService.FindPlayer(world)?.Name ?? "a stranger" : "a stranger";
                    if (PropertyCrimeRules.Is(fact)) return $"I saw {who} {fact.SubjectId}.";
                    if (PlayerCrimeRules.IsVictim(fact, speaker.Id)) return $"I was struck by {who}.";
                    return PlayerCrimeRules.IsMurder(fact) ? $"I saw {who} strike down {fact.SubjectId}."
                        : $"I saw {who} raise a hand against {fact.SubjectId}.";
                case "witnessed_attack": return "I saw an attack in town.";
                case PropertyCrimeRules.Heard: return $"I heard {fact.SubjectId}. I could not see who it was.";
                case PropertyCrimeRules.Found: return $"I found {fact.SubjectId}, and I do not know who it was.";
                case PropertyCrimeRules.Missed: return $"Somebody took {fact.SubjectId}, and I do not know who.";
                case "companion_joined": return $"I set out with {fact.SubjectId}.";
                case "companion_left": return $"I parted ways with {fact.SubjectId}.";
                case "player_action_succeeded":
                    return fact.ItemTemplateId == "FirstAid" ? "A traveller tended my wounds." : "I started that commotion near the watch.";
                default: return "I turned down an invitation to leave town.";
            }
        }

        // Two accounts that do not agree go to the DM once. The DM may confirm only what the listener can see
        // right now and never says who was right.
        private static string AskTheDm(WorldState world, ActorRecord listener, InteractionEvent fact, SiteId site, GameTime now)
        {
            var registry = new ToolRegistry();
            DmAgentToolSurface.RegisterAll(registry);
            var router = new ToolCallRouter(new ToolCallValidator());
            var dm = new DmAgentEscalationService();
            dm.RegisterHandlers(router, world, request =>
                request == "accounts_differ" && world.Actors.TryGet(fact.ActorSeen, out var suspect)
                && suspect != null && suspect.IsAlive && suspect.Role == ActorRole.Enemy
                && listener.Position.ChebyshevDistanceTo(suspect.Position) <= 1 ? "nearby" : "pass");
            var verdict = dm.EscalateNpcToDm("accounts_differ", registry, router, now, site, world.Events, null);
            return verdict.Accepted && verdict.Payload == "nearby"
                ? "The one they mean stands close by." : "I saw it differently, and we could not settle it.";
        }

        public static string RecentNews(WorldState world, ActorId listener)
        {
            if (world?.NpcMemory == null || !world.NpcMemory.TryGet(listener, out var memory)) return null;
            for (int i = memory.Events.Count - 1; i >= 0; i--)
            {
                var fact = memory.Events[i];
                long age = world.Time.TotalMinutes - fact.Timestamp.TotalMinutes;
                if (fact.EventType == "heard_news" && age >= 0 && age < RumorMillSystem.LifeMinutes)
                    return fact.SubjectId;
            }
            return null;
        }
    }
}
