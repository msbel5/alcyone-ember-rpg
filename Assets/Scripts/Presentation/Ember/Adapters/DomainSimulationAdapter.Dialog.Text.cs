using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Infrastructure.AiDm;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.AiDm;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        /// <summary>
        /// The first words of a conversation, always there before any model answers. A stranger hears what keeps
        /// this person busy; someone they know hears the last thing that passed between them.
        /// </summary>
        private string LocalGreeting(NpcSeedRecord npc)
        {
            string name = Speaker?.Name ?? npc?.Name ?? _activeDialogActor;
            if (npc == null && Speaker == null)
                return (string.IsNullOrWhiteSpace(name) ? "Someone" : name) + " waits for you to speak.";

            ulong who = Speaker != null ? Speaker.Id.Value : npc.Id.Value;
            uint h = unchecked(((uint)who * 2654435761u)
                ^ ((uint)(_world.Time.TotalMinutes / GameTime.MinutesPerDay) * 40503u) ^ 0x9E37u);
            string concern = NpcLocalVoice.Concern(Speaker);
            if (_knownBeforeVisit)
            {
                if (EmberCrpg.Simulation.Living.CompanionService.IsCompanion(_world, _activeDialogActorId))
                    return concern ?? "I am with you. What do you need?";
                string[] again =
                {
                    "Well met once more.", "You again. Good.", "The road keeps bringing you back.",
                    (EmberCrpg.Simulation.Living.CompanionService.FindPlayer(_world)?.Name ?? "Traveller") + ", come closer.",
                };
                return again[h % (uint)again.Length] + " "
                    + (NpcLocalVoice.Recall(_world, _activeDialogActorId) ?? concern ?? "What do you need?");
            }

            int hour = _world.Time.Hour;
            int slot = hour < 5 || hour >= 21 ? 2 : hour < 10 ? 3 : hour < 17 ? 0 : 1; // the order of GreetingMatrix
            string[] pool = GreetingPool(npc == null ? 0 : SocialGroupFor(npc.Role), slot);
            string line = string.Format(pool[h % (uint)pool.Length], name,
                ResolveStartingSettlementName() ?? "this holding");
            string more = concern
                ?? (((h >> 8) % 100) < 35 ? ComposeRumor(h) : null)
                ?? (_world.IsShortAdventure && !_world.MainQuest.ReturnedHome
                    ? "Three of ours went below with the last caravan. None have come back." : null);
            return more == null ? line : line + " " + more;
        }

        // DFU social groups — tone per group: day, evening, night, morning, then two lines for any hour.
        private static int SocialGroupFor(EmberCrpg.Domain.Worldgen.NpcRole role)
        {
            switch (role)
            {
                case EmberCrpg.Domain.Worldgen.NpcRole.Merchant:
                case EmberCrpg.Domain.Worldgen.NpcRole.Innkeeper: return 1;
                case EmberCrpg.Domain.Worldgen.NpcRole.Priest:
                case EmberCrpg.Domain.Worldgen.NpcRole.Scholar: return 2;
                case EmberCrpg.Domain.Worldgen.NpcRole.Noble: return 3;
                case EmberCrpg.Domain.Worldgen.NpcRole.Outlaw: return 4;
                default: return 0; // farmers, guards, smiths, artisans — commoners
            }
        }

        private static readonly string[][] GreetingMatrix =
        {
            new[] { "Fair day to you, stranger. {1} keeps us busy.", "Long day behind me. Say what you need.", "You walk late. Honest folk are abed.", "Up with the sun, same as every day in {1}.", "Yes? What is it?", "I have not seen you here before." },
            new[] { "Welcome, welcome! Coin opens every door in {1}.", "Closing soon — but for you, I'll linger.", "Trade at this hour? Desperate... or rich.", "First customer of the morning brings luck!", "Looking, or buying?", "Mind the goods. What can I do for you?" },
            new[] { "The Flame keeps {1}, traveler. Peace upon you.", "Evening rites soon. Speak, but be brief.", "The night watch belongs to the faithful. Why are YOU awake?", "A blessed morning. The embers burned clean.", "Speak freely. I am listening.", "Every visitor brings a question. What is yours?" },
            new[] { "{0} acknowledges you. State your business in {1}.", "You interrupt my evening. Make it worth my while.", "Audiences at this hour are... irregular.", "Mornings are for petitions. You have one, I assume?", "Be quick, please.", "You have a moment of my time." },
            new[] { "Keep your voice down. Daylight has eyes in {1}.", "Dusk's good for business. Yours or mine?", "Night work, is it? Now you speak my tongue.", "Mornings are for marks. Don't be one.", "Say it quietly.", "Who sent you?" },
        };

        private static string[] GreetingPool(int group, int slot)
        {
            var row = GreetingMatrix[group];
            return new[] { row[slot], row[4], row[5] };
        }

        // Hearsay for an opening line: something that really happened, or where the dark places are.
        private string ComposeRumor(uint h)
        {
            var events = _world.Events?.Events;
            if ((h & 1) == 0 && events != null)
            {
                var narratable = new List<string>();
                for (int i = events.Count - 1; i >= 0 && i >= events.Count - 32; i--)
                {
                    var line = NarrateEvent(events[i]);
                    if (line != null) narratable.Add(line);
                }
                if (narratable.Count > 0) return narratable[(int)(h % (uint)narratable.Count)];
            }
            var delve = NearestDungeonRow();
            return !delve.HasTarget ? null : delve.DistanceTiles == 0
                ? "Mind yourself. Dark things stir under this place."
                : $"Mind yourself. Dark things stir at {delve.TargetName}, {DaysAway(delve)} of here.";
        }

        private static string NarrateEvent(WorldEvent e)
        {
            if (e == null) return null;
            switch (e.Kind)
            {
                case WorldEventKind.NeedChanged:
                    return e.Reason != null && e.Reason.StartsWith("meal_eaten", System.StringComparison.Ordinal)
                        ? "The tavern table has been busy of late — folk are eating well."
                        : null;
                case WorldEventKind.WitnessRecorded:
                    return "Someone was set upon in the open street — people SAW it happen.";
                case WorldEventKind.GuardResponded:
                    return "The watch crossed steel with a prowler; there is blood on the cobbles.";
                case WorldEventKind.ShortageDetected:
                    return "Grain runs thin — the fields are being planted in a hurry.";
                case WorldEventKind.CaravanArrived:
                    return "A caravan rolled in off the trade road, wheels heavy.";
                case WorldEventKind.CaravanStalled:
                    return "A caravan has stalled on the trade road; its goods have not arrived.";
                case WorldEventKind.PriceChanged:
                    return "Market prices have shifted again; the merchants are muttering.";
                case WorldEventKind.FactionReputationChanged:
                    return "Word is the guilds' tempers have turned — friendships strain and mend.";
                case WorldEventKind.CombatResolved:
                    return "Blood was spilled not far from here, they say.";
                case WorldEventKind.PlantHarvested:
                    return "The harvest came in from the fields.";
                case WorldEventKind.ChronicleEvent:
                    if (e.Reason == EmberCrpg.Simulation.Quest.Homecoming.News) return EmberCrpg.Simulation.Quest.Homecoming.NewsLine;
                    if (e.Reason != null && e.Reason.Contains("festival"))
                        return "The festival is still on everyone's lips.";
                    if (e.Reason != null && e.Reason.Contains("caravan_surge"))
                        return "A grain caravan came through — the larders are full for once.";
                    if (e.Reason != null && e.Reason.Contains("border_dispute"))
                        return "The law and the merchants are at each other's throats again.";
                    return "The chroniclers wrote a new page this month, so folk whisper.";
                default:
                    return null;
            }
        }

        // BUG-DIALOG-BRAND: WorldProfile.Style is an INTERNAL codename enum (e.g. "LowFantasy").
        // Interpolating it verbatim into an NPC prompt makes the local model narrate the real brand
        // ("Welcome to the world of Morrowind"). Produce a brand-safe, human descriptor instead: drop any
        // brand/codename token, split the CamelCase enum into spaced lowercase words, and fall back to a
        // generic phrase when nothing usable remains.
        private string StyleDescriptor()
        {
            var raw = _world.WorldProfile?.Style.ToString();
            if (string.IsNullOrWhiteSpace(raw)) raw = "low-fantasy";

            // Strip known IP brand/codenames (case-insensitive). "elder ?scrolls" matches "elderscrolls"
            // and "elder scrolls".
            raw = System.Text.RegularExpressions.Regex.Replace(
                raw,
                "morrowind|daggerfall|tamriel|skyrim|oblivion|elder ?scrolls",
                string.Empty,
                System.Text.RegularExpressions.RegexOptions.IgnoreCase);

            // Split CamelCase / PascalCase boundaries into spaces, then lowercase. "LowFantasy" -> "Low Fantasy".
            raw = System.Text.RegularExpressions.Regex.Replace(raw, "(?<=[a-z0-9])(?=[A-Z])", " ");
            // Collapse runs of whitespace that the brand strip may have left behind.
            raw = System.Text.RegularExpressions.Regex.Replace(raw, "\\s+", " ").Trim().ToLowerInvariant();

            return string.IsNullOrWhiteSpace(raw) ? "low-fantasy" : raw;
        }

        // BUG-DIALOG-TURNLEAK: the local model sometimes echoes the prompt's chat-turn scaffolding back
        // into its completion (e.g. "...What brings you here?\nUser:"). Cut the response at the FIRST
        // leaked turn/role/memory marker so only the in-character head survives. Returns "" when there is
        // nothing usable, so callers keep their deterministic line.
        private static string SanitizeNpcLine(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            if (LooksLikeLlmProviderFailure(raw)) return string.Empty;

            string[] markers =
            {
                "User:", "Assistant:", "System:", "<|im", "Memory:", "\nUser", "\nMemory"
            };

            int cut = -1;
            foreach (var marker in markers)
            {
                int idx = raw.IndexOf(marker, System.StringComparison.OrdinalIgnoreCase);
                if (idx >= 0 && (cut < 0 || idx < cut))
                    cut = idx;
            }

            var head = cut >= 0 ? raw.Substring(0, cut) : raw;
            return EmberCrpg.Simulation.AiDm.NpcMemoryLlmEnvelope.SpokenText(head);
        }

        private static bool LooksLikeLlmProviderFailure(string raw)
        {
            var lower = raw.Trim().ToLowerInvariant();
            return lower.StartsWith("native error:", System.StringComparison.Ordinal)
                || lower.Contains("llama_decode failed")
                || lower.Contains("invalidinputbatch")
                || lower.Contains("native model missing")
                || lower.Contains("llamasharp) not enabled");
        }

        /// <summary>The one place that asks a model for text. It stops as soon as nobody waits for the answer,
        /// so the next question does not stand in line behind an old one.</summary>
        private static LlmResponse CompleteLlmOrEmpty(EmberCrpg.Simulation.AiDm.ILlmRouter router, LlmRequest request,
            System.Func<bool> wanted, System.Action<string> onPartial = null)
        {
            try
            {
                if (router is EmberCrpg.Simulation.AiDm.LlmRoutingService local)
                    return local.Complete(request, text =>
                    {
                        if (!wanted()) throw new System.OperationCanceledException();
                        onPartial?.Invoke(text);
                    }, out _);
                if (router is OpenRouterSession online)
                    using (var gone = new System.Threading.CancellationTokenSource())
                    {
                        var reply = online.CompleteAsync(request, gone.Token);
                        while (!reply.Wait(100))
                            if (!wanted()) gone.Cancel();
                        return reply.Result;
                    }
                return router.Complete(request, out _);
            }
            catch (System.Exception ex)
            {
                UnityEngine.Debug.LogWarning("[DialogLLM] provider failed; keeping deterministic line. " + ex.GetType().Name);
                return new LlmResponse(string.Empty, null, 0);
            }
        }

        /// <summary>Asking once more makes sense.</summary>
        public static bool ModelCanAnswer => ForgeLocator.LlmRouter != null && (ForgeLocator.TextHealth?.Invoke().CanAnswer ?? true);

        // FRP-21: the game's own line is never passed off as a live answer. Null when the model's line was used.
        private static string NoteOn(EmberCrpg.Simulation.AiDm.ILlmRouter router, LlmResponse response, bool used, string refused)
        {
            if (!used)
                return OwnNotes(!string.IsNullOrWhiteSpace(response?.Text) ? refused
                    : ForgeLocator.TextHealth?.Invoke().Problem ?? (router == null ? "it was not started" : "it gave no answer"));
            ForgeLocator.TextSource = router is OpenRouterSession ? "OpenRouter" : "this computer";
            return null;
        }

        private static string OwnNotes(string why)
        {
            ForgeLocator.TextSource = "the game's own notes";
            return "From the game's own notes, not the language model: " + why.TrimEnd('.') + ".";
        }
    }
}
