using System;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Rng;

namespace EmberCrpg.Simulation.AiDm
{
    public enum PlayerAttempt { None, Recruit, FirstAid, Distraction, Bluff, Sneak }

    /// <summary>Only explicit player declarations can reach this resolver. No LLM output is executed.</summary>
    public static class PlayerActionRules
    {
        public const int DistractionCost = 5;

        public static PlayerAttempt Parse(string input)
        {
            if (string.IsNullOrWhiteSpace(input) || input.Contains("?")) return PlayerAttempt.None;
            var text = input.Trim().ToLowerInvariant();
            if (Regex.IsMatch(text, @"\b(if|not|never|don['’]?t|won['’]?t|would|might|can|could|should|instead|unless|without)\b"))
                return PlayerAttempt.None;
            // NPC speech like "you asked me to lie" is never an action command.
            var verb = Regex.Replace(text, @"^(?:i |/act |/roll |roll (?:for )?)?(?:try to |attempt to )?", "");
            if (Regex.IsMatch(verb, @"^(?:persuade|convince|invite|recruit|persuasion|ask)\b") &&
                Regex.IsMatch(verb, @"\b(join|recruit|company|party|travel with|come with|follow me|accompany)\b"))
                return PlayerAttempt.Recruit;
            if (Regex.IsMatch(verb, @"^(?:bandage|dress|treat|bind|heal|mend|patch|clean|apply first aid|tend)\b") &&
                Regex.IsMatch(verb, @"\b(wounds?|injuries|injury|myself|my ?self|yourself|you|me|first aid)\b"))
                return PlayerAttempt.FirstAid;
            if (Regex.IsMatch(verb, @"^(?:pay|hire|offer|bribe|give)\b") &&
                Regex.IsMatch(verb, @"\b(distract|distraction|brawl|commotion|fight|diversion)\b"))
                return PlayerAttempt.Distraction;
            if (!Regex.IsMatch(verb, @"\b(guards?|watch|sentry|patrol|gate)\b")) return PlayerAttempt.None;
            if (Regex.IsMatch(verb, @"^(?:bluff|deceive|trick|lie to|deception)\b")) return PlayerAttempt.Bluff;
            if (Regex.IsMatch(verb, @"^(?:sneak|slip|creep|stealth)\b")) return PlayerAttempt.Sneak;
            return PlayerAttempt.None;
        }

        /// <summary>Two commands in one sentence. Nothing is rolled: the first one is offered on its own.</summary>
        public static bool IsCompound(string input) =>
            Regex.Split(input ?? string.Empty, @"[,;.]|\b(?:and|then|while|before|after|so)\b", RegexOptions.IgnoreCase)
                .Count(part => Parse(part) != PlayerAttempt.None) > 1;

        /// <summary>These are the only actions a DM may suggest. The player must still declare one.</summary>
        public static string Example(PlayerAttempt action, string name = null)
        {
            switch (action)
            {
                case PlayerAttempt.Recruit: return $"I persuade {name ?? "someone nearby"} to join me";
                case PlayerAttempt.Distraction: return $"I pay {(name == null ? "" : name + " ")}5 gold for a distraction";
                case PlayerAttempt.FirstAid: return name == null ? "I bandage my wounds" : $"I bandage {name}'s wounds";
                case PlayerAttempt.Bluff: return "I bluff the guard" + (name == null ? "" : " " + name);
                case PlayerAttempt.Sneak: return "I sneak past the guard";
                default: return null;
            }
        }

        /// <summary>The price and the odds, told before the player commits.</summary>
        public static string Stakes(WorldState world, PlayerAttempt action)
        {
            if (!world.Actors.TryFirstByRole(ActorRole.Player, out var player) || player == null) return string.Empty;
            var odds = OddsOf(world, player, action);
            return $"One {odds.skill} check, {odds.threshold}% chance." +
                (action == PlayerAttempt.Distraction ? " It costs 5 gold, paid only if they agree." : string.Empty) +
                (action == PlayerAttempt.FirstAid ? " One try for each wound." : " There is no second try until the story moves on.");
        }

        // The watch of a town remembers as one: another guard is not another chance at the same crossing.
        private static bool IsCrossing(PlayerAttempt action) =>
            action == PlayerAttempt.Distraction || action == PlayerAttempt.Bluff || action == PlayerAttempt.Sneak;

