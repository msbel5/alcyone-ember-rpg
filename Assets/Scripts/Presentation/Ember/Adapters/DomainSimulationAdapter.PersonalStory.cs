using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>The story of the missing as the player meets it. Who they are, what is true and what the return
    /// changes is decided in MissingStory and Homecoming.</summary>
    public sealed partial class DomainSimulationAdapter
    {
        private const string CaravanTopic = NpcTopicCatalog.Caravan, ReaderTopic = "copper_reader", CopperTopic = "copper", HomeTopic = "homecoming",
            LineTopic = "copper_line", EndTopic = "warden_end", WatchTopic = "night_watch", OathTopic = "oath", LearnTopic = "oath_learn", SwearTopic = "oath_swear", RefuseTopic = "oath_refuse";
        private bool _oathOffered; // its price was named in this very talk and nothing else was said since
        internal const string NightWatchScreen = "night_watch";

        internal void SetAdventureMode(bool compact) => _world.IsShortAdventure = compact;

        private MissingStory Missing => new MissingStory(_world);
        private string LostName => Missing.Lost;
        private string MissingKin => Missing.Kin;
        private bool AtHome => CurrentSettlementOrStart.Equals(StartingSettlement);
        private bool HasWatchPassage => _world.MainQuest.WatchPassages.Contains(StartingSettlement.Value);

        // The words are said to a shut door. Once the key has turned there is only the Warden left to face.
        private bool SealBroken => DelveSiteRules.Read(_world, _world.MainQuest.FinalDelveId).DoorOpen;
        private bool OathIsOpen => _world.IsShortAdventure && _world.MainQuest.Act == 3 && !_world.MainQuest.OfferedPact && !SealBroken && OathIsKnown;
        // The watch roll tells of it, and so does the seal or the copper once the witness has spoken.
        private bool OathIsKnown => HasWatchPassage || (_world.MainQuest.HeardWitness && _world.MainQuest.Act >= 3);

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
                $"You are the Dungeon Master of this adventure. {SceneWords()} In one short sentence, say what had gone wrong in the old halls " +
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
            return AtHome && Speaker != null ? GreetingOfTheWatch(Speaker) : null;
        }

        // Someone from home who travels with you can answer on the road as well.
        private bool TellsTheStory(NpcSeedRecord speaker) => speaker != null && speaker.Home.Equals(StartingSettlement) && (AtHome || TravelsWithYou(speaker));

        private bool ReadsCopper(NpcSeedRecord speaker) => TellsTheStory(speaker) && (speaker.Role == NpcRole.Sage || StoryContact(NpcRole.Sage) == null);

        private void AddStoryTopics(List<AskAboutTopic> topics)
        {
            var quest = _world.MainQuest;
            var speaker = StorySpeaker();
            if (quest == null || speaker == null) return;
            const string read = "Will you read this copper inscription?", unread = "It waits to be read.";
            if (!_world.IsShortAdventure)
            {
                if (!InscriptionReaders.IsLearned(speaker.Role) && !speaker.Equals(InscriptionReader())) return;
                if (quest.Act == 2) topics.Add(new AskAboutTopic(CopperTopic, read, unread, TopicKind.Deed));
                if (quest.Act == 3) topics.Add(new AskAboutTopic(CopperTopic, "What did the copper say about the ember?", WhatTheCopperSays(), TopicKind.Fact));
                if (quest.Act == 3) topics.Add(new AskAboutTopic(LineTopic, "What did the scratched line on the copper say?", quest.HeardWitness ? LastWatch.Line : LastWatch.Missing, quest.HeardWitness ? TopicKind.Fact : TopicKind.Deed));
                if (quest.Act == 4 && !LastWatch.Knows(_world, speaker)) topics.Add(new AskAboutTopic(EndTopic, quest.KeptPact ? "The Warden has its rest." : "The Warden is dead.", LastWatch.Answer(quest), TopicKind.Deed));
                return;
            }
            if (!TellsTheStory(speaker)) return;
            if (quest.ReturnedHome)
            {
                AddWatchTopics(topics);
                topics.Add(new AskAboutTopic(HomeTopic, "How are the people we brought back?", AboutTheReturn(speaker), TopicKind.Fact));
                return;
            }
            bool reads = ReadsCopper(speaker);
            if (reads && OathIsOpen) topics.Add(new AskAboutTopic(LearnTopic, "I will take the night watch. Teach me the oath.", OathTerms(), TopicKind.Deed));
            if (reads && (OathIsOpen || quest.OfferedPact)) topics.Add(new AskAboutTopic(OathTopic, "What does the oath ask of me?", OathTerms(), TopicKind.Fact));
            if (speaker.Role == Missing.WitnessRole && quest.Act <= 3)
            {
                // Its reason is fixed when it is told, so nothing is worded before.
                var caravan = new AskAboutTopic(CaravanTopic, "Who went missing with the last caravan?",
                    string.IsNullOrEmpty(quest.Reason) ? "They have not told you yet." : Missing.Account(FinalDelveName()), TopicKind.Fact);
                topics.Add(caravan);
                var sage = quest.Act <= 2 && Asked(caravan) ? StoryContact(NpcRole.Sage) : null;
                if (sage != null) topics.Add(new AskAboutTopic(ReaderTopic, "Who can read old copper?", $"{sage.Name}, our sage. Bring it there.", TopicKind.Fact));
            }
            if (reads && (quest.Act == 2 || quest.Act == 3))
                topics.Add(new AskAboutTopic(CopperTopic, read, quest.Act == 2 ? unread : Reading(), quest.Act == 2 ? TopicKind.Deed : TopicKind.Fact));
        }

        // The price is on the table: the word, a way back, and the price once more.
        private void AddTheWord(List<AskAboutTopic> topics)
        {
            topics.Add(new AskAboutTopic(SwearTopic, StorySpeech.OathReply, "My word.", TopicKind.Deed));
            topics.Add(new AskAboutTopic(RefuseTopic, "Not yet. I will think about it.", "No word.", TopicKind.Deed));
            topics.Add(new AskAboutTopic(OathTopic, "What does the oath ask of me?", OathTerms(), TopicKind.Fact));
        }

        /// <summary>The player's own words about the story. They take the same way as the option that says it.</summary>
        private bool TryHearStory(string text)
        {
            var wish = StorySpeech.Read(text, ReadsCopper(StorySpeaker()), _oathOffered);
            string id = wish switch
            {
                StoryWish.Caravan => CaravanTopic, StoryWish.Copper => CopperTopic, StoryWish.AskOath => OathTopic,
                StoryWish.LearnOath => LearnTopic, StoryWish.Swear => SwearTopic, StoryWish.Refuse => RefuseTopic, _ => null,
            };
            var topic = id == null ? null : Topic(id) ?? (wish == StoryWish.Caravan ? Topic(MissingTopic) : null);
            // Whoever has read the copper to the player knows what its words mean.
            if (topic == null && !_world.IsShortAdventure && Topic(CopperTopic) is { Kind: TopicKind.Fact } read && System.Text.RegularExpressions.Regex.IsMatch(text ?? string.Empty,
                @"\b(?:embers?|wardens?|old stones|glyphs)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) topic = read;
            if (topic != null) { Take(topic); return true; }
            if (wish >= StoryWish.AskOath && _world.IsShortAdventure)
            {
                _currentDialogLine = Oath(wish);
                return true;
            }
            _topicsStale |= _oathOffered;
            _oathOffered = false; // whatever else is said puts the price off the table
            return false;
        }

        private bool TryHandleStoryTopic(string topic, bool again)
        {
            var quest = _world.MainQuest;
            string traveller = TryGetPlayer(out var player) ? player.Name : "the traveller";
            switch (topic)
            {
                case HomeTopic:
                    _currentDialogLine = AboutTheReturn(StorySpeaker());
                    return true;
                case CaravanTopic:
                    bool told = again && quest.HeardWitness;
                    quest.HeardWitness = true;
                    _currentDialogLine = (told ? AsBefore : string.Empty) + Missing.Account(FinalDelveName());
                    if (!told) TellTheStory($"You told {traveller} what you know about {LostName} and the caravan.");
                    return true;
                case CopperTopic:
                    bool first = ReadTheCopper(out var reading);
                    _currentDialogLine = _world.IsShortAdventure ? (again ? AsBefore : string.Empty) + Reading() : reading ?? WhatTheCopperSays();
                    if (first) TellTheStory($"You read the copper inscription for {traveller}.");
                    return true;
                case LineTopic:
                    bool knew = quest.HeardWitness;
                    _currentDialogLine = LastWatch.Ask(_world, StorySpeaker());
                    if (!knew && quest.HeardWitness) TellTheStory($"You told {traveller} the last line of the copper.");
                    _topicsStale = true;
                    UnityEngine.Debug.Log($"[MainQuest] action=ask_line reader={StorySpeaker().Id.Value} result={(quest.HeardWitness ? "told" : "refused")}");
                    return true;
                case EndTopic:
                    _currentDialogLine = LastWatch.Tell(_world, StorySpeaker());
                    _topicsStale = true;
                    return true;
                case OathTopic:
                    _currentDialogLine = (again ? AsBefore : string.Empty) + Oath(StoryWish.AskOath);
                    Remember("player_asked", OathTopic);
                    return true;
                case LearnTopic: _currentDialogLine = Oath(StoryWish.LearnOath); return true;
                case SwearTopic: _currentDialogLine = Oath(StoryWish.Swear); return true;
                case RefuseTopic: _currentDialogLine = Oath(StoryWish.Refuse); return true;
                default: return TryHandleWatchTopic(topic);
            }
        }

        // The first telling moves the story: the speaker keeps it and the journal has it.
        private void TellTheStory(string shared)
        {
            MissingStory.Remember(_world, _conversation.ActorId, shared);
            NarrateStory(StorySpeaker().Name + " told you: " + _currentDialogLine);
        }

        private string WhatTheCopperSays() => "The ember is the old fire under the world. Somebody cut its name into copper and broke it, so that nobody could call it. "
            + $"The Warden of {FinalDelveName()} still keeps that name. Fell it, and the road to the ember opens. " + (_world.MainQuest.HeardWitness ? LastWatch.Line : LastWatch.Missing);

        private string Reading()
        {
            var story = Missing;
            var quest = _world.MainQuest;
            return $"{story.Lost}, {story.First.Name}, {story.Second.Name}. Three names, cut by three hands. {story.Clue()} The Warden of {FinalDelveName()} holds them. "
                + (SealBroken ? "The seal is open. Only the Warden is left to face."
                    : quest.OfferedPact ? "You have the words for the door."
                    : "Take the key and bring it down. " + (OathIsKnown ? "Or ask me for the oath, and keep the watch in their place." : AnotherWay()));
        }

        private string AnotherWay() => StoryContact(Missing.WitnessRole) != null
            ? $"Ask the {Missing.WitnessTitle} about the caravan first. There may be a way without blood." : "Look closely at the seal. There may be a way without blood.";

        // How the oath stands, in the words of the one who knows it. This only tells and never decides.
        private string OathTerms()
        {
            var quest = _world.MainQuest;
            var story = Missing;
            string price = $"You will owe the town one night of watch for every life that comes back, {Homecoming.NightsSaid} in all.";
            if (quest.KeptPact)
                return !quest.ReturnedHome ? "The door took your word. " + price
                    : quest.NightsOwed > 0 ? $"The door took your word. Nights of watch you still owe: {quest.NightsOwed}." : "You kept every night of it. Nothing is owed.";
            if (quest.Act == 4) return "The Warden is dead. There is no watch left to take from anybody.";
            if (SealBroken) return "Those words are said to a shut door. This seal is open, and only the Warden is left to face.";
            var delve = NearestDungeonRow();
            string door = $"the sealed door of {FinalDelveName()}" + (delve.DistanceTiles > 0 ? $", {DaysAway(delve)} of here" : string.Empty);
            if (quest.OfferedPact) return $"You gave your word. Say their names at {door}. No key or blade is needed. {price}";
            if (quest.Act == 2) return "First let me read the copper you carry. Such words need names.";
            if (quest.Act < 2) return (OathIsKnown ? "There are such words, but they need names. " : "I do not know what you mean. ") + "If you find writing in the old tunnels, bring it to me.";
            if (!OathIsKnown) return AnotherWay();
            return $"{story.Lost}, {story.First.Name} and {story.Second.Name} keep a watch below that is not theirs. Say their names at {door}, "
                + $"and they go free while you take their place. No key or blade is needed, and nobody has to bleed for it. {price}";
        }

        // A short question gets a short answer. The whole of it is told when the word is asked for, and to whoever asks for it.
        private string OathInShort(StoryWish wish)
        {
            if (wish == StoryWish.AskPrice)
                return char.ToUpperInvariant(Homecoming.NightsSaid[0]) + Homecoming.NightsSaid.Substring(1) + " nights of watch, one for every life that comes back. You take the place they keep below.";
            var delve = NearestDungeonRow();
            return $"At the sealed door of {FinalDelveName()}" + (delve.DistanceTiles > 0 ? $", {DaysAway(delve)} of here." : ".");
        }

        // Asking, learning, giving one's word and keeping it at the door are four things. The door is not here.
        private string Oath(StoryWish wish)
        {
            bool offered = _oathOffered;
            _oathOffered = false;
            _topicsStale = true;
            if (!ReadsCopper(StorySpeaker()))
                return OathIsKnown && StoryContact(NpcRole.Sage) is { } sage ? $"I never learned those words. Ask {sage.Name}." : "I know nothing about an oath.";
            if ((wish == StoryWish.AskPrice || wish == StoryWish.AskPlace) && (OathIsOpen || _world.MainQuest.OfferedPact && !_world.MainQuest.KeptPact))
            {
                _oathOffered = offered && OathIsOpen;
                return OathInShort(wish) + (_oathOffered ? " Do you give me your word?" : string.Empty);
            }
            if (!OathIsOpen) return OathTerms();
            if (wish == StoryWish.Refuse) return "Then do not. The key and the blade are a way too, and I will teach you the words while that door is shut.";
            if (wish == StoryWish.Swear && offered && _world.MainQuest.TryOfferPact(HasWatchPassage))
            {
                LayTheWardenToRest();
                _currentDialogLine = OathTerms();
                TellTheStory($"You taught {(TryGetPlayer(out var player) ? player.Name : "the traveller")} the oath of the night watch.");
                return _currentDialogLine;
            }
            _oathOffered = offered || wish != StoryWish.AskOath;
            return OathTerms() + (_oathOffered ? " Do you give me your word?" : string.Empty);
        }

        // The oath leaves nobody to fight behind the seal, not even a Warden the player has already woken.
        private void LayTheWardenToRest()
        {
            var warden = EmberCrpg.Simulation.World.DelveDwellers.At(_world.MainQuest.FinalDelveId, EmberCrpg.Simulation.World.DelveDwellers.WardenSlot);
            if (_worldEncounterId.Equals(ActorIdOf(warden))) EndEncounter();
            EmberCrpg.Simulation.World.DelveDwellers.TakeAway(_world, warden);
        }

        // Everybody knows that they are home. How it was done is told only by those who were part of it.
        private string AboutTheReturn(NpcSeedRecord speaker)
        {
            var quest = _world.MainQuest;
            var story = Missing;
            var id = ActorIdOf(speaker.Id);
            if (id.Equals(Homecoming.BodyOf(StartingSettlement, 0)))
                return !quest.KeptPact ? "When it is quiet I still hear the bells. Then I remember that you silenced them."
                    : quest.NightsOwed > 0 ? (LanternKeeper() == null ? "You have my lantern." : "I trimmed a lantern for you.") + " The watch begins at dusk. Come back from it, will you?"
                    : quest.NightsPaid > 0 ? $"The nights are done. Somebody else stood {NightWatch.Nights(quest.NightsPaid)} of them, and I know who paid."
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
            if (NightWatch.IsOwed(_world) && WatchKeeper() == null) EnsureWatchOfficers(StartingSettlement); // a debt to the watch needs somebody who has it
            NarrateStory(Homecoming.Closing(_world, StartingSettlement, HomeName, FinalDelveName()), closing: true);
            RuntimeMainQuestMirror.FinaleRequested = true;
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
            if (q.Round != null && AtHome && Town != null && NightWatch.NextEnd(q.Round) is >= 0 and var end)
            {
                int house = NightWatch.Ends(Town.Plan)[end];
                var spot = Town.Plan.Doorstep(house);
                var cell = Town.CellAt(spot.X, spot.Y);
                string name = NightWatch.NameOfEnd(Town.Plan, house);
                return new QuestGuidanceRow(true, "The Watch", (LanternRules.Burns(_world) ? "Walk to " : $"Light your lantern ({KeyOf("lantern")}) and walk to ") + name + ".",
                    Capital(name), DistanceFromPlayer(cell), DirectionFromPlayer(cell), "m");
            }
            NpcSeedRecord Watch() => WatchKeeper() is { } guard ? SeedOf(guard.Id) : AnyNeighbour();
            var ask = q.ReturnedHome ? (q.Round != null ? Ask(Watch(), "Bring the watch back.")
                    : LanternKeeper() is { } holder ? Ask(SeedOf(holder.Id), $"Fetch your lantern. Nights of watch you owe: {q.NightsOwed}.")
                    : Ask(Watch(), $"Nights of watch you owe: {q.NightsOwed}. " + (NightWatch.MinutesToTheWatch(_world) == 0 ? "Take the watch over now." : $"Take the watch over after {Homecoming.DuskHour}:00.")))
                : q.Act == 2 ? Ask(StoryContact(NpcRole.Sage), "Ask the sage to read the copper roll.")
                : q.Act == 1 && !q.HeardWitness ? Ask(StoryContact(story.WitnessRole), $"Ask about {story.Lost} and the caravan.")
                : QuestGuidanceRow.None;
            if (!ask.HasTarget && q.Act == 2 && StoryContact(NpcRole.Sage) == null)
                ask = Ask(AnyNeighbour(), "The sage is gone. Ask a neighbour to read the copper roll.");
            if (ask.HasTarget) return ask;
            if (q.Act == 2 || q.Act == 4)
                return new QuestGuidanceRow(true, title, $"Return to {HomeName}. Open the map with {map}.", HomeName, RoadNetwork.DaysOf(System.Math.Max(0, MinutesTo(StartingSettlement.Value))),
                    DirectionTo(StartingSettlement.Value), "tiles", StartingSettlement.Value);
            string hint = q.Act == 1 ? "Open the chest in the first room."
                : q.OfferedPact ? "Keep your oath at the sealed door."
                : SealBroken ? "The seal is open. Face the Warden."
                : OathIsOpen ? "Find the key and face the Warden, or ask the sage for the oath."
                : "Find the key and face the Warden.";
            var delve = NearestDungeonRow();
            return new QuestGuidanceRow(true, title, CurrentSettlementKey == q.FinalDelveId ? hint
                    : $"Travel to {FinalDelveName()} with the map ({map}). {hint}",
                delve.TargetName, delve.DistanceTiles, delve.Direction, delve.Unit, delve.Place);
        }

        private (ulong Town, long Hour) _readerFor;
        private NpcSeedRecord _reader;

        /// <summary>Who can read the inscription in the large world, seen from here. Null when nobody is left who could.</summary>
        private NpcSeedRecord InscriptionReader()
        {
            var asked = (CurrentSettlementKey, _world.Time.TotalMinutes / 60L);
            if (!asked.Equals(_readerFor) || _reader == null || !_world.Actors.TryGet(ActorIdOf(_reader.Id), out var body) || !body.IsAlive)
                (_readerFor, _reader) = (asked, InscriptionReaders.Nearest(_world, Near()));
            return _reader;
        }

        // A night over the pieces, where nobody can read them to the player.
        private void StudyTheCopper()
        {
            if (!_world.IsShortAdventure && _world.MainQuest.Act == 2 && InscriptionReader() == null && ReadTheCopper(out var line, alone: true)) NarrateStory(line);
        }
    }
}
