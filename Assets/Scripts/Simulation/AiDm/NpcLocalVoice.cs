using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.AiDm
{
    public enum PlayerSpeech { SmallTalk, Question, Request, Claim }

    /// <summary>
    /// What a person can say from their own life, without a model: what keeps them busy, the last thing that
    /// passed between them and the traveller, and plain uncertainty about the rest. The same sentences ground
    /// the model when there is one. Everything is read from this one person's memory.
    /// </summary>
    public static class NpcLocalVoice
    {
        /// <summary>Marks a "witnessed" memory shared with the player. It is worded as this person will say it.</summary>
        public const string Together = "together";

        private const RegexOptions Loose = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        private static readonly Regex Asks = new Regex(
            @"\?|^(?:please\s+|and\s+|so\s+)?(?:who|whom|whose|what|when|where|why|how|which|is|are|am|was|were|do|does|did|can|could|will|would|shall|should|may|might|has|have|had|any|tell|describe|explain)\b", Loose);
        private static readonly Regex Demands = new Regex(
            @"^(?:please\s+)?(?:give|show|bring|take|sell|buy|open|kill|attack|fetch|let|set|go|follow|stop|help\s+(?:me|us))\b", Loose);
        private static readonly Regex Small = new Regex(
            @"^(?:hello|hi|hey|greetings|good\s+(?:day|morning|evening|night)|well met|thanks?|thank you|sorry|bye|goodbye|farewell|yes|no|ok(?:ay)?)\b", Loose);
        private static readonly Regex News = new Regex(@"\b(?:news|rumou?rs?|gossip|heard|happen(?:ed|ing|s)?)\b", Loose);
        private static readonly Regex Remembers = new Regex(@"\b(?:remember|recall|know|recogni[sz]e)\s+(?:me|us|each other|one another)\b|\bwe(?: have|'ve)?(?: ever)? met\b|\bmet before\b", Loose);

        /// <summary>A statement is only the traveller's claim. It never becomes something this person saw.</summary>
        public static PlayerSpeech Classify(string text)
        {
            text = (text ?? string.Empty).Trim();
            if (Asks.IsMatch(text)) return PlayerSpeech.Question;
            int words = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            if (words < 3 || (words < 6 && Small.IsMatch(text))) return PlayerSpeech.SmallTalk;
            return Demands.IsMatch(text) ? PlayerSpeech.Request : PlayerSpeech.Claim;
        }

        /// <summary>What occupies this person right now, from their real action and needs; null on a quiet day.</summary>
        public static string Concern(ActorRecord actor)
        {
            if (actor == null) return null;
            switch (actor.ActionState.CurrentAction)
            {
                case ActorActionType.MoveToFood: return "I was on my way to eat.";
                case ActorActionType.TakeFood:
                case ActorActionType.ConsumeFood: return "You find me at my meal, but go on.";
                case ActorActionType.MoveToPlot: return "The field is waiting for me.";
                case ActorActionType.PlantSeed: return "The seed goes in today, so I listen while I work.";
                case ActorActionType.HarvestCrop:
                case ActorActionType.HaulCrop: return "The harvest will not carry itself, but I can spare a word.";
                case ActorActionType.MoveToBed: return "I was heading home to sleep.";
                case ActorActionType.Sleep: return "You woke me. It had better matter.";
                case ActorActionType.MoveToWorksite: return "I am due at work.";
                case ActorActionType.PerformWork: return "I have work in my hands, but I am listening.";
                case ActorActionType.OnWatch: return "I am on watch, so keep it short.";
                case ActorActionType.ReportCrime: return "Not now. The watch must hear what I saw.";
                case ActorActionType.Pursue: return "Stand aside. I am after someone.";
            }
            if (actor.Needs.Hunger.Value >= 70) return "I have not had a proper meal today.";
            if (actor.Needs.Fatigue.Value >= 70) return "I can hardly keep my eyes open.";
            return actor.Mood.IsLow ? "Forgive me, it has been a hard day." : null;
        }

        /// <summary>The last thing that really passed between them, in the speaker's own words; null when they
        /// only ever met. What was asked counts only if nothing weightier happened.</summary>
        public static string Recall(WorldState world, ActorId speaker)
        {
            if (world?.NpcMemory == null || !world.NpcMemory.TryGet(speaker, out var memory)) return null;
            string asked = null;
            for (int i = memory.Events.Count - 1; i >= 0; i--)
            {
                var fact = memory.Events[i];
                if (fact.Timestamp.TotalMinutes > world.Time.TotalMinutes) continue;
                string when = When(world.Time, fact.Timestamp);
                string subject = Short(fact.SubjectId, 120);
                switch (fact.EventType)
                {
                    case PlayerCrimeRules.Seen:
                        if (fact.ActorSeen.IsEmpty) break;
                        string amends = PlayerCrimeRules.Holds(world, speaker) ? "Keep your distance." : "You paid for it, so I will let it rest.";
                        return PropertyCrimeRules.Is(fact) ? $"{when} I saw you {subject}. {amends}"
                            : PlayerCrimeRules.IsVictim(fact, speaker) ? $"{when} you raised a hand against me. {amends}"
                            : $"{when} I saw what you did to {subject}. {amends}";
                    case "fine_paid": return $"{when} you paid your fine. Keep it that way.";
                    case Interaction.Amends.Memory: return $"{when} you {subject}. That took some courage.";
                    case PropertyCrimeRules.Found: return $"{when} I found {subject}. Nobody knows who it was. If you hear anything, tell me.";
                    case PropertyCrimeRules.Missed: return $"{when} somebody took {subject} from me. If you hear anything, tell me.";
                    case Quest.PaidWork.Memory: return $"{when} you {subject}. I have not forgotten it.";
                    case "met_player": return asked; // anything older is their own life, not a shared one
                    case "player_told": return $"{when} you told me “{subject}”. I have been turning it over since.";
                    case "player_asked": asked = asked ?? $"{when} you asked me {Asked(fact.SubjectId)}."; break;
                    case "companion_joined":
                        if (CompanionService.IsCompanion(world, speaker)) return "We share the road now. What do you need?";
                        break;
                    case "companion_left": return $"{when} we parted ways. It is good to see you whole.";
                    case ActorMemoryEventTypes.TradedWith: return $"{when} we traded. I hope it served you well.";
                    case "witnessed":
                        if (fact.ItemTemplateId == Together) return $"{when} {subject}.";
                        return world.IsShortAdventure && world.MainQuest.ReturnedHome
                            ? "People here still talk about who you brought home."
                            : "I keep thinking about what we spoke of. Is there any word?";
                    case "player_action_succeeded":
                        if (fact.ItemTemplateId == "FirstAid") return $"{when} you dressed my wounds. I have not forgotten it.";
                        if (fact.ItemTemplateId == "Distraction") return $"{when} I made that commotion for your coin. Keep my name out of it.";
                        if (fact.ItemTemplateId == "Bluff") return $"{when} I let you pass. I hope I was right to.";
                        break;
                    case "player_action_failed":
                        if (fact.ItemTemplateId == "Recruit") return $"{when} you asked me to leave with you. My answer has not changed.";
                        if (fact.ItemTemplateId == "Distraction") return $"{when} you offered me coin to start a brawl. I still will not.";
                        if (fact.ItemTemplateId == "FirstAid") return $"{when} you tried to tend my wounds. It was kindly meant.";
                        return $"{when} you tried to get past the watch. I remember.";
                }
            }
            return asked;
        }

        /// <summary>An honest answer to anything the player types when no model speaks. <paramref name="known"/>
        /// is true when the line comes from something this person really knows.</summary>
        public static string Answer(WorldState world, ActorRecord speaker, IReadOnlyList<AskAboutTopic> topics,
            string news, string text, out bool known)
        {
            known = false;
            ulong pick = (speaker?.Id.Value ?? 7UL) + (ulong)(text ?? string.Empty).Length;
            switch (Classify(text))
            {
                case PlayerSpeech.SmallTalk:
                    if (Regex.IsMatch(text, @"\bthank", Loose)) return "You are welcome.";
                    if (Regex.IsMatch(text, @"\b(?:bye|goodbye|farewell)\b", Loose)) return "Safe roads.";
                    return Concern(speaker) ?? "Good day to you.";
                case PlayerSpeech.Claim:
                    return Pick(pick, "I will remember you said that.", "I had not heard that. I will keep it in mind.",
                        "If that is so, it matters. I will not forget it.");
                case PlayerSpeech.Request:
                    return Pick(pick, "That is not something I can do for you.", "You ask too much of me.");
            }
            if (topics != null)
                foreach (var topic in topics)
                    if (topic != null && Mentions(text, topic)) { known = true; return topic.Answer; }
            if (Remembers.IsMatch(text))
            {
                known = true;
                return (speaker == null ? null : Recall(world, speaker.Id)) ?? "We have met, but little has passed between us.";
            }
            if (News.IsMatch(text))
            {
                known = news != null;
                return news ?? "Nothing has reached my ears.";
            }
            var liking = speaker == null ? null : Likings.About(EmberCrpg.Simulation.Living.Residents.SeedOf(world, speaker.Id), text);
            if (liking != null) { known = true; return liking; }
            return Pick(pick, "I do not know. I would only be guessing.", "That is beyond me.",
                "No one has told me anything about that.");
        }

        /// <summary>The subject whose word is nearly the one that was said: it begins alike and differs by two letters at the most. Null when
        /// a word fits as it is, or none does.</summary>
        public static AskAboutTopic Meant(IReadOnlyList<AskAboutTopic> topics, string text)
        {
            AskAboutTopic best = null;
            int least = 3;
            foreach (Match said in Regex.Matches((text ?? string.Empty).ToLowerInvariant(), @"[\p{L}]{3,}"))
                foreach (var topic in topics)
                    foreach (Match word in Regex.Matches((topic.Id + " " + topic.Label).ToLowerInvariant(), @"[\p{L}]{4,}"))
                    {
                        if (Vague.Contains(word.Value) || Vague.Contains(said.Value) || word.Value[0] != said.Value[0] || word.Value[1] != said.Value[1]) continue;
                        int apart = Apart(said.Value, word.Value);
                        if (apart >= least) continue;
                        (best, least) = (topic, apart);
                    }
            return best;
        }

        private static int Apart(string a, string b)
        {
            var row = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) row[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                int before = row[0]++;
                for (int j = 1; j <= b.Length; j++)
                    (before, row[j]) = (row[j], Math.Min(Math.Min(row[j], row[j - 1]) + 1, before + (a[i - 1] == b[j - 1] ? 0 : 1)));
            }
            return row[b.Length];
        }

        private static bool Mentions(string text, AskAboutTopic topic)
        {
            foreach (var word in (topic.Id + " " + topic.Label).Split(' ', '_', '-'))
                if (word.Length > 3 && !Vague.Contains(word) && Regex.IsMatch(text, @"\b" + Regex.Escape(word) + @"\b", Loose))
                    return true;
            return false;
        }

        private static readonly HashSet<string> Vague = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "their", "about", "matters", "recent", "local", "work", "life", "land", "working", "goods", "hereabouts",
              // and what stands in any sentence at all
              "the", "this", "that", "these", "those", "there", "then", "than", "them", "they", "you", "your", "what", "when", "where", "which", "who", "whom", "why", "how", "with", "will", "would",
              "want", "were", "was", "for", "from", "have", "has", "had", "here", "her", "his", "him", "can", "could", "should", "shall", "take", "tell", "talk", "speak", "say", "ask", "and", "are",
              "not", "now", "any", "all", "some", "more", "very", "know", "need", "like", "come", "back", "people", "place", "happened", "brought", "read", "give", "make", "does", "did" };

        private static string Pick(ulong key, params string[] lines) => lines[(int)(key % (ulong)lines.Length)];

        private static string When(GameTime now, GameTime then)
        {
            long days = now.TotalMinutes / GameTime.MinutesPerDay - then.TotalMinutes / GameTime.MinutesPerDay;
            return days <= 0 ? "Earlier today" : days == 1 ? "Yesterday" : "Some days ago";
        }

        private static string Asked(string subject) => subject.StartsWith("free_text:", StringComparison.Ordinal)
            ? "“" + Short(subject, 120) + "”" : "about the " + subject.Replace('_', ' ');

        internal static string Short(string text, int max)
        {
            // The address of a typed question would be taken for a marker of our own, and the question behind it would be cut off.
            text = NpcMemoryLlmEnvelope.SpokenText(text?.Replace("free_text:", string.Empty)).TrimEnd('.', ' ');
            if (text.Length <= max) return text;
            int space = text.LastIndexOf(' ', max);
            return text.Substring(0, space > 0 ? space : max) + "…";
        }
    }
}