        internal static (string skill, string attribute, int threshold) OddsOf(WorldState world, ActorRecord player, PlayerAttempt action)
        {
            string skill = action == PlayerAttempt.FirstAid ? "medicine" : action == PlayerAttempt.Sneak ? "stealth"
                : action == PlayerAttempt.Bluff ? "deception" : "persuasion";
            bool social = skill == "persuasion" || skill == "deception";
            int attribute = social ? player.Stats.Pre : action == PlayerAttempt.Sneak ? player.Stats.Agi : player.Stats.Ins;
            bool trained = Array.IndexOf(world.PlayerProfile?.SkillIds ?? Array.Empty<string>(), skill) >= 0;
            int standing = social ? Math.Max(-15, Math.Min(15, world.PlayerReputation * 3)) : 0;
            return (skill, social ? "PRE" : action == PlayerAttempt.Sneak ? "AGI" : "INS",
                Math.Max(5, Math.Min(95, attribute + standing + (trained ? 10 : 0))));
        }

        public static bool TreatSelf(string input) => Regex.IsMatch(input, @"\b(my|myself|me)\b", RegexOptions.IgnoreCase);

        public static bool PaysExactCost(string input)
            => Regex.IsMatch(input, @"\b5\s*(?:g|gold|coins)\b", RegexOptions.IgnoreCase)
                && Regex.Matches(input, @"\d+").Count == 1;

        public static string Resolve(WorldState world, PlayerAttempt action, ActorRecord target, GridPosition playerPosition,
            bool guardPresent, bool confirmsCost, int reachCells = CompanionService.RecruitReachCells, ulong town = 0)
            => Resolve(world, action, target, playerPosition, guardPresent, confirmsCost, out _, reachCells, town);

