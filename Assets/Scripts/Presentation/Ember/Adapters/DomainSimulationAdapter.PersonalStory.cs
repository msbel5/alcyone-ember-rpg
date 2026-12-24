using System.Collections.Generic;
using System.Threading.Tasks;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>The story of the missing as the player meets it. Who they are, what is true and what the return
    /// changes is decided in MissingStory and Homecoming.</summary>
    public sealed partial class DomainSimulationAdapter
    {
        private const string WitnessTopic = "Who went missing with the last caravan?";
        private const string SageTopic = "Will you read this copper inscription?";
        private const string PactTopic = "I will take the night watch. Teach me the oath.";
        private const string HomeTopic = "How are the people we brought back?";
        private const string WatchTopic = "I am here for my night watch.";
        internal const string NightWatchScreen = "night_watch";

        internal void SetAdventureMode(bool compact) => _world.IsShortAdventure = compact;

        private MissingStory Missing => new MissingStory(_world);
        private string LostName => Missing.Lost;
        private string MissingKin => Missing.Kin;
        private bool AtHome => CurrentSettlementOrStart.Equals(StartingSettlement);
        private bool HasWatchPassage => _world.MainQuest.WatchPassages.Contains(StartingSettlement.Value);

        // The words are said to a shut door. Once the key has turned there is only the Warden left to face.
        private bool SealBroken => DelveSiteRules.Read(_world, _world.MainQuest.FinalDelveId).DoorOpen;
        private bool OathIsOpen => _world.MainQuest.Act == 3 && !_world.MainQuest.OfferedPact && !SealBroken
            && (_world.MainQuest.HeardWitness || HasWatchPassage);

        private NpcSeedRecord StoryContact(NpcRole role) => MissingStory.Living(_world, StartingSettlement, role);

        private bool TravelsWithYou(NpcSeedRecord npc) => npc != null
            && CompanionService.IsCompanion(_world, ActorIdOf(npc.Id));

        private string HomeName => _world.Overland != null &&
            _world.Overland.TryGetSettlement(StartingSettlement, out var home) ? home.Name : "town";

        /// <summary>The way the story ended. Null while it goes on.</summary>
        public EmberCrpg.Domain.Forge.AssetGenerationRequest EndingPicture =>
            EmberCrpg.Simulation.Forge.StoryPictures.Ending(_world, LandOf(StartingSettlement) ?? EmberCrpg.Domain.Overland.BiomeKind.Plains);

        // The land around a town. Null when the map does not know it.
        private EmberCrpg.Domain.Overland.BiomeKind? LandOf(EmberCrpg.Domain.Worldgen.SettlementId town)
            => _world.Overland != null && _world.Overland.TryGetSettlement(town, out var place)
                && _world.Overland.TryGetTile(place.TilePosition.X, place.TilePosition.Y, out var tile) ? tile.Biome : null;

        public void BeginPersonalStory()
        {
            RuntimeMainQuestMirror.FinaleRequested = false;
            if (!_world.IsShortAdventure) { NarrateStory(OpeningHook); return; }
            var story = Missing;
            var witness = StoryContact(story.WitnessRole);
            var sage = StoryContact(NpcRole.Sage);
            if (witness != null && TryGetPlayer(out var player))
                MissingStory.Remember(_world, ActorIdOf(witness.Id), story.Debt(player.Name));
            string past = _world.PlayerProfile?.PersonalHistory;
            OpeningHook = (string.IsNullOrWhiteSpace(past) ? string.Empty : past + "\n\n") +
                $"Three bowls of stew sit cold at the inn in {HomeName}. Your {story.Kin}, {story.Lost}, " +
                $"was supposed to be back by dusk. {story.Others} are missing too.\n\n" +
                $"Ask {witness?.Name ?? "at the inn"} about the caravan. " +
                $"If you find writing in the old tunnels, bring it to {sage?.Name ?? "the town sage"}.";
            NarrateStory(OpeningHook);
            AskForReason();
        }

        // The one detail a model may add to this story. It arrives before anybody has told it, or never.
        private void AskForReason()
        {
            var router = ForgeLocator.LlmRouter;
            if (router == null || !EmberCrpg.Domain.Configuration.EmberRuntimeOptionsProvider.Current.WorldHost.ShowAtmosphere) return;
            var ground = Missing.ReasonGround(HomeName, FinalDelveName());
            _ = FinishReasonAsync(router, new LlmRequest("dm_narration", "story", null, 60, (ulong)_tick + 1UL,
                $"You are the Dungeon Master of a {StyleDescriptor()} world. In one short sentence, say what had gone wrong in the old halls " +
                "so that people had to be sent. Do not say what became of them. No names, numbers, dialogue, doors, keys or promises.",
                new[] { ground.ToString() }), _world.MainQuest, ground);
        }

        // A loaded game brings its own quest object, so a late answer never reaches it.
        private async Task FinishReasonAsync(ILlmRouter router, LlmRequest request, MainQuestState quest, DmKnowledge ground)
        {
            var response = await Task.Run(() => TextTurns.Run(TextTurn.Atmosphere, () => string.IsNullOrEmpty(quest.Reason),
                () => CompleteLlmOrEmpty(router, request, () => string.IsNullOrEmpty(quest.Reason) && !TextTurns.PlayerWaits)));
            _mainThreadApply.Enqueue(() => MissingStory.TryWordReason(quest, ground, CleanNarration(response)));
        }

        // Only those who stood there keep it.
        private void RememberWithParty(string words)
        {
            foreach (var friend in _world.CompanionIds) MissingStory.Remember(_world, friend, words, shared: true);
        }

        // Resolve by the actor actually under the crosshair. An unrelated conversation
        // cannot advance the quest by submitting a stale button id.
        private NpcSeedRecord StorySpeaker() => _conversation == null ? null : SeedOf(_conversation.ActorId);

        /// <summary>What this person says first because of the story, or null on any other day.</summary>
        private string StoryGreeting()
        {
            var speaker = StorySpeaker();
            if (!_world.IsShortAdventure || speaker == null || !speaker.Home.Equals(StartingSettlement)) return null;
            var quest = _world.MainQuest;
            if (!quest.HeardWitness && !_knownBeforeVisit && TryGetPlayer(out var player)
                && _world.NpcMemory.TryGet(ActorIdOf(speaker.Id), out var past))
            {
                string debt = Missing.Debt(player.Name);
                foreach (var known in past.Events)
                    if (known.SubjectId == debt) return Missing.Welcome(player.Name);
            }
            if (quest.NightsOwed < 1 || !Homecoming.IsWatchHour(_world.Time)) return null;
            if (speaker.Role == NpcRole.Guard) return "There you are. The lantern is trimmed. Are you taking the watch?";
            return ActorIdOf(speaker.Id).Equals(Homecoming.BodyOf(StartingSettlement, 0))
                ? "I keep a light in the window while you have the watch." : null;
        }

        private void AppendStoryTopics(List<string> topics)
        {
            var quest = _world?.MainQuest;
            var speaker = StorySpeaker();
            if (quest == null || speaker == null) return;
            if (!_world.IsShortAdventure)
            {
                if (quest.Act == 2 && (speaker.Role == NpcRole.Sage
                    || (speaker.Role == NpcRole.Scholar && speaker.Equals(InscriptionReader())))) topics.Insert(0, SageTopic);
                return;
            }
            // Someone from home who travels with you can answer on the road as well.
            if (!speaker.Home.Equals(StartingSettlement) || (!AtHome && !TravelsWithYou(speaker))) return;
            if (quest.ReturnedHome)
            {
                topics.Insert(0, HomeTopic);
                if (quest.NightsOwed > 0 && AtHome && Homecoming.IsWatchHour(_world.Time)
                    && (speaker.Role == NpcRole.Guard || StoryContact(NpcRole.Guard) == null)) topics.Insert(0, WatchTopic);
                return;
            }
            bool reads = speaker.Role == NpcRole.Sage || StoryContact(NpcRole.Sage) == null;
            if (quest.Act == 2 && reads) topics.Insert(0, SageTopic);
            // The seal tells a part of it too, but only this person knows the rest.
            if (quest.Act <= 3 && speaker.Role == Missing.WitnessRole && (!quest.HeardWitness
                || !_world.NpcMemory.GetOrCreate(_conversation.ActorId).HasDialogueSeen(WitnessTopic))) topics.Insert(0, WitnessTopic);
            if (OathIsOpen && reads) topics.Insert(0, PactTopic);
        }

        private bool TryHandleStoryTopic(string topic)
        {
            if (topic != WitnessTopic && topic != SageTopic && topic != PactTopic && topic != HomeTopic && topic != WatchTopic)
                return false;
            var available = new List<string>();
            AppendStoryTopics(available);
            if (!available.Contains(topic)) { _currentDialogLine = "That moment has passed."; return true; }
            var quest = _world.MainQuest;
            var speaker = StorySpeaker();
            var story = Missing;
            string traveller = TryGetPlayer(out var player) ? player.Name : "the traveller", shared;
            switch (topic)
            {
                case HomeTopic:
                    _currentDialogLine = AboutTheReturn(speaker);
                    return true;
                case WatchTopic:
                    BrokenOffBecause = _currentDialogLine = "You take the lantern and walk the wall.";
                    ScreenRequestSignal.Request(NightWatchScreen);
                    return true;
                case WitnessTopic:
                    quest.HeardWitness = true;
                    _world.NpcMemory.GetOrCreate(_conversation.ActorId).MarkDialogueSeen(WitnessTopic);
                    _currentDialogLine = story.Account(FinalDelveName());
                    shared = $"You told {traveller} what you know about {story.Lost} and the caravan.";
                    break;
                case SageTopic:
                    quest.TryConsultSage(out var reading);
                    _currentDialogLine = !_world.IsShortAdventure ? reading :
                        $"{story.Lost}, {story.First.Name}, {story.Second.Name}. Three names, cut by three hands. {story.Clue()} " +
                        $"The Warden of {FinalDelveName()} holds them. Take the key and bring it down. " +
                        (quest.HeardWitness || HasWatchPassage ? "Or ask me for the oath, and keep the watch in their place."
                            : StoryContact(story.WitnessRole) != null ? $"Ask the {story.WitnessTitle} about the caravan first. There may be a way without blood."
                            : "Look closely at the seal. There may be a way without blood.");
                    shared = $"You read the copper inscription for {traveller}.";
                    break;
                default:
                    quest.TryOfferPact(HasWatchPassage);
                    LayTheWardenToRest();
                    _currentDialogLine = "Say their names at the sealed door. You owe the town a night of watch for every life returned. No key or blade is needed.";
                    shared = $"You taught {traveller} the oath of the night watch.";
                    break;
            }
            MissingStory.Remember(_world, _conversation.ActorId, shared);
            NarrateStory(speaker.Name + " told you: " + _currentDialogLine);
            return true;
        }

        // The oath leaves nobody to fight behind the seal, not even a Warden the player has already woken.
        private void LayTheWardenToRest()
        {
            var id = new NpcId(HaunterNpcIdBase + _world.MainQuest.FinalDelveId * 16UL + WardenSlot);
            if (_worldEncounterId.Equals(ActorIdOf(id))) EndEncounter();
            _world.Actors.Remove(ActorIdOf(id));
            _world.NpcSeeds.RemoveAll(seed => seed != null && seed.Id.Equals(id));
        }

        // Everybody knows that they are home. How it was done is told only by those who were part of it.
        private string AboutTheReturn(NpcSeedRecord speaker)
        {
            var quest = _world.MainQuest;
            var story = Missing;
            var id = ActorIdOf(speaker.Id);
            if (id.Equals(Homecoming.BodyOf(StartingSettlement, 0)))
                return !quest.KeptPact ? "When it is quiet I still hear the bells. Then I remember that you silenced them."
                    : quest.NightsOwed > 0 ? "I trimmed a lantern for you. The watch begins at dusk. Come back from it, will you?"
                    : "You kept every night of it. I sleep now, and nothing below calls for me.";
            for (int slot = 1; slot < 3; slot++)
                if (id.Equals(Homecoming.BodyOf(StartingSettlement, slot)))
                    return $"I was a {(slot == 1 ? story.First : story.Second).Trade} before I went below. I am one again, because you "
                        + (quest.KeptPact ? "gave your word at that door." : "opened that door.");
            if (speaker.Role == story.WitnessRole)
                return speaker.Role == NpcRole.Guard ? $"I struck {story.Lost} off the list of the missing myself. I did not think I would."
                    : "Three bowls, and all of them empty this time.";
            if (speaker.Role == NpcRole.Sage)
                return quest.KeptPact ? "I have taught those words before. You are the first who came back to tell me how they sound."
                    : "I laid the copper with the rest of the search. That page is closed.";
            return $"{story.Lost} and the others are home. We had stopped setting their places.";
        }

        public void FinishHomecoming()
        {
            if (!Homecoming.TryReturn(_world, CurrentSettlementOrStart, StartingSettlement)) return;
            NarrateStory(Homecoming.Closing(_world, StartingSettlement, HomeName, FinalDelveName()), closing: true);
            RuntimeMainQuestMirror.FinaleRequested = true;
        }

        /// <summary>Dawn after a night on the wall. Returns what there is to say about it.</summary>
        public string FinishNightWatch()
        {
            var quest = _world.MainQuest;
            if (!quest.TryKeepWatch()) return "Day breaks.";
            var guard = StoryContact(NpcRole.Guard);
            if (guard != null) MissingStory.Remember(_world, ActorIdOf(guard.Id), "you took the lantern so that I could sleep", shared: true);
            string line = quest.NightsOwed > 0
                ? $"You kept the watch until dawn. The bells below stayed quiet. Nights left: {quest.NightsOwed}."
                : "You kept the last night of your oath. The bells below stayed quiet, and the town owes you a morning.";
            NarrateStory(line);
            return line;
        }

        private QuestGuidanceRow PersonalStoryGuidance()
        {
            const string title = "The Missing";
            var q = _world.MainQuest;
            var story = Missing;
            string map = Inputs.EmberKeys.Name("worldmap");
            QuestGuidanceRow Ask(NpcSeedRecord npc, string line)
                => npc != null && (AtHome || TravelsWithYou(npc)) && _world.Actors.TryGet(ActorIdOf(npc.Id), out var actor)
                    ? new QuestGuidanceRow(true, title, line, actor.Name, DistanceFromPlayer(actor), DirectionFromPlayer(actor), "m")
                    : QuestGuidanceRow.None;
            NpcSeedRecord AnyNeighbour() => _world.NpcSeeds.Find(npc => npc != null && npc.Home.Equals(StartingSettlement)
                && _world.Actors.TryGet(ActorIdOf(npc.Id), out var body) && body.IsAlive);

            if (q.ReturnedHome && q.NightsOwed < 1) return QuestGuidanceRow.None;
            var ask = q.ReturnedHome ? Ask(StoryContact(NpcRole.Guard) ?? AnyNeighbour(),
                    $"Nights of watch you owe: {q.NightsOwed}. Take the lantern after {Homecoming.DuskHour}:00.")
                : q.Act == 2 ? Ask(StoryContact(NpcRole.Sage), "Ask the sage to read the copper roll.")
                : q.Act == 1 && !q.HeardWitness ? Ask(StoryContact(story.WitnessRole), $"Ask about {story.Lost} and the caravan.")
                : QuestGuidanceRow.None;
            if (!ask.HasTarget && q.Act == 2 && StoryContact(NpcRole.Sage) == null)
                ask = Ask(AnyNeighbour(), "The sage is gone. Ask a neighbour to read the copper roll.");
            if (ask.HasTarget) return ask;
            if (q.Act == 2 || q.Act == 4)
                return new QuestGuidanceRow(true, title, $"Return to {HomeName}. Open the map with {map}.", HomeName, 1, "home", " tile");
            string hint = q.Act == 1 ? "Open the chest in the first room."
                : q.OfferedPact ? "Keep your oath at the sealed door."
                : SealBroken ? "The seal is open. Face the Warden."
                : OathIsOpen ? "Find the key and face the Warden, or ask the sage for the oath."
                : "Find the key and face the Warden.";
            var delve = NearestDungeonRow();
            return new QuestGuidanceRow(true, title, CurrentSettlementKey == q.FinalDelveId ? hint
                    : $"Travel to {FinalDelveName()} with the map ({map}). {hint}",
                delve.TargetName, delve.DistanceTiles, delve.Direction, delve.Unit);
        }

        /// <summary>Who can read the inscription in the large world: the nearest sage alive, or a scholar when no
        /// sage is left. The capital does not always have one.</summary>
        private NpcSeedRecord InscriptionReader()
        {
            NpcSeedRecord best = null;
            int nearest = int.MaxValue;
            TryGetSettlementTile(CurrentSettlementOrStart, out int x, out int y);
            foreach (var npc in _world.NpcSeeds)
            {
                if (npc == null || (npc.Role != NpcRole.Sage && npc.Role != NpcRole.Scholar)
                    || !_world.Actors.TryGet(ActorIdOf(npc.Id), out var body) || !body.IsAlive
                    || !TryGetSettlementTile(npc.Home, out int hx, out int hy)) continue;
                int far = new GridPosition(hx, hy).ChebyshevDistanceTo(new GridPosition(x, y)) + (npc.Role == NpcRole.Sage ? 0 : 1000);
                if (far >= nearest) continue;
                nearest = far;
                best = npc;
            }
            return best;
        }
    }
}
