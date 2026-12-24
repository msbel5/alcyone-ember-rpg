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
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        // ----- IDialogSource -----
        // Mami: _isDialogThinking surfaces a "thinking …" placeholder while
        // the NPC LLM (or DM ConsultFate) is still generating, so the panel
        // never shows a stale or empty line during background inference.
        /// <summary>M3b: the person of this world when we have one; FNV of the name for authored speakers.</summary>
        public ulong VoiceKey
            => !_activeDialogActorId.IsEmpty
                ? VoiceKeyOf(_activeDialogActorId)
                : EmberCrpg.Simulation.AiDm.NpcVoiceSignatureService.VoiceKeyFor(_activeDialogActor);

        public bool? SpeaksAsWoman => SpeakerLikeness?.Woman;

        private ulong VoiceKeyOf(ActorId person) => NpcVoiceSignatureService.VoiceKeyFor(_world.WorldProfile?.Seed ?? 0u, person.Value);

        public string GetCurrentLine()
        {
            if (_isDialogThinking)
            {
                // M3a: once tokens start flowing the placeholder yields to the LIVE text.
                if (!string.IsNullOrWhiteSpace(_streamingPartialLine))
                    return _streamingPartialLine + " …";
                return string.IsNullOrEmpty(_activeDialogActor) ? "Thinking…" : _activeDialogActor + " thinks…";
            }
            // BUG-DIALOG-EMPTY: final guarantee — the dialog panel renders this string verbatim into a
            // label, so it must NEVER be null/empty/whitespace. BeginConversation/SelectTopic always
            // set a deterministic line, but guard here too so no future caller (or a read before any
            // conversation begins) can surface a blank box.
            return string.IsNullOrWhiteSpace(_currentDialogLine) ? "..." : _currentDialogLine;
        }
        public bool IsThinking => _isDialogThinking;
        public string GetPortraitName() => _currentPortrait;
        // EMB-045: surface THIS actor's topics (role/faction-derived), not the global menu. Falls back
        // to the world list only when no conversation is active.
        public IReadOnlyList<string> GetTopics()
        {
            if (WantsFine(Speaker)) return new List<string> { PayFineTopic, RefuseFineTopic };
            var live = ActiveOptions;
            // LIVE BUG ('sadece any news cikiyor'): Begin seeded the memo BEFORE _conversation
            // had topics - an empty seed forever. Seed lazily HERE, where topics provably exist;
            // an all-consumed memo also refills (the well of questions never runs dry).
            if ((live == null || live.Count == 0)
                && _conversation != null && _conversation.Topics.Count > 0)
            {
                // W32-pre ('hepsini sorunca ayni liste geri geldi'): the refill offers the
                // UNSEEN remainder first; the full catalog returns only when truly exhausted.
                EmberCrpg.Domain.Memory.ActorMemory seenMemory = null;
                _world.NpcMemory?.TryGet(_activeDialogActorId, out seenMemory);
                var unseen = _conversation.Topics.Select(t => t.Id)
                    .Where(id => seenMemory == null || !seenMemory.HasDialogueSeen(id)).ToList();
                _liveOptions[ActiveMemoKey] = live = unseen.Count > 0
                    ? unseen
                    : _conversation.Topics.Select(t => t.Id).ToList();
            }
            if (live != null || !_activeDialogActorId.IsEmpty)
            {
                var topics = live == null ? new List<string>() : new List<string>(live);
                if (!topics.Contains(AnyNewsTopic)) topics.Insert(0, AnyNewsTopic); // W26: never consumed
                AppendStoryTopics(topics);
                AppendCompanionTopics(topics);
                return topics; // W23: consumed options are gone, followups have grown in
            }
            // DLG-01: when an id-keyed lookup missed, do NOT leak the global world topics — the
            // player is looking at "no one"; an empty topic list is the honest answer.
            if (_suppressGlobalTopicFallback)
                return new List<string>();
            return _world.Topics?.Select(t => t.Id).ToList() ?? new List<string>();
        }

        // REVIEW FIX (stale-reply race): _conversationSerial only changes per CONVERSATION, so
        // two requests in one conversation both passed the guard and the SLOWER inference won,
        // overwriting the newer answer and lying with the thinking flag. Each request now takes
        // a serial; only the LATEST may publish its line or clear the indicator.
        private int _dialogRequestSerial;

        // Who they are, what they do now, then what they remember. The question itself is the only turn, because
        // small local models otherwise continue a list of memories instead of speaking to the player.
        private string SpeakerPrompt(string name, string role, string question)
        {
            string self = string.Empty;
            var actor = Speaker;
            if (actor != null)
            {
                var disposition = (actor.Id.Value ^ unchecked((uint)(_world.PlayerProfile?.PersonalitySeed ?? 0))) % 3;
                self = actor.Mood.IsLow ? " You are weary and want to be left alone."
                    : disposition == 0 ? " You distrust strangers and protect your neighbours."
                    : disposition == 1 ? " You value loyalty and want news of old friends."
                    : " You welcome newcomers but put your livelihood first.";
                if (actor.Role == ActorRole.Guard && _world.PlayerBountyGold > 0)
                    self += " The watch is looking for this traveller."; // only a companion gets here, see WantsFine
                self += $" It is {_world.Time.Hour:00}:{_world.Time.Minute:00}.";
                var concern = NpcLocalVoice.Concern(actor);
                if (concern != null) self += " On your mind now: " + concern;
                var traveller = CompanionService.FindPlayer(_world)?.Name;
                if (_knownBeforeVisit && traveller != null)
                    self += $" You already know this traveller, {traveller}. Do not introduce yourself again.";
                if (CompanionService.IsCompanion(_world, actor.Id))
                    self += " You travel with them as a trusted companion.";
                // The least certain lines go first when the prompt would grow too long for a small model.
                var memory = NpcMemoryLlmEnvelope.SpokenMemory(_world, actor.Id, question);
                while (memory.Sum(line => line.Length) > 1000) memory.RemoveAt(memory.Count - 1);
                if (memory.Count > 0) self += " What you remember, most certain first: " + string.Join(" ", memory);
            }
            return $"You are {name}, {role} in a {StyleDescriptor()} town." + self
                + " Answer the last speaker in one or two short sentences. Speak as yourself. Keep memories private unless relevant. If you do not know, say so. Do not invent quests, perform actions or announce dice results.";
        }

        // Conversations are experiences: they become this person's memory of the player, never public facts.
        private void Remember(string eventType, string subject)
        {
            var actor = Speaker;
            if (actor == null || string.IsNullOrWhiteSpace(subject)) return;
            _world.NpcMemory ??= new EmberCrpg.Domain.Memory.NpcMemoryStore();
            _world.NpcMemory.GetOrCreate(actor.Id).RecordEvent(new EmberCrpg.Domain.Memory.InteractionEvent(
                _world.Time, eventType, CompanionService.FindPlayer(_world)?.Id ?? default,
                subject, string.Empty, 0, actor.Position));
        }

        // M3b.3: YOUR voice - derived from creation (name + class) like a forge portrait -
        // reads the question you CLICKED. What the player typed is private and never voiced (FRP-24).
        internal void SpeakPlayerQuestion(string questionText)
        {
            var player = CompanionService.FindPlayer(_world);
            if (player == null) return;
            Audio.SpeechDirector.Ask(PlayerVoiceService.PlayerVoiceKey(player.Name, _world.PlayerClassName),
                EmberCrpg.Simulation.CharacterCreation.PlayerLikeness.IsWoman(_world.PlayerProfile?.PortraitJson),
                NaturalQuestion(questionText));
        }

        // W23 DIALOG STATE MACHINE v1 (GemRB DLG skeleton + LLM content): per-NPC LIVE option
        // list - picked options are CONSUMED, the answer's FOLLOWUPS grow new ones, and the
        // memo SURVIVES farewell so reopening resumes where you left off.
        private readonly System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>> _liveOptions
            = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>();

        private string ActiveMemoKey
            => !_activeDialogActorId.IsEmpty ? "id:" + _activeDialogActorId.Value : "name:" + _activeDialogActor;

        private System.Collections.Generic.List<string> ActiveOptions
        {
            get { _liveOptions.TryGetValue(ActiveMemoKey, out var options); return options; }
        }

        private void ConsumeOption(string picked)
        {
            var options = ActiveOptions;
            options?.RemoveAll(o => string.Equals(o, picked, System.StringComparison.Ordinal));
            // W32-pre: consumed = SEEN, so the exhaustion refill can skip it.
            if (_world?.NpcMemory != null && !_activeDialogActorId.IsEmpty)
                _world.NpcMemory.GetOrCreate(_activeDialogActorId).MarkDialogueSeen(picked);
        }

        private void AbsorbFollowups(System.Collections.Generic.List<string> followups)
        {
            var options = ActiveOptions;
            if (options == null || followups == null) return;
            foreach (var question in followups)
                if (!options.Contains(question) && options.Count < 6)
                    options.Add(question);
        }

        internal const string AnyNewsTopic = "Any news?";

        // W28: their own words become a memory once the player has seen them. SpokenText already cleaned the line.
        private void RecordNpcSaid(string line) => Remember("npc_said", line.Length > 90 ? line.Substring(0, 90) : line);

        private string LocalNews() => NpcExchangeService.RecentNews(_world, _activeDialogActorId)
            ?? RumorMillSystem.PickFor(_world, _activeDialogActorId.IsEmpty ? 7UL : _activeDialogActorId.Value,
                SettlementSiteId(CurrentSettlementOrStart), _world.Time);

        internal const string FollowupsInstruction = EmberCrpg.Simulation.AiDm.DialogStreamText.FollowupsInstruction;

        internal static (string Body, System.Collections.Generic.List<string> Followups) SplitFollowups(string answer)
            => EmberCrpg.Simulation.AiDm.DialogStreamText.SplitFollowups(answer); // REFORM #3: pure + pinned

        internal static string NaturalQuestion(string label)
            => EmberCrpg.Simulation.AiDm.DialogStreamText.NaturalQuestion(label); // REFORM #3: pure + pinned

        // PLAYTEST FIX: deterministic seeds made every repeat of a question word-identical.
        private int NextAskCount(string askKey)
        {
            _topicAskCounts.TryGetValue(askKey, out var asked);
            _topicAskCounts[askKey] = asked + 1;
            return asked;
        }

        private static string RepeatAskSuffix(int askedBefore)
            => askedBefore <= 0
                ? string.Empty
                : " You have answered this before. Rephrase only what you know.";

        // M3a: a mid-stream partial is USER-VISIBLE - cut at anti-prompt echoes before they flash.
        private string TrimStreamPartial(string partial)
            => SpokenBy(_activeDialogActor, SplitFollowups(DialogStreamText.WholeWords(partial)).Body);

        private static string SpokenBy(string name, string line)
            => DialogStreamText.WithoutSpeakerName(SanitizeNpcLine(line), name);

        // V3 YOLDAŞ: recruiting happens IN conversation — a civilian you are talking to can
        // be asked to travel with you; a companion can be released. Topic ids double as the
        // player-facing labels (the panel renders topic ids verbatim).
        private const string CompanionJoinTopic = "companion_join: Travel with me";
        private const string CompanionLeaveTopic = "companion_leave: Part ways";

        private void AppendCompanionTopics(List<string> topics)
        {
            if (_conversation == null || _conversation.ActorId.IsEmpty) return;
            if (!_world.Actors.TryGet(_conversation.ActorId, out var actor) || actor == null) return;
            if (actor.Role == ActorRole.Enemy || actor.Role == ActorRole.Player) return;
            if (EmberCrpg.Simulation.Living.CompanionService.IsCompanion(_world, actor.Id))
                topics.Add(CompanionLeaveTopic);
            else
                topics.Add(CompanionJoinTopic); // a full company answers with its reason
        }

        private bool TryHandleCompanionTopic(string topicId)
        {
            if (topicId != CompanionJoinTopic && topicId != CompanionLeaveTopic) return false;
            if (_conversation == null || _conversation.ActorId.IsEmpty
                || !_world.Actors.TryGet(_conversation.ActorId, out var actor) || actor == null)
            {
                _currentDialogLine = "There is nobody here to recruit.";
                return true;
            }

            if (topicId == CompanionJoinTopic)
            {
                TryPlayerAction("I invite you to join me", actor.Id, out var result);
                _currentDialogLine = result ?? "You cannot issue an invitation right now.";
            }
            else if (EmberCrpg.Simulation.Living.CompanionService.TryDismiss(_world, actor.Id))
            {
                _currentDialogLine = "It was a good road. Find me if you need me.";
                if (!IsInThisPlace(actor))
                {
                    // shortcut: they are home at once, give them a real journey when people travel the overland.
                    actor.MoveTo(actor.Home);
                    var home = ResolveNpcForActor(actor)?.Home ?? default;
                    _currentDialogLine += $" I will start back to {(_world.Overland != null && _world.Overland.TryGetSettlement(home, out var town) ? town.Name : "home")}.";
                }
            }
            else
                _currentDialogLine = "But we were not travelling together.";
            return true;
        }

        private void SupersedeDialogRequest()
        {
            // Instant actions are answers too. A late greeting must not replace their result.
            _dialogRequestSerial++;
            _isDialogThinking = false;
            _streamingPartialLine = string.Empty;
            AnswerNote = null;
        }

        public void SelectTopic(string topicId)
        {
            // Audit (Phase 12 production wire, 2026-05-27): previously only set a
            // deterministic placeholder. Now (a) sets the deterministic fallback
            // from the seeded AskAboutTopic so the panel always renders SOMETHING
            // useful even with the LLM offline, (b) appends the WorldEvent
            // (unchanged), and (c) fires the async LLM topic-answer via
            // ForgeLocator.LlmRouter. The async path replaces _currentDialogLine
            // on success; _isDialogThinking gates the "thinking…" indicator.
            if (string.IsNullOrEmpty(topicId)) return;
            SupersedeDialogRequest();
            SpeakPlayerQuestion(GetTopicLabel(topicId) ?? topicId);
            if (TryHandleLawTopic(topicId)) return;
            if (TryHandleStoryTopic(topicId)) return;
            if (TryHandleCompanionTopic(topicId)) return;
            if (TryHandleQuestInteractionTopic(topicId)) return;

            // W26: 'Any news?' answers from the RumorMill - instant, deterministic, site-local,
            // and never consumed (there is always a next day's news).
            if (string.Equals(topicId, AnyNewsTopic, System.StringComparison.Ordinal))
            {
                _currentDialogLine = LocalNews() ?? "Quiet lately. Suspiciously quiet.";
                return;
            }
            ConsumeOption(topicId); // W23: a picked bubble pops

            // EMB-045: only this person's own topics are answered from the catalog. A grown follow-up is a
            // sentence of the player, so it takes the same road as typed text.
            var topic = _conversation != null && _conversation.IsActive ? _conversation.FindTopic(topicId)
                : _world.Topics?.FirstOrDefault(t => string.Equals(t.Id, topicId, System.StringComparison.Ordinal));
            if (topic == null)
            {
                Hear(topicId, topicId);
                return;
            }

            _currentDialogLine = !string.IsNullOrEmpty(topic.Answer) ? topic.Answer : "I have nothing to say about that.";
            if (Speaker != null)
            {
                _world.Events?.Append(new WorldEvent(_world.Time, WorldEventKind.ActorTalked, _activeDialogActorId,
                    default, $"topic_selected id:{topicId}"));
                Remember("player_asked", topicId);
            }
            GenerateAnswer(topicId, GetTopicLabel(topicId) ?? topicId, topic.Answer, topicId);
        }

        public void AskFreeText(string question)
        {
            Audio.SpeechDirector.Ask();
            Hear(question, null);
        }

        /// <summary>Words said to this person. An action is resolved by the rules, a statement is kept as the
        /// player's claim, and a question gets what they know or a plain "I do not know".</summary>
        private void Hear(string words, string askAgain)
        {
            var text = (words ?? string.Empty).Trim();
            if (text.Length == 0) return;

            SupersedeDialogRequest();
            if (WantsFine(Speaker))
            {
                _currentDialogLine = $"Words will not settle this. {_world.PlayerBountyGold} gold, or draw.";
                return;
            }
            if (!_activeDialogActorId.IsEmpty && TryPlayerAction(text, _activeDialogActorId, out var resolution))
            {
                _currentDialogLine = resolution;
                AbsorbFollowups(ConsumePendingFateFollowups()); // an offer becomes a choice in this conversation
                return;
            }
            text = NpcMemoryLlmEnvelope.SpokenText(text);
            if (text.Length == 0)
            {
                _currentDialogLine = "Could you put that another way?";
                return;
            }
            bool claim = NpcLocalVoice.Classify(text) == PlayerSpeech.Claim;
            Remember(claim ? "player_told" : "player_asked", claim ? text : "free_text:" + text);
            _currentDialogLine = NpcLocalVoice.Answer(_world, Speaker, _conversation?.Topics, LocalNews(), text, out bool known);
            GenerateAnswer("free_text:" + text, text, known ? _currentDialogLine : null, claim ? null : askAgain, claim);
        }
    }
}