        /// <param name="success">False also when it was not even tried.</param>
        public static string Resolve(WorldState world, PlayerAttempt action, ActorRecord target, GridPosition playerPosition,
            bool guardPresent, bool confirmsCost, out bool success, int reachCells = CompanionService.RecruitReachCells, ulong town = 0)
        {
            success = false;
            if (action == PlayerAttempt.None || !world.Actors.TryFirstByRole(ActorRole.Player, out var player)
                || player == null || !player.IsAlive)
                return "There is no action to take.";
            if (target == null || !target.IsAlive || target.Role == ActorRole.Enemy ||
                (target.Role == ActorRole.Player && action != PlayerAttempt.FirstAid))
                return "Approach a living, friendly target first.";
            bool self = target.Id.Equals(player.Id);
            if (!self && playerPosition.ChebyshevDistanceTo(target.Position) > reachCells)
                return $"Move closer to {target.Name} first.";

            // People do not lend a hand to someone they saw do harm. Paying the fine, or tending the wound, mends that.
            if (!self && action != PlayerAttempt.FirstAid && target.Role != ActorRole.Guard && PlayerCrimeRules.Holds(world, target.Id))
                return $"{target.Name} saw what you did and wants nothing to do with you. Settle your fine with the watch first.";

            var health = target.Vitals.Health;
            bool passage = world.MainQuest.WatchPassages.Contains(town);
            switch (action)
            {
                case PlayerAttempt.Recruit:
                    if (world.CompanionIds.Contains(target.Id)) return "You already travel together.";
                    if (world.CompanionIds.Count >= CompanionService.MaxCompanions)
                        return "Your company is full. Part ways with someone first.";
                    if (target.Role == ActorRole.Guard && world.PlayerBountyGold > 0)
                        return "The watch has your description. Clear your bounty first.";
                    break;
                case PlayerAttempt.FirstAid:
                    if (health.Current >= health.Max) return "There are no wounds to dress.";
                    break;
                case PlayerAttempt.Distraction:
                    if (passage) return "You already have a way past the watch here.";
                    if (target.Role == ActorRole.Guard || !guardPresent) return "Find a civilian near the watch.";
                    if (!confirmsCost) return "A distraction costs 5 gold on agreement. Say “I pay 5 gold for a distraction” to try.";
                    if (world.PlayerGold < DistractionCost) return "You need 5 gold to make that offer.";
                    break;
                case PlayerAttempt.Bluff:
                case PlayerAttempt.Sneak:
                    if (passage) return "You already have a way past the watch here.";
                    if (target.Role != ActorRole.Guard) return "Get within sight of the watch first.";
                    break;
                default: return "Describe what you want to try.";
            }

            // One check for one situation. Rewording, waiting, reloading, a new day or another guard is not a
            // new situation: a new wound is, and so is the next act of the story. The dialogue set is saved
            // whole and never trimmed, so it holds the outcome as "key=what happened".
            var memory = world.NpcMemory.GetOrCreate(target.Id);
            int stage = action == PlayerAttempt.FirstAid ? target.Wounds : world.MainQuest.Act;
            var ledger = IsCrossing(action) ? world.NpcMemory.GetOrCreate(player.Id) : memory;
            string key = action == PlayerAttempt.FirstAid ? $"attempt/{action}/wound{stage}"
                : IsCrossing(action) ? $"attempt/{action}/{town}/{stage}" : $"attempt/{action}/{stage}";
            string before = ledger.DialogueSeen.FirstOrDefault(entry => entry.StartsWith(key + "=", StringComparison.Ordinal));
            // Someone who said yes and was let go keeps their word.
            if (action == PlayerAttempt.Recruit && ledger.DialogueSeen.Any(entry => entry.EndsWith("=" + JoinsText(target), StringComparison.Ordinal)))
                return CompanionService.TryRecruit(world, target.Id, playerPosition, out string refusal, reachCells)
                    ? JoinsText(target) : refusal;
            if (before == null && action != PlayerAttempt.FirstAid && memory.HasDialogueSeen($"attempt/{action}/{stage}"))
                before = key + "=It did not work."; // saves before v3 kept no outcome
            if (before != null)
                return $"You already tried this. {before.Substring(key.Length + 1)} " + (action == PlayerAttempt.FirstAid
                    ? "Only a new wound can be treated again. Sleep mends the rest."
                    : "Nothing will change that until the story moves on.");

            var (skill, attribute, threshold) = OddsOf(world, player, action);
            uint seed = unchecked((uint)world.RoomSeed ^ ((uint)target.Id.Value * 2654435761u)
                ^ ((uint)action * 2246822519u) ^ ((uint)stage * 3266489917u));
            int roll = new XorShiftRng(seed).RollPercent();
            success = roll <= threshold;
            int spent = 0;
            string fact;
            if (!success)
                fact = action == PlayerAttempt.FirstAid ? "The dressing slips. No health restored." :
                    action == PlayerAttempt.Recruit ? $"{target.Name} declines to join you." :
                    action == PlayerAttempt.Distraction ? $"{target.Name} refuses. You keep your coins." :
                    "The watch stops you at the crossing.";
            else if (action == PlayerAttempt.Recruit)
            {
                if (!CompanionService.TryRecruit(world, target.Id, playerPosition, out string reason, reachCells)) return reason;
                fact = JoinsText(target);
            }
            else if (action == PlayerAttempt.FirstAid)
            {
                var healed = health.Restore(8);
                target.ApplyVitals(target.Vitals.WithHealth(healed));
                Quest.PaidWork.Tended(world, target.Id);
                fact = $"{(self ? "You recover" : target.Name + " recovers")} {healed.Current - health.Current} health ({health.Current} → {healed.Current}).";
            }
            else
            {
                world.MainQuest.WatchPassages.Add(town);
                if (action == PlayerAttempt.Distraction)
                {
                    spent = DistractionCost;
                    world.PlayerGold -= spent;
                    fact = $"{target.Name} takes 5 gold ({world.PlayerGold + spent} → {world.PlayerGold}) and starts a commotion. The watch leaves the passage clear.";
                }
                else fact = action == PlayerAttempt.Sneak ? "You slip past the watch unseen." : $"{target.Name} accepts your story and lets you pass.";
            }

            ledger.MarkDialogueSeen(key + "=" + fact);
            // A guard cannot recall a player they never noticed.
            var witness = success && action == PlayerAttempt.Sneak ? world.NpcMemory.GetOrCreate(player.Id) : memory;
            witness.RecordEvent(new InteractionEvent(world.Time, success ? "player_action_succeeded" : "player_action_failed",
                player.Id, fact, action.ToString(), spent, self ? playerPosition : target.Position));
            return $"{fact}  [{skill} · {attribute} · d100 {roll} vs {threshold} · {(success ? "success" : "failure")}]";
        }

        private static string JoinsText(ActorRecord target) => $"{target.Name} joins your company.";
    }
}
