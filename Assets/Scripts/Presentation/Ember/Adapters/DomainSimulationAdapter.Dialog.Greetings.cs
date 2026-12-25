using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Simulation.AiDm;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        private static TextTurnQueue TextTurns => ForgeLocator.TextTurns;

        // One tick is 0.83 s: after about 20 seconds of silence the local line stands and a late reply is ignored.
        private const int SilentTicks = 24;
        private const string TooLate = "it has not answered in 20 seconds";
        private int _dialogWaitTicks;
        private System.Action _speakAgain;

        /// <summary>Why the line on screen is the game's own, or null while it is the model's.</summary>
        public string AnswerNote { get; private set; }

        /// <summary>Asks once more for the line the model did not give. Nothing is said or remembered twice.</summary>
        public void AskAgain()
        {
            if (AnswerNote == null) return;
            Audio.SpeechDirector.Ask();
            _speakAgain();
        }

        private void GenerateGreeting(string name, NpcSeedRecord npc)
        {
            string recall = _knownBeforeVisit ? NpcLocalVoice.Recall(_world, _activeDialogActorId) : null;
            _ = SpeakAsync("npc_greeting", 100, 0UL, name, npc,
                recall == null ? " Greet them briefly." : " Greet them briefly and mention this in your own words: " + recall,
                _knownBeforeVisit ? "Good day. We meet again." : "Good day.");
        }

        /// <summary>
        /// One spoken line, for a generated or an authored person, for a greeting or an answer. The local line
        /// is already set. While the player still waits for exactly this one, the model may take the place of a line that
        /// knows nothing or add to <paramref name="known"/>, as long as it stays within what it was told.
        /// </summary>
        private async Task SpeakAsync(string kind, int maxTokens, ulong salt, string name, NpcSeedRecord npc,
            string instruction, string spoken, string known = null)
        {
            _speakAgain = () => _ = SpeakAsync(kind, maxTokens, salt + 1UL, name, npc, instruction, spoken, known);
            AnswerNote = null;
            var router = ForgeLocator.LlmRouter;
            if (router == null || string.IsNullOrEmpty(name))
            {
                AnswerNote = NoteOn(router, null, false, null);
                return;
            }

            int conversation = _conversationSerial;
            int request = ++_dialogRequestSerial;
            bool Wanted() => conversation == Volatile.Read(ref _conversationSerial)
                && request == Volatile.Read(ref _dialogRequestSerial);

            _isDialogThinking = true;
            _dialogWaitTicks = 0;
            _knownLine = known;
            _streamingPartialLine = string.Empty;
            string trade = npc == null ? "a resident" : WithArticle(npc.Role.ToString().ToLowerInvariant());
            ulong seed = (npc != null ? npc.Id.Value : Fnv1a.Fold64(1469598103934665603UL, name)) + salt;
            var prompt = new LlmRequest(kind, "npc:" + ActiveMemoKey, null, maxTokens, seed,
                SpeakerPrompt(name, trade, spoken) + instruction, new[] { spoken });
            string told = prompt.SystemPrompt + " " + NamesHere();

            var response = await Task.Run(() => TextTurns.Run(TextTurn.Player, Wanted,
                () => CompleteLlmOrEmpty(router, prompt, Wanted,
                    text => _mainThreadApply.Enqueue(() => { if (Wanted()) _streamingPartialLine = TrimStreamPartial(text, told, spoken); }))));
            // DET-02: applied on the main-thread tick, never on the thread the await resumes on.
            _mainThreadApply.Enqueue(() =>
            {
                if (!Wanted()) return;
                var line = SpokenLineGuard.Finished(SpokenBy(name, SplitFollowups(response?.Text).Body));
                bool holds = SpokenLineGuard.Holds(line, told, spoken);
                if (holds)
                {
                    _currentDialogLine = known == null ? line : SpokenLineGuard.WithoutEcho(known + " " + line);
                    RecordNpcSaid(line); // what was refused was never said
                }
                AnswerNote = NoteOn(router, response, holds, line.Length > 0 ? "its answer went beyond what this person knows" : "its answer could not be used");
                _isDialogThinking = false;
            });
        }

        // Neighbours, the town and those who are missing may be called by name.
        private string NamesHere() => string.Join(" ", _world.Actors.Records.Where(IsInThisPlace).Select(actor => actor.Name)) + " " + ResolveStartingSettlementName()
            + (_world.IsShortAdventure ? $" {HomeName} {LostName} {Missing.Others} {FinalDelveName()}" : string.Empty);

        private void GiveUpOnSilentModel()
        {
            if (_isDialogThinking && ++_dialogWaitTicks > SilentTicks)
            {
                SupersedeDialogRequest();
                AnswerNote = OwnNotes(TooLate);
            }
            if (_isFateThinking && ++_fateWaitTicks > SilentTicks)
            {
                _consultSerial++;
                ResolveConsult(_consultFallback, OwnNotes(TooLate));
            }
        }

        private static string WithArticle(string noun)
            => ("aeiou".IndexOf(noun[0]) >= 0 ? "an " : "a ") + noun;
    }
}
