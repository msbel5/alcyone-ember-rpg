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
using EmberCrpg.Simulation.Quest;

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
                // What is known stands there at once. The model's own words only join it, as they come.
                string sofar = string.IsNullOrWhiteSpace(_streamingPartialLine) ? null : _streamingPartialLine + " …";
                if (_knownLine != null) return sofar == null ? _knownLine : _knownLine + " " + sofar;
                if (sofar != null) return sofar;
                return string.IsNullOrEmpty(_activeDialogActor) ? "Thinking…" : _activeDialogActor + " thinks…";
            }
            // BUG-DIALOG-EMPTY: final guarantee — the dialog panel renders this string verbatim into a
            // label, so it must NEVER be null/empty/whitespace. BeginConversation/SelectTopic always
            // set a deterministic line, but guard here too so no future caller (or a read before any
            // conversation begins) can surface a blank box.
            return string.IsNullOrWhiteSpace(_currentDialogLine) ? "..." : _currentDialogLine;
        }
        private string _knownLine; // from the rules, while the model still looks for words of its own
        public bool IsThinking => _isDialogThinking;
        public string GetPortraitName() => _currentPortrait;
        // DLG-01: when an id-keyed lookup missed, the player is looking at "no one": an empty list is the honest answer.
        public IReadOnlyList<string> GetTopics()
            => _suppressGlobalTopicFallback ? new List<string>() : TopicsNow().Select(topic => topic.Id).ToList();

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
                if (EmberCrpg.Simulation.Inventory.LanternRules.Burns(_world)) self += " This traveller carries a burning lantern.";
                if (_knownBeforeVisit && traveller != null)
                    self += $" You already know this traveller, {traveller}. Do not introduce yourself again.";
                if (CompanionService.IsCompanion(_world, actor.Id))
                    self += " You travel with them as a trusted companion.";
                // The least certain lines go first when the prompt would grow too long for a small model.
                var memory = NpcMemoryLlmEnvelope.SpokenMemory(_world, actor.Id, question);
                while (memory.Sum(line => line.Length) > 1000) memory.RemoveAt(memory.Count - 1);
                if (memory.Count > 0) self += " What you remember, most certain first: " + string.Join(" ", memory);
            }
            // Their town by its own name. When it was called by the style of the world, a small model took that for the name.
            var home = actor == null ? default : ResolveNpcForActor(actor)?.Home ?? default;
            string town = _world.Overland != null && _world.Overland.TryGetSettlement(home, out var place) ? place.Name : ResolveStartingSettlementName();
            return $"You are {name}, {role}{(string.IsNullOrEmpty(town) ? string.Empty : " of " + town)}." + self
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

        private string ActiveMemoKey
            => !_activeDialogActorId.IsEmpty ? "id:" + _activeDialogActorId.Value : "name:" + _activeDialogActor;

        // W28: their own words become a memory once the player has seen them. SpokenText already cleaned the line.
        private void RecordNpcSaid(string line) => Remember("npc_said", line.Length > 90 ? line.Substring(0, 90) : line);

        private string LocalNews() => NpcExchangeService.RecentNews(_world, _activeDialogActorId)
            ?? RumorMillSystem.PickFor(_world, _activeDialogActorId.IsEmpty ? 7UL : _activeDialogActorId.Value,
                SettlementSiteId(CurrentSettlementOrStart), _world.Time);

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

        // M3a: a mid-stream partial is USER-VISIBLE. What may not be said in the end does not flash before either.
        private string TrimStreamPartial(string partial, string told, string question)
        {
            string line = SpokenBy(_activeDialogActor, SplitFollowups(DialogStreamText.WholeWords(partial)).Body);
            return SpokenLineGuard.Holds(line, told, question) ? line : string.Empty;
        }

        private static string SpokenBy(string name, string line)
            => DialogStreamText.WithoutSpeakerName(SanitizeNpcLine(line), name);

        // V3 YOLDAŞ: recruiting happens IN conversation — a civilian you are talking to can
        // be asked to travel with you; a companion can be released.
        private const string CompanionJoinTopic = "companion_join";
        private const string CompanionLeaveTopic = "companion_leave";

        private void AddCompanionTopic(List<AskAboutTopic> topics)
        {
            var actor = Speaker;
            if (actor == null || actor.Role == ActorRole.Enemy || actor.Role == ActorRole.Player || EmberCrpg.Simulation.World.WagonDrivers.WagonOf(_world, actor.Id) != null) return;
            topics.Add(CompanionService.IsCompanion(_world, actor.Id)
                ? new AskAboutTopic(CompanionLeaveTopic, "It is time we parted ways.", "They go home.", TopicKind.Deed)
                : new AskAboutTopic(CompanionJoinTopic, "Will you travel with me?", // a full company answers with its reason
                    "They choose. " + PlayerActionRules.Stakes(_world, PlayerAttempt.Recruit), TopicKind.Deed));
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
            _knownLine = null;
            AnswerNote = null;
        }

        public void SelectTopic(string topicId)
        {
            if (string.IsNullOrEmpty(topicId)) return;
            SupersedeDialogRequest();
            _topicsStale = true;
            var topic = Topic(topicId);
            if (topic == null)
            {
                // A late click does nothing. The page shows the new list with the next picture.
                _currentDialogLine = topicId == SwearTopic ? Oath(StoryWish.Swear) : "That moment has passed.";
                return;
            }
            SpeakPlayerQuestion(Sentence(topic));
            Take(topic);
        }

        // Picked or typed, it is the same choice.
        private void Take(AskAboutTopic topic)
        {
            if (topic.Id == OfferTopic) { Hear(topic.Answer); return; }
            _offer = null;
            bool again = Asked(topic);
            if (topic.Kind == TopicKind.News) _currentDialogLine = topic.Answer; // always today's
            else if (!TryHandleRoadTopic(topic.Id) && !TryHandleLawTopic(topic.Id) && !TryHandleStoryTopic(topic.Id, again) && !TryHandleCompanionTopic(topic.Id)
                && !TryHandleQuestInteractionTopic(topic.Id))
            {
                _currentDialogLine = (again && topic.Kind == TopicKind.Fact ? AsBefore : string.Empty) + topic.Answer;
                if (Speaker != null)
                {
                    _world.Events?.Append(new WorldEvent(_world.Time, WorldEventKind.ActorTalked, _activeDialogActorId,
                        default, $"topic_selected id:{topic.Id}"));
                    Remember("player_asked", topic.Id);
                }
                if (topic.Kind == TopicKind.Talk) GenerateAnswer(topic.Id, Sentence(topic), topic.Answer);
            }
            _topicsStale = true;
            MarkAsked(Topic(topic.Id)); // with the answer it has now, which a deed may have changed
        }

        public void AskFreeText(string question)
        {
            Audio.SpeechDirector.Ask();
            Hear(question);
        }

        /// <summary>Words said to this person. An action is resolved by the rules, a statement is kept as the
        /// player's claim, and a question gets what they know or a plain "I do not know".</summary>
        private void Hear(string words)
        {
            var text = (words ?? string.Empty).Trim();
            if (text.Length == 0) return;

            SupersedeDialogRequest();
            _topicsStale = true;
            _offer = null;
            if (WantsFine(Speaker))
            {
                _currentDialogLine = $"Words will not settle this. {_world.PlayerBountyGold} gold, or draw.";
                return;
            }
            // Typed or picked, it is the same: a choice of the page in the player's own words is that choice.
            if (TopicsNow().FirstOrDefault(topic => topic.Kind == TopicKind.Deed && string.Equals(Sentence(topic).TrimEnd('.', '?', '!'), text.TrimEnd('.', '?', '!'), System.StringComparison.OrdinalIgnoreCase)) is { } picked)
            {
                Take(picked);
                return;
            }
            if (TryHearOnTheRoad(text)) return;
            _pendingFateFollowups = null;
            if ((HearOfTheWatch(text, Speaker) ?? HearOfWaiting(text)) is { } told)
            {
                _oathOffered = false;
                _topicsStale = true;
                _currentDialogLine = told;
                _offer = ConsumePendingFateFollowups()?.FirstOrDefault();
                if (WorldDirector.ScreenRequestSignal.Pending != null) BrokenOffBecause = told; // it goes on in the world, or on a page of its own
                return;
            }
            _nightPrice = 0; // whatever else is said puts the price off the table
            if (!_activeDialogActorId.IsEmpty && TryPlayerAction(text, _activeDialogActorId, out var resolution))
            {
                _oathOffered = false;
                _currentDialogLine = resolution;
                _offer = ConsumePendingFateFollowups()?.FirstOrDefault(); // an offer becomes a choice in this conversation
                return;
            }
            text = NpcMemoryLlmEnvelope.SpokenText(text);
            if (text.Length == 0)
            {
                _currentDialogLine = "Could you put that another way?";
                return;
            }
            if (TryHearStory(text)) return;
            // A sentence of the story has its own reader. Here its words would only be found by chance.
            string line = NpcLocalVoice.Answer(_world, Speaker, TopicsNow().Where(topic => !IsSentence(topic.Label)).ToList(), LocalNews(), text, out bool known);
            var asked = known ? TopicsNow().FirstOrDefault(topic => topic.Answer == line && topic.Kind != TopicKind.Deed) : null;
            if (asked != null) { Take(asked); return; }
            bool claim = NpcLocalVoice.Classify(text) == PlayerSpeech.Claim;
            Remember(claim ? "player_told" : "player_asked", claim ? text : "free_text:" + text);
            _currentDialogLine = line;
            // A slip of the pen or of the microphone is asked back: "oak", where an oath was the subject.
            if (!known && !claim && NpcLocalVoice.Meant(TopicsNow(), text) is { } meant)
            {
                _offer = Sentence(meant);
                _currentDialogLine = $"Do you mean this? “{_offer}”";
                return;
            }
            // What the rules know is whole. A small model that adds to it says it twice, or the opposite.
            if (!known) GenerateAnswer("free_text:" + text, text, null, claim);
        }
    }
}
