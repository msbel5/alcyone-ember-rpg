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
        private string _dialogWaitTopic;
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
                _knownBeforeVisit ? "Good day. We meet again." : "Good day.", null);
        }

        /// <summary>
        /// One spoken line, for a generated or an authored person, for a greeting or an answer. The local line
        /// is already set; the model only replaces it while the player is still waiting for exactly this one.
        /// </summary>
        private async Task SpeakAsync(string kind, int maxTokens, ulong salt, string name, NpcSeedRecord npc,
            string instruction, string spoken, string topicId)
        {
            _speakAgain = () => _ = SpeakAsync(kind, maxTokens, salt + 1UL, name, npc, instruction, spoken, topicId);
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
            _dialogWaitTopic = topicId;
            _streamingPartialLine = string.Empty;
            string trade = npc == null ? "a resident" : WithArticle(npc.Role.ToString().ToLowerInvariant());
            ulong seed = (npc != null ? npc.Id.Value : Fnv1a.Fold64(1469598103934665603UL, name)) + salt;
            var prompt = new LlmRequest(kind, "npc:" + ActiveMemoKey, null, maxTokens, seed,
                SpeakerPrompt(name, trade, spoken) + instruction, new[] { spoken });

            var response = await Task.Run(() => TextTurns.Run(TextTurn.Player, Wanted,
                () => CompleteLlmOrEmpty(router, prompt, Wanted,
                    text => _mainThreadApply.Enqueue(() => { if (Wanted()) _streamingPartialLine = TrimStreamPartial(text); }))));
            // DET-02: applied on the main-thread tick, never on the thread the await resumes on.
            _mainThreadApply.Enqueue(() =>
            {
                if (!Wanted()) return;
                var split = SplitFollowups(response?.Text);
                var line = SpokenBy(name, split.Body);
                if (line.Length > 0)
                {
                    _currentDialogLine = line;
                    RecordNpcSaid(line);
                }
                AnswerNote = NoteOn(router, response, line.Length > 0, "its answer could not be used");
                AbsorbFollowups(split.Followups);
                _isDialogThinking = false;
            });
        }

        private void GiveUpOnSilentModel()
        {
            if (_isDialogThinking && ++_dialogWaitTicks > SilentTicks)
            {
                SupersedeDialogRequest();
                AnswerNote = OwnNotes(TooLate);
                if (_dialogWaitTopic != null && ActiveOptions != null && !ActiveOptions.Contains(_dialogWaitTopic))
                    ActiveOptions.Insert(0, _dialogWaitTopic); // it can be asked again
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
