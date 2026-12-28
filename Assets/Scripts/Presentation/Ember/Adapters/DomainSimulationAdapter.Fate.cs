using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Core;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        private bool _fateReady;
        private int _consultSerial;
        private int _fateWaitTicks;
        private string _consultFallback = string.Empty;
        private int _storySerial;
        private string _storyFact;
        private string _storyLine;

        // Derived flavor is deliberately not a new world fact. A load or another quest update
        // invalidates pending prose; the save always contains the confirmed outcome.
        public string LatestStory => _world.LastNarrative == _storyFact && !string.IsNullOrEmpty(_storyLine)
            ? _storyLine : _world.LastNarrative ?? string.Empty;

        internal void NarrateStory(string fact, bool closing = false)
        {
            if (string.IsNullOrWhiteSpace(fact)) return;
            _storyFact = _world.LastNarrative = fact;
            _world.MainQuest.Story.Add(new EmberCrpg.Domain.Quest.StoryEntry { Minutes = _world.Time.TotalMinutes, Text = fact });
            _storyLine = null;
            LogCombat(fact);
            int serial = ++_storySerial;
            var router = ForgeLocator.LlmRouter;
            if (router == null || !EmberCrpg.Domain.Configuration.EmberRuntimeOptionsProvider.Current.WorldHost.ShowAtmosphere) return;
            var known = new DmKnowledge().Add("", fact);
            if (closing) known.Add("", _world.PlayerProfile?.PersonalHistory).Add("", _world.MainQuest.Reason);
            var request = new LlmRequest("dm_narration", "story", null, closing ? 130 : 60, (ulong)_tick,
                (closing ? $"You close the story of the adventurer who lived it. {SceneWords()} In two or three short sentences, say what this ending means to them. Use only what is written here. "
                    : $"In one short sentence, describe the atmosphere after this event. {SceneWords()} ") +
                "No new events, characters, promises, instructions, dialogue or numbers. Address the adventurer as you.",
                new[] { closing ? known.ToString() : fact });
            _ = FinishStoryAsync(router, request, fact, serial, known, closing);
        }

        private async Task FinishStoryAsync(ILlmRouter router, LlmRequest request, string fact, int serial, DmKnowledge known, bool closing)
        {
            var actors = _world.Actors;
            ulong place = CurrentSettlementKey;
            var response = await Task.Run(() => TextTurns.Run(TextTurn.Atmosphere,
                () => serial == Volatile.Read(ref _storySerial), () => CompleteLlmOrEmpty(router, request,
                    () => serial == Volatile.Read(ref _storySerial) && (closing || !TextTurns.PlayerWaits)))); // a mood gives way to a question
            _mainThreadApply.Enqueue(() =>
            {
                if (serial != _storySerial || _world.Actors != actors || _world.LastNarrative != fact
                    || CurrentSettlementKey != place) return;
                string line = CleanNarration(response);
                if (line.Length == 0 || line == fact || !known.Supports(line)) return;
                _storyLine = fact + "\n" + line;
                if (closing) _world.MainQuest.Story.FindLast(entry => entry.Text == fact).Text = _storyLine; // the ending is kept as it was read
                LogCombat(line); // the event itself was told when it happened
            });
        }

        public string ConsultFate() => ConsultFate(null);

        public string ConsultFate(string question)
        {
            EndConsult(); // a new question replaces the one that is still waiting
            int serial = _consultSerial;
            string text = (question ?? string.Empty).Trim();
            if (text.Length > 500)
                return ResolveConsult("Please keep your question under 500 characters.");
            // The watch, the lantern and the clock are told by the rules alone. A model that added to it could say that something was
            // paid, handed over or lit which was not.
            if ((HearOfTheWatch(text, null) ?? HearOfWaiting(text) ?? HearOfTravel(text)) is { } told) return ResolveConsult(told);
            if (TryPlayerAction(text, default, out string result))
                return ResolveConsult(result);

            var known = KnownSituation();
            if (known.IsCertain(text)) return ResolveConsult(known.Answer(text));
            string facts = known.ToString();
            bool propose = text.StartsWith("I ", StringComparison.OrdinalIgnoreCase)
                && !text.Contains("?") && text.IndexOf(" not ", StringComparison.OrdinalIgnoreCase) < 0;
            _consultFallback = propose ? ClarifyAction : known.Answer(text);
            var router = ForgeLocator.LlmRouter;
            if (router == null) return ResolveConsult(_consultFallback, NoteOn(null, null, false, null));

            var tool = new ToolDescriptor(new ToolId("consult_fate"), ToolSurfaceKind.Dm,
                new[] { new ToolParameter("query", "string", true) }, "string", ToolSideEffect.Read);
            string instruction = propose
                ? "Suggest the closest supported action. Answer with ONLY one of Recruit, Distraction, FirstAid, Bluff, Sneak, None. Never execute an action."
                : "Answer the player's question in two short sentences using only the known facts below. " +
                  "If unknown, say so. Do not invent names, secrets, events, rolls or decisions. " +
                  "You narrate. Only the game resolves actions. To recruit, approach someone, talk to them, ask them to travel with you.";
            var request = new LlmRequest("consult_fate", "dm", new[] { tool }, 96, (ulong)_tick,
                $"You are the Dungeon Master of this adventure. {SceneWords()} {instruction}\nKnown facts:\n{facts}",
                new[] { text.Length == 0 ? "What is happening?" : text.Replace("<|", "").Replace("|>", "") });
            _isFateThinking = true;
            _fateWaitTicks = 0;
            _ = ConsultFateAsync(router, request, serial, known, text, propose);
            return "The DM considers your words…";
        }

        /// <summary>The player asked something else or left the table. A late answer is no longer wanted.</summary>
        public void EndConsult()
        {
            _consultSerial++;
            _isFateThinking = false;
            _fateReady = false;
            _pendingFateFollowups = null;
        }

        private const string ClarifyAction =
            "What do you want to achieve? You can travel, rest or wait, tend wounds, recruit a companion, pay for a distraction, bluff or sneak past the watch. " +
            "You can also open, knock at, pick or force a door, look into a chest, take or put down a thing, sit, sleep, drink at the well and pet an animal.";

        // Never add a secret, an unseen trap or another person's private thought here: the DM repeats this list.
        private DmKnowledge KnownSituation()
        {
            var known = new DmKnowledge();
            var next = ReadQuestGuidance();
            if (next.HasTarget)
                known.Add("next|go|where|should i|to do|what now|quest|goal|task|know so far|map", next.Line.TrimEnd('.') + "." +
                    (next.DistanceTiles > 0 && next.Unit == "m" ? $" {next.TargetName} is {next.DistanceTiles} metres {next.Direction}." : ""), certain: true);
            string story = _world.LastNarrative ?? string.Empty;
            int end = story.Length <= 420 ? story.Length : story.LastIndexOf('.', 420) + 1;
            known.Add("happen(?:ed|s|ing)?|last|story|know|far|situation|recap", story.Substring(0, end > 0 ? end : 420));
            if (_world.IsShortAdventure)
                known.Add("missing|lost|caravan|kin|friend|captives?|find", _world.MainQuest.ReturnedHome
                    ? $"Your {MissingKin} {LostName} is home again."
                    : $"{LostName}, your {MissingKin}, went below with the last caravan. {Missing.Others} are missing too.");
            if (!_world.IsShortAdventure && _world.MainQuest.Act == 3)
                known.Add("wardens?|copper|embers?|seal|line|without (?:a )?(?:fight|blood)|other way|peace", EmberCrpg.Simulation.Quest.LastWatch.WhatIsKnown(_world, FinalDelveName()));
            if (_world.MainQuest.OfferedPact && !_world.MainQuest.KeptPact)
                known.Add("nights?|watch|oath|lantern|owe", $"You gave your word to keep one night of watch for every life that comes back. Say their names at the sealed door of {FinalDelveName()}.");
            if (EmberCrpg.Simulation.Quest.NightWatch.IsOwed(_world)) known.Add("nights?|watch|oath|owe|debt|guard", WatchInWords());
            if (Homecoming.LanternWaits(_world) || LanternRules.Carried(_world) != null) known.Add("lantern|lamp|light|dark", LanternInWords());
            if (TryGetPlayer(out var player))
            {
                var near = PeopleNear(PlayerCombatPosition(player), 12).Take(5).Select(a => a.Name).ToList();
                known.Add("near(?:by)?|close|around|here|people|see", near.Count == 0
                    ? "Nobody is close by." : "Close by: " + string.Join(", ", near) + ".");
                var party = _world.CompanionIds.Select(id => _world.Actors.TryGet(id, out var friend) ? friend.Name : null)
                    .Where(name => name != null).ToList();
                known.Add("companions?|party|company|recruit|join|persuade|convince|travel", (party.Count == 0
                    ? "You travel alone." : "You travel with " + string.Join(" and ", party) + ".")
                    + " To win someone over, walk up to them, talk, and ask them to join you. "
                    + PlayerActionRules.Stakes(_world, PlayerAttempt.Recruit));
                known.Add("watch|guards?|pass|passage|sneak|bluff|gate|crossing", _world.MainQuest.WatchPassages.Contains(CurrentSettlementKey)
                    ? "The watch here lets you pass."
                    : "You can bluff a guard, sneak past, or pay someone near the watch 5 gold for a distraction. " + PlayerActionRules.Stakes(_world, PlayerAttempt.Bluff));
                known.Add("health|hurt|wounds?|heal|bandage|rest", $"Your health is {player.Vitals.Health.Current} of {player.Vitals.Health.Max}.");
            }
            known.Add("gold|money|coins?|pay|afford", $"You have {_world.PlayerGold} gold.");
            known.Add("wanted|bounty|crimes?|fine|law", _world.PlayerBountyGold > 0
                ? $"The watch wants you. Your bounty is {_world.PlayerBountyGold} gold." : "The watch has nothing against you.");
            string place = ResolveStartingSettlementName();
            known.Add("time|hour|day|late|when", $"It is {_world.Time.Hour:00}:{_world.Time.Minute:00}" +
                (string.IsNullOrEmpty(place) ? "." : $" in {place}."));
            known.Add("my past|history|childhood|who am I|remember", _world.PlayerProfile?.PersonalHistory);
            return known;
        }

        /// <summary>The scene the DM screen opens on, with questions that cost nothing and attempts that fit it.</summary>
        public (string Scene, List<string> Questions, List<string> Attempts) ReadTable()
        {
            var questions = new List<string> { "What should I do now?", "What do I know so far?" };
            var attempts = new List<string>();
            if (!TryGetPlayer(out var player)) return (string.Empty, questions, attempts);
            var body = PlayerCombatPosition(player);
            var near = PeopleNear(body, CompanionService.RecruitReachCells).ToList();
            var guard = near.FirstOrDefault(a => a.Role == ActorRole.Guard);
            var civilian = near.FirstOrDefault(a => a.Role != ActorRole.Guard);
            bool passage = _world.MainQuest.WatchPassages.Contains(CurrentSettlementKey) || !_world.Actors.Records.Any(a => a.Role == ActorRole.Guard && IsPersonHere(a)); // no watch, no question
            if (near.Count > 0) questions.Add("Who is close by?");
            if (!passage) questions.Add("How can I get past the watch?");
            if (near.Count > 0 && _world.CompanionIds.Count < CompanionService.MaxCompanions)
            {
                questions.Add("Can I recruit a companion?");
                var stranger = near.FirstOrDefault(a => !CompanionService.IsCompanion(_world, a.Id));
                if (stranger != null) attempts.Add(PlayerActionRules.Example(PlayerAttempt.Recruit, stranger.Name));
            }
            if (guard != null && !passage)
            {
                if (civilian != null) attempts.Add(PlayerActionRules.Example(PlayerAttempt.Distraction, civilian.Name));
                attempts.Add(PlayerActionRules.Example(PlayerAttempt.Bluff, guard.Name));
                attempts.Add(PlayerActionRules.Example(PlayerAttempt.Sneak));
            }
            if (player.Vitals.Health.Current < player.Vitals.Health.Max) attempts.Add(PlayerActionRules.Example(PlayerAttempt.FirstAid));
            string place = ResolveStartingSettlementName();
            return ($"{_world.Time.Hour:00}:{_world.Time.Minute:00}" + (string.IsNullOrEmpty(place) ? "" : ", " + place) + ". "
                + (near.Count == 0 ? "Nobody is within reach." : "Within reach: " + string.Join(", ", near.Take(4).Select(a => a.Name)) + "."),
                questions, attempts);
        }

        private IEnumerable<ActorRecord> PeopleNear(GridPosition body, int cells)
            => _world.Actors.Records.Where(a => a.Position.ChebyshevDistanceTo(body) <= cells && IsPersonHere(a))
                .OrderBy(a => a.Position.ChebyshevDistanceTo(body)).ThenBy(a => a.Id.Value);

        /// <summary>Why the Dungeon Master's last answer is the game's own, or null when it is the model's or a rule's.</summary>
        public string FateNote { get; private set; }

        private string ResolveConsult(string line, string note = null)
        {
            _pendingFate = line;
            FateNote = note;
            _isFateThinking = false;
            _fateReady = true;
            LogCombat(line);
            return line;
        }

        public List<string> ConsumePendingFateFollowups()
        {
            var followups = _pendingFateFollowups;
            _pendingFateFollowups = null;
            return followups;
        }

        public string TryConsumeResolvedFate()
        {
            if (!_fateReady) return null;
            _fateReady = false;
            return _pendingFate;
        }

        // Words about the game and not about the world in it.
        private static readonly System.Text.RegularExpressions.Regex GameWords = new System.Text.RegularExpressions.Regex(
            @"\b(?:(?:ancient|greek|norse) mythology|(?:high|low|dark|grim)[ -]fantasy|fantasy (?:world|setting|realm)|steampunk|role[- ]?playing|video ?game|prompt|genre)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        private static string CleanNarration(LlmResponse response)
        {
            var text = EmberCrpg.Simulation.AiDm.SpokenLineGuard.Finished(SplitFollowups(SanitizeNpcLine(response?.Text)).Body);
            if (text.Length > 400 || text.Contains("<") || text.Contains("npc_said") || GameWords.IsMatch(text)
                || text.IndexOf("d100", StringComparison.OrdinalIgnoreCase) >= 0 || text.Contains("/100)"))
                return string.Empty;
            return text.Trim();
        }

        private async Task ConsultFateAsync(ILlmRouter router, LlmRequest request, int serial, DmKnowledge known,
            string question, bool propose)
        {
            var actors = _world.Actors;
            var response = await Task.Run(() => TextTurns.Run(TextTurn.Player,
                () => serial == Volatile.Read(ref _consultSerial),
                () => CompleteLlmOrEmpty(router, request, () => serial == Volatile.Read(ref _consultSerial))));
            _mainThreadApply.Enqueue(() =>
            {
                if (serial != _consultSerial) return;
                if (_world.Actors != actors) { ResolveConsult(KnownSituation().Answer(question)); return; }
                var text = CleanNarration(response);
                if (propose)
                {
                    // A proposal is a suggestion chip. Only a new, explicit player command
                    // can perform a check. The target, resources and range are validated then.
                    bool offered = Enum.TryParse(text.TrimEnd('.'), true, out PlayerAttempt action)
                        && PlayerActionRules.Example(action) != null;
                    ResolveConsult(offered ? OfferAction(action, null) : ClarifyAction,
                        NoteOn(router, response, text.Length > 0, "its answer could not be used"));
                }
                else
                {
                    bool holds = text.Length > 0 && known.Supports(text, question);
                    ResolveConsult(holds ? text : _consultFallback, NoteOn(router, response, holds, "its answer did not match what you know"));
                }
                if (response == null || response.ProposedToolCalls.Count == 0) return;

                // Preserve the governed tool boundary, exposing only player knowledge.
                var validator = new ToolCallValidator();
                var registry = new ToolRegistry();
                registry.Register(request.AvailableTools[0]);
                var tools = new ToolCallRouter(validator);
                tools.RegisterHandler(ToolSurfaceKind.Dm, new ToolId("consult_fate"), _ => ToolCallResult.AcceptedWith(known.ToString()));
                var tracer = new ToolCallTracer();
                var proposals = new LlmProposalValidator(validator).Validate(response, registry);
                foreach (var accepted in proposals.Accepted)
                    tools.Invoke(accepted, registry, _world.Time, default, _world.Events, tracer);
                foreach (var record in tracer.Entries) _world.ToolCallTrace.Add(record);
            });
        }

        // Shared by the DM field and free text spoken to an NPC. Never pass a model response here.
        private bool TryPlayerAction(string text, ActorId target, out string result)
        {
            result = null;
            var action = PlayerActionRules.Parse(text);
            if (action == PlayerAttempt.None) return TryDeedInWords(text, out result);
            if (!TryGetPlayer(out var player)) return false;
            if (PlayerActionRules.IsCompound(text))
            {
                result = "One step at a time. " + OfferAction(action, null);
                return true;
            }
            var body = PlayerCombatPosition(player);
            var nearby = PeopleNear(body, CompanionService.RecruitReachCells).ToList();

            ActorRecord subject = null;
            int reach = CompanionService.RecruitReachCells;
            if (action == PlayerAttempt.FirstAid && PlayerActionRules.TreatSelf(text))
                subject = player;
            else
            {
                bool watch = action == PlayerAttempt.Bluff || action == PlayerAttempt.Sneak;
                bool Fits(ActorRecord a) => action == PlayerAttempt.Recruit || action == PlayerAttempt.FirstAid
                    || (a.Role == ActorRole.Guard) == watch;
                var candidates = nearby.Where(Fits).ToList();
                // A name decides. Someone who is named but not close enough is told so, never swapped for a stranger.
                var named = _world.Actors.Records.Where(a => IsPersonHere(a) && Mentions(text, a.Name)).ToList();
                if (_world.Actors.TryGet(target, out var speaker) && IsPersonHere(speaker) && Fits(speaker))
                {
                    if (named.Count > 0 && !named.Contains(speaker))
                    {
                        result = $"You are talking to {speaker.Name}. Turn to {named[0].Name} to try that.";
                        return true;
                    }
                    subject = speaker;
                    body = InPersonPlayerPosition(speaker);
                    reach = InPersonReachCells(speaker);
                }
                else
                {
                    if (named.Count == 0)
                        named = candidates.Where(a => Mentions(text, ResolveNpcForActor(a)?.Role.ToString())).ToList(); // "the innkeeper"
                    if (named.Count == 1) subject = named[0];
                    else if (action == PlayerAttempt.Sneak) subject = candidates.FirstOrDefault(); // the watch, not one guard
                    else if (named.Count > 1) candidates = named;
                    else if (candidates.Count == 1 && (watch
                        || text.IndexOf("someone nearby", StringComparison.OrdinalIgnoreCase) >= 0
                        || text.Equals(PlayerActionRules.Example(action), StringComparison.OrdinalIgnoreCase)))
                        subject = candidates[0];
                }
                if (subject == null)
                {
                    result = candidates.Count == 0 ? (watch ? "Move closer to a guard." : "Approach someone and talk to them to try this.")
                        : candidates.Count == 1 ? $"Do you mean {candidates[0].Name}? " + OfferAction(action, candidates[0].Name)
                        : "Who do you mean? Close by: " + string.Join(", ", candidates.Take(4).Select(a => a.Name)) + ".";
                    return true;
                }
            }
            bool passed = HasWatchPassage;
            result = PlayerActionRules.Resolve(_world, action, subject, body,
                nearby.Any(a => a.Role == ActorRole.Guard), PlayerActionRules.PaysExactCost(text), reach, CurrentSettlementKey);
            if (!passed && HasWatchPassage && _world.IsShortAdventure && _world.MainQuest.Act <= 3 && !_world.MainQuest.OfferedPact)
                result += " On the old watch roll you read that a night of watch can buy a prisoner free. The sage would know the oath.";
            LogCombat(result);
            return true;
        }

        /// <summary>Living, friendly and really here: a resident of this place, or someone who travels with you.</summary>
        private bool IsPersonHere(ActorRecord actor)
        {
            return actor != null && actor.IsAlive && actor.Role != ActorRole.Enemy && actor.Role != ActorRole.Player && IsInThisPlace(actor);
        }

        // "Sage Nera" is also called Nera.
        private static bool Mentions(string text, string name)
        {
            foreach (var word in (name ?? string.Empty).Split(' '))
                if (word.Length > 2 && System.Text.RegularExpressions.Regex.IsMatch(text,
                        @"\b" + System.Text.RegularExpressions.Regex.Escape(word) + @"\b",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase)) return true;
            return false;
        }

        // The sentence that would do it, its price and its odds. Nothing happens until the player says it.
        private string OfferAction(PlayerAttempt action, string name)
        {
            string example = PlayerActionRules.Example(action, name);
            _pendingFateFollowups = new List<string> { example };
            return $"You could try “{example}”. {PlayerActionRules.Stakes(_world, action)}";
        }
    }
}
