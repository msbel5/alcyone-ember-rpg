using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Memory;

namespace EmberCrpg.Simulation.AiDm
{
    public static class NpcMemoryLlmEnvelope
    {
        public static LlmRequest Build(NpcSeedRecord npc, WorldState world, ToolRegistry registry, int maxTokens, ulong seed)
        {
            if (npc == null) throw new ArgumentNullException(nameof(npc));
            if (world == null) throw new ArgumentNullException(nameof(world));
            var profile = world.WorldProfile;
            var system = $"{StyleGuideline(profile)} Persona: {npc.Name}, {npc.Role}, born {npc.BirthYear}.";
            var recent = new string[0];
            if (world.NpcMemory != null && world.NpcMemory.TryGet(new ActorId(npc.Id.Value), out var memory))
                recent = new MemoryRecallService().LastN(memory, 8).ToArray();
            return new LlmRequest(
                "npc_memory",
                "npc:" + npc.Id.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                registry == null ? null : registry.Descriptors,
                maxTokens,
                seed,
                system,
                recent);
        }

        /// <summary>The memory the NPC brings to its tongue: last N interaction events as
        /// prompt turns. THE canonical dialogue-context source - the live dialog path and the
        /// Gate9 proof both call this, so memory reaching the prompt is a tested invariant.</summary>
        public static System.Collections.Generic.List<string> RecallLines(WorldState world, ActorId actorId, int count)
        {
            var lines = new System.Collections.Generic.List<string>();
            if (world?.NpcMemory != null && !actorId.IsEmpty
                && world.NpcMemory.TryGet(actorId, out var memory))
                lines.AddRange(new MemoryRecallService().LastN(memory, count));
            return lines;
        }

        public const int MaxMemories = 8;

        /// <summary>
        /// What this person brings to the talk, most certain first: what they lived, what they were told and
        /// by whom, then the last words that were said. Each kind has its own places, so an old model answer
        /// never pushes out something that happened. Raw event ids and private story flags stay out.
        /// </summary>
        public static List<string> SpokenMemory(WorldState world, ActorId actorId, string currentQuestion = null)
        {
            var facts = new List<string>();
            if (world?.NpcMemory == null || actorId.IsEmpty || !world.NpcMemory.TryGet(actorId, out var memory))
                return facts;
            var told = new List<string>();
            var words = new List<string>();
            for (int i = memory.Events.Count - 1; i >= 0; i--)
            {
                var fact = memory.Events[i];
                if (fact.Timestamp.TotalMinutes > world.Time.TotalMinutes) continue;
                bool justNow = i == memory.Events.Count - 1 && currentQuestion != null; // it is the question itself
                string subject = NpcLocalVoice.Short(fact.SubjectId, 160);
                switch (fact.EventType)
                {
                    case "met_player": facts.Add($"You met {subject}."); break;
                    case "witnessed":
                        facts.Add(fact.ItemTemplateId == NpcLocalVoice.Together ? $"You would tell the traveller “{subject}”." : subject + ".");
                        break;
                    case "witnessed_attack": facts.Add("You saw an attack in the street."); break;
                    case PlayerCrimeRules.Seen:
                        string culprit = fact.ActorSeen.IsEmpty ? "someone you could not make out" : "this traveller";
                        facts.Add(PropertyCrimeRules.Is(fact) ? $"You saw {culprit} {subject}."
                            : PlayerCrimeRules.IsVictim(fact, actorId) ? $"You were struck by {culprit}."
                            : $"You saw {culprit} {(PlayerCrimeRules.IsMurder(fact) ? "kill" : "strike")} {subject}.");
                        break;
                    case PropertyCrimeRules.Found: facts.Add($"You found {subject}. You do not know who did it."); break;
                    case PropertyCrimeRules.Heard: facts.Add($"You heard {subject}. You did not see who it was."); break;
                    case PublicSpeech.Memory: facts.Add(fact.ActorSeen.IsEmpty ? $"You heard somebody speak aloud of {subject}. You do not know who it was." : $"You heard the traveller speak aloud of {subject}."); break;
                    case PropertyCrimeRules.Missed: facts.Add($"Somebody took {subject}. You do not know who."); break;
                    case "fine_paid": facts.Add("The traveller paid you their fine."); break;
                    case Quest.PaidWork.Memory: facts.Add($"The traveller {subject}. You paid them for it and are grateful."); break;
                    case "companion_joined": facts.Add($"You agreed to travel with {subject}."); break;
                    case "companion_left": facts.Add($"You parted ways with {subject}."); break;
                    case "player_action_succeeded":
                    case "player_action_failed": facts.Add(subject + "."); break;
                    case ActorMemoryEventTypes.TradedWith: facts.Add("You traded with the traveller."); break;
                    case "heard_news": told.Add($"You only heard this from others. {subject}."); break;
                    case "player_told":
                        if (!justNow) told.Add($"The traveller claimed “{subject}”. You did not see it yourself.");
                        break;
                    case "player_asked":
                        if (!justNow) words.Add($"The traveller asked “{subject.Replace('_', ' ')}”.");
                        break;
                    case "npc_said":
                        if (!SpokenLineGuard.Binds(subject)) words.Add($"You answered “{subject}”."); // an old invention does not grow
                        break;
                }
            }
            var lines = new List<string>();
            int toldCount = Math.Min(2, told.Count), wordCount = Math.Min(2, words.Count);
            lines.AddRange(facts.Take(MaxMemories - toldCount - wordCount).Reverse());
            lines.AddRange(told.Take(toldCount).Reverse());
            lines.AddRange(words.Take(wordCount).Reverse());
            return lines;
        }

        private static readonly Regex InternalMarkers = new Regex(
            @"\bday\s+\d+:|\b(?:npc_said|met_player|player_(?:asked|told|crime)|witnessed_attack|reported_attack|heard_news|shared_news|free_text|fine_paid|TradedWith|AiBark|player_action_(?:succeeded|failed)|companion_(?:joined|left|join|leave))\b" +
            @"|\(actor #|[{}\[\]<>`]|\b(?:user|system|assistant|memory):" + // data, code and chat scaffolding
            @"|\b(?:as an ai\b|language model\b|answer the last speaker|do not invent quests|what you remember, most certain first|on your mind now:)", // our own instructions
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string SpokenText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var marker = InternalMarkers.Match(text);
            int length = Math.Min(480, marker.Success ? marker.Index : text.Length);
            return text.Substring(0, length).Replace('\r', ' ').Replace('\n', ' ').Trim();
        }

        public static void RecordAcceptedBark(WorldState world, NpcId npcId, GameTime now, string summary)
        {
            if (world == null || npcId.IsEmpty || string.IsNullOrWhiteSpace(summary))
                return;
            if (world.NpcMemory == null) world.NpcMemory = new NpcMemoryStore();
            world.NpcMemory.GetOrCreate(new ActorId(npcId.Value)).RecordEvent(new InteractionEvent(now, "AiBark", default, summary.Trim(), string.Empty, 0, default));
        }

        private static string StyleGuideline(WorldProfile profile)
        {
            if (profile == null) return "Ground the answer in Ember's dark CRPG tone.";
            return $"World style {profile.Style}; genre {profile.Genre}; mood {profile.MoodKeyword}.";
        }
    }
}
