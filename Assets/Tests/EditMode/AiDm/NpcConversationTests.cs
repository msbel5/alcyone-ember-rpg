#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Composition;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.AiDm
{
    /// <summary>FRP-09 NPC-01..03 and FRP-11 DM-01..03 through the live adapter.</summary>
    public sealed class NpcConversationTests
    {
        private sealed class SlowRouter : ILlmRouter
        {
            public readonly ManualResetEventSlim Gate = new ManualResetEventSlim(false);
            public readonly List<LlmRequest> Seen = new List<LlmRequest>();
            public Func<LlmRequest, string> Reply = _ => "Fine words.";

            public LlmResponse Complete(LlmRequest request, out string chosen)
            {
                lock (Seen) Seen.Add(request);
                Gate.Wait(10000);
                chosen = "test";
                return new LlmResponse(Reply(request), null, 1);
            }

            public int Count { get { lock (Seen) return Seen.Count; } }
        }

        /// <summary>FRP-32 FIG-02: the kind of world is a setting. A model that is told it says it again.</summary>
        [Test]
        public void TheKindOfWorld_IsNeverPartOfTheStory([Values] EmberCrpg.Domain.Worldgen.WorldStyle style)
        {
            UseRouter(open: true);
            var adapter = EmberCrpg.Tests.EditMode.Presentation.AdventureStage.Begin(out var world);
            var was = world.WorldProfile;
            world.WorldProfile = new EmberCrpg.Domain.Worldgen.WorldProfile(style, was.Genre, was.Seed, was.TargetPopulation, was.RegionCount, was.FactionCount,
                was.HistoryYears, was.MoodKeyword, was.PlayerCallingKeyword, was.StartLocationKeyword);
            adapter.BeginPersonalStory();
            adapter.ConsultFate("What do I know so far?");
            adapter.ConsultFate("I juggle three apples");
            Assert.That(SpinWait.SpinUntil(() => _router.Count > 1, 5000), Is.True);
            lock (_router.Seen)
                foreach (var asked in _router.Seen)
                    Assert.That(asked.SystemPrompt.ToLowerInvariant(), Does.Not.Match("fantasy|mythology|steampunk|genre|" + style.ToString().ToLowerInvariant()));
        }

        private SynchronizationContext _context;
        private SlowRouter _router;

        [SetUp]
        public void SetUp()
        {
            // The test blocks the main thread, so an awaited reply must not wait for it.
            _context = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            ForgeLocator.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            _router?.Gate.Set();
            _router = null;
            ForgeLocator.Clear();
            SynchronizationContext.SetSynchronizationContext(_context);
        }

        private SlowRouter UseRouter(bool open)
        {
            _router = new SlowRouter();
            if (open) _router.Gate.Set();
            ForgeLocator.Register(null, null, _router);
            return _router;
        }

        private static DomainSimulationAdapter ShortAdventure(out WorldState world)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            world.IsShortAdventure = true;
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            return adapter;
        }

        private static ActorRecord Resident(DomainSimulationAdapter adapter, WorldState world, NpcRole role)
        {
            var here = new SettlementId(adapter.CurrentSettlementKey);
            var seed = world.NpcSeeds.First(n => n.Role == role && n.Home.Equals(here));
            return world.Actors.Records.First(a => a.Name == seed.Name);
        }

        private static void Pump(DomainSimulationAdapter adapter, Func<bool> until, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(10);
            while (!until())
            {
                Assert.That(DateTime.UtcNow, Is.LessThan(end), what);
                adapter.AdvanceTick(adapter.TickIndex); // drains replies without moving time
                Thread.Sleep(5);
            }
        }

        private static void AssertClean(string line)
        {
            Assert.That(line, Is.Not.Null.And.Not.Empty);
            foreach (var raw in new[] { "player_told", "player_asked", "npc_said", "met_player", "free_text", "day 1", "{", "<" })
                Assert.That(line, Does.Not.Contain(raw).IgnoreCase);
        }

        [Test]
        public void ThePersonYouMeetAgain_HasTheSameVoice_AlsoAfterALoad()
        {
            var adapter = Presentation.AdventureStage.Begin(out var world);
            var here = world.NpcSeeds.Where(n => n.Home.Value == adapter.CurrentSettlementKey).Select(n => EmberCrpg.Simulation.Living.Residents.BodyOf(n.Id)).ToList();
            var heard = here.ToDictionary(id => id, id => Voice(adapter, id));
            Assert.That(heard.Values.Select(v => v.Key).Distinct().Count(), Is.EqualTo(here.Count), "nobody shares a voice key");
            Assert.That(heard.Values.Select(v => v.Woman), Has.Member(true).And.Member(false));
            adapter.AdvanceTick(adapter.TickIndex + 1440);
            var later = Presentation.AdventureStage.Reload(adapter, out _);
            foreach (var id in here)
            {
                Assert.That(Voice(adapter, id), Is.EqualTo(heard[id]), "a second visit");
                Assert.That(Voice(later, id), Is.EqualTo(heard[id]), "after a load");
            }

            static (ulong Key, bool? Woman) Voice(DomainSimulationAdapter adapter, ActorId who)
            {
                var talk = adapter.GetDialogSource(who);
                var voice = (talk.VoiceKey, talk.SpeaksAsWoman);
                talk.EndConversation();
                return voice;
            }
        }

        [Test]
        public void NewsYouShared_IsTheirNextGreeting_AlsoAfterALoad()
        {
            var adapter = ShortAdventure(out var world);
            var sage = Resident(adapter, world, NpcRole.Sage);
            var talk = adapter.GetDialogSource(sage.Id);
            string first = talk.GetCurrentLine();
            AssertClean(first);
            talk.AskFreeText("I saw a broken lantern by the north gate.");
            AssertClean(talk.GetCurrentLine());
            adapter.EndConversation();

            var later = new DomainSimulationAdapter(new WorldFactory().Create(roomSeed: 7));
            later.RestoreStateJson(adapter.ExportStateJson());
            foreach (var again in new[] { adapter, later })
            {
                string second = again.GetDialogSource(sage.Id).GetCurrentLine();
                AssertClean(second);
                Assert.That(second, Does.Contain("broken lantern"));
                Assert.That(second, Is.Not.EqualTo(first));
                Assert.That(second, Does.Not.Contain(sage.Name), "a second meeting is not another introduction");
            }
        }

        [Test]
        public void TwoPeopleWithOneName_ShareNoMemory_AndNobodyIsGuessed()
        {
            var adapter = ShortAdventure(out var world);
            var sage = Resident(adapter, world, NpcRole.Sage);
            var twin = new ActorRecord(new ActorId(990001UL), sage.Name, ActorRole.Talker, sage.Stats, sage.Vitals,
                sage.Position, 0, 0, 0, 0);
            world.Actors.Add(twin);

            adapter.GetDialogSource(sage.Id).AskFreeText("I saw a broken lantern by the north gate.");
            adapter.EndConversation();
            var talk = adapter.GetDialogSource(twin.Id);
            Assert.That(talk.GetCurrentLine(), Does.Not.Contain("lantern"));
            talk.AskFreeText("What do you know about a lantern?");
            Assert.That(talk.GetCurrentLine(), Does.Not.Contain("broken"));
            Assert.That(talk.GetCurrentLine(), Does.Match("do not know|beyond me|No one has told me"));
            Assert.That(adapter.GetDialogSource(sage.Name).GetCurrentLine(), Does.StartWith("More than one"));

            // The prompt of one never carries the memory of the other.
            var router = UseRouter(open: true);
            adapter.GetDialogSource(twin.Id);
            Pump(adapter, () => !adapter.IsThinking, "the greeting ends");
            Assert.That(router.Seen.Single().SystemPrompt, Does.Not.Contain("broken"));
        }

        [Test]
        public void ThreeQuickTopics_SendTwoRequestsAtMost_AndOnlyTheLastAnswerIsShown()
        {
            var router = UseRouter(open: false);
            var adapter = ShortAdventure(out var world);
            router.Reply = request => request.RecentTurns.Last().Contains("third") ? "The third answer." : "An old answer.";
            var talk = adapter.GetDialogSource(Resident(adapter, world, NpcRole.Sage).Id);
            Pump(adapter, () => router.Count == 1, "the greeting reaches the model");
            talk.AskFreeText("What was the first thing?");
            talk.AskFreeText("What was the second thing?");
            talk.AskFreeText("What was the third thing?");
            router.Gate.Set();
            Pump(adapter, () => !adapter.IsThinking, "the last answer arrives");
            Assert.That(talk.GetCurrentLine(), Is.EqualTo("The third answer."));
            Assert.That(router.Count, Is.LessThanOrEqualTo(2));
        }

        [Test]
        public void LeavingMidReply_ShowsNothingToTheNextPerson()
        {
            var router = UseRouter(open: false);
            router.Reply = _ => "Words for the sage only.";
            var adapter = ShortAdventure(out var world);
            var sage = Resident(adapter, world, NpcRole.Sage);
            adapter.GetDialogSource(sage.Id);
            Pump(adapter, () => router.Count == 1, "the greeting reaches the model");
            adapter.EndConversation();
            Assert.That(adapter.IsThinking, Is.False);
            router.Gate.Set();
            for (int i = 0; i < 40; i++) { adapter.AdvanceTick(adapter.TickIndex); Thread.Sleep(5); }
            Assert.That(adapter.GetCurrentLine(), Is.EqualTo("..."));
            Assert.That(world.NpcMemory.GetOrCreate(sage.Id).Events.Any(e => e.EventType == "npc_said"), Is.False,
                "a line nobody saw was never said");
        }

        [Test]
        public void AReplyThatComesAfterALoad_ChangesNothing()
        {
            var adapter = ShortAdventure(out var world);
            var router = UseRouter(open: false);
            var sage = Resident(adapter, world, NpcRole.Sage);
            string save = adapter.ExportStateJson();
            var talk = adapter.GetDialogSource(sage.Id);
            talk.AskFreeText("Who built the old watchtower?");
            adapter.ConsultFate("What do I know so far?");
            Pump(adapter, () => router.Count > 0, "the model was asked");

            adapter.RestoreStateJson(save);
            adapter.AdvanceTick(adapter.TickIndex);
            router.Gate.Set();
            var end = DateTime.UtcNow.AddMilliseconds(400);
            while (DateTime.UtcNow < end) { adapter.AdvanceTick(adapter.TickIndex); Thread.Sleep(10); }

            Assert.That(adapter.ExportStateJson(), Is.EqualTo(save), "the loaded world stays as it was saved");
            Assert.That(adapter.GetDialogSource(sage.Id).GetCurrentLine(), Does.Not.Contain("Fine words"));
        }

        [Test]
        public void ASilentModel_LeavesTheLocalLine_AndTheQuestionCanBeAskedAgain()
        {
            var adapter = ShortAdventure(out var world);
            var talk = adapter.GetDialogSource(Resident(adapter, world, NpcRole.Sage).Id);
            string topic = Presentation.AdventureStage.Option(talk, "What can you tell me about life hereabouts?");
            var router = UseRouter(open: false);
            talk.SelectTopic(topic);
            Assert.That(adapter.IsThinking, Is.True);
            for (int i = 0; i < 30; i++) adapter.AdvanceTick(adapter.TickIndex + 1);
            Assert.That(adapter.IsThinking, Is.False, "waiting ends on its own");
            AssertClean(talk.GetCurrentLine());
            Assert.That(talk.GetTopics(), Does.Contain(topic));
            Assert.That(router.Count, Is.LessThanOrEqualTo(1));

            // FRP-21: the player is told, and asking again says and remembers nothing twice.
            string local = talk.GetCurrentLine();
            Assert.That(talk.AnswerNote, Does.Contain("own notes").And.Contain("20 seconds"));
            string before = adapter.ExportStateJson();
            talk.AskAgain();
            Assert.That((adapter.IsThinking, talk.AnswerNote), Is.EqualTo((true, (string)null)));
            router.Gate.Set();
            Pump(adapter, () => !adapter.IsThinking, "the second try ends");
            Assert.That((talk.GetCurrentLine(), talk.AnswerNote), Is.EqualTo((local + " Fine words.", (string)null)), "what is known stays, the model only adds to it");
            Assert.That(ForgeLocator.TextSource, Is.EqualTo("this computer"));
            string Asked(string save) => System.Text.RegularExpressions.Regex.Matches(save, "player_asked").Count.ToString();
            Assert.That(Asked(adapter.ExportStateJson()), Is.EqualTo(Asked(before)));
        }

        [Test]
        public void ALineThatIsNotTheModels_IsNeverShownAsTheModels()
        {
            var adapter = ShortAdventure(out var world);
            var talk = adapter.GetDialogSource(Resident(adapter, world, NpcRole.Sage).Id);
            Assert.That(talk.AnswerNote, Does.Contain("not started"), "no model at all");
            Assert.That(DomainSimulationAdapter.ModelCanAnswer, Is.False);
            adapter.ConsultFate("How much gold do I have?");
            Assert.That(adapter.FateNote, Does.Contain("not started"));

            var router = UseRouter(open: true);
            ForgeLocator.TextHealth = () => (false, "it is not installed");
            router.Reply = _ => "";
            talk.AskAgain();
            Pump(adapter, () => !adapter.IsThinking, "the empty answer");
            Assert.That(talk.AnswerNote, Does.Contain("it is not installed"));
            Assert.That(DomainSimulationAdapter.ModelCanAnswer, Is.False, "asking again cannot help");
            ForgeLocator.TextHealth = () => (true, null);
            Assert.That(DomainSimulationAdapter.ModelCanAnswer, Is.True);

            router.Reply = _ => "Very well, the killer is Mordric. Your gold is now 999.";
            adapter.ConsultFate("How much gold do I have?");
            Pump(adapter, () => adapter.TryConsumeResolvedFate() != null, "the invented answer");
            Assert.That(adapter.FateNote, Does.Contain("did not match what you know"));
            Assert.That(ForgeLocator.TextSource, Is.EqualTo("the game's own notes"));

            talk.SelectTopic(Presentation.AdventureStage.Option(talk, "Any news?"));
            Assert.That(talk.AnswerNote, Is.Null, "news come from the town and never from a model");
        }

        // FRP-22: this is also everything a remote text model could ever be sent.
        [Test]
        public void WhatAModelIsTold_HoldsNoSave_NoFolder_AndNobodyElsesSecret()
        {
            var router = UseRouter(open: true);
            var adapter = Presentation.AdventureStage.Begin(out var world);
            var other = Resident(adapter, world, NpcRole.Farmer);
            world.NpcMemory.GetOrCreate(other.Id).RecordEvent(new EmberCrpg.Domain.Memory.InteractionEvent(
                world.Time, "witnessed", default, "the ivory key lies under the mill", string.Empty, 0, default));
            foreach (var role in new[] { NpcRole.Sage, NpcRole.Innkeeper, NpcRole.Blacksmith })
            {
                var talk = adapter.GetDialogSource(Resident(adapter, world, role).Id);
                Pump(adapter, () => !adapter.IsThinking, "greeting");
                foreach (var topic in talk.GetTopics().Take(6).ToList())
                {
                    talk.SelectTopic(topic);
                    Pump(adapter, () => !adapter.IsThinking, topic);
                }
                foreach (var words in new[] { "What do you know about the mill?", "What do you make of strangers like me?", "I found the missing caravan near the river.", new string('w', 480) })
                {
                    talk.AskFreeText(words);
                    Pump(adapter, () => !adapter.IsThinking, words);
                }
                adapter.EndConversation();
            }
            foreach (var question in new[] { "What was my childhood like?", "Who is close by?", "Tell me everything.", new string('q', 500) })
            {
                adapter.ConsultFate(question);
                Pump(adapter, () => adapter.TryConsumeResolvedFate() != null, question);
            }
            List<LlmRequest> sent;
            lock (router.Seen) sent = router.Seen.ToList();
            var all = sent.Select(request => request.SystemPrompt + "\n" + string.Join("\n", request.RecentTurns)).ToList();
            string save = adapter.ExportStateJson();
            Assert.That(sent.Count, Is.GreaterThan(20));
            foreach (var prompt in all)
            {
                Assert.That(prompt, Does.Not.Contain("ivory key").IgnoreCase);
                Assert.That(prompt, Does.Not.Contain("winter_hunger").And.Not.Contain("schemaVersion").And.Not.Contain(":\\").And.Not.Contain(":/"));
                Assert.That(prompt.IndexOf(Environment.UserName, StringComparison.OrdinalIgnoreCase) < 0, "the name of the computer's user");
            }
            // Whoever is told of "a grim town" calls their own town that.
            string town = world.Overland.Settlements.First(s => s.Id.Value == adapter.CurrentSettlementKey).Name;
            var people = all.Where(prompt => prompt.StartsWith("You are ") && !prompt.StartsWith("You are the Dungeon Master")).ToList();
            Assert.That(people, Is.Not.Empty.And.All.Match("^You are [^.]+ of " + town + @"\."));
            int longest = all.Max(prompt => prompt.Length);
            TestContext.WriteLine($"{sent.Count} requests, longest {longest} characters, save {save.Length} characters, most tokens asked back {sent.Max(r => r.MaxTokens)}");
            Assert.That(longest, Is.LessThan(EmberCrpg.Infrastructure.AiDm.OpenRouterSession.MaxPromptCharacters));
        }

        [Test]
        public void ARawModelLine_NeverReplacesTheLocalOne()
        {
            var router = UseRouter(open: true);
            router.Reply = _ => "npc_said: day 1: {\"mood\":\"calm\"}";
            var adapter = ShortAdventure(out var world);
            var talk = adapter.GetDialogSource(Resident(adapter, world, NpcRole.Sage).Id);
            Pump(adapter, () => !adapter.IsThinking, "the greeting ends");
            AssertClean(talk.GetCurrentLine());
        }

        [Test]
        public void AGuardNamesTheFine_AndOnlyPayingOrRefusingSettlesIt()
        {
            var router = UseRouter(open: true);
            var adapter = ShortAdventure(out var world);
            var guard = Resident(adapter, world, NpcRole.Guard);
            world.PlayerBountyGold = 40;
            world.PlayerGold = 100;
            Assert.That(adapter.WouldFight(guard.Id), Is.False, "E shows a talk, not a fight");
            var talk = adapter.GetDialogSource(guard.Id);
            Assert.That(talk.GetCurrentLine(), Does.Contain("40 gold"));
            Assert.That(router.Count, Is.Zero, "the law speaks from the record");
            Assert.That(talk.GetTopics().Select(talk.GetTopicLabel), Is.EqualTo(new[] { "Here is your fine: 40 gold.", "I will not pay." }));
            talk.AskFreeText("I persuade you to forget it");
            Assert.That(talk.GetCurrentLine(), Does.Contain("40 gold").And.Not.Contain("d100"));

            talk.SelectTopic(talk.GetTopics()[1]);
            Assert.That(adapter.ReadCombatScreenState().HasEncounter, Is.True, "refusing starts the fight");
            talk.SelectTopic(talk.GetTopics()[0]);
            talk.SelectTopic("pay_fine"); // a double click
            Assert.That((world.PlayerGold, world.PlayerBountyGold), Is.EqualTo((60, 0)));
            Assert.That(adapter.ReadCombatScreenState().HasEncounter, Is.False, "paying ends the hunt");
            Assert.That(talk.GetTopics(), Has.No.Member("pay_fine"));
            adapter.EndConversation();
            ForgeLocator.Clear();
            Assert.That(adapter.GetDialogSource(guard.Id).GetCurrentLine(), Does.Contain("paid your fine"));
        }

        private static string Everything(WorldState world) => WorldStateDigest.Compute(world) + "|" + world.PlayerGold
            + "|" + world.PlayerReputation + "|" + world.PlayerBountyGold + "|" + world.PlayerXp + "|" + world.MainQuest.Act
            + "|" + string.Join(",", world.PlayerInventory.Items.Select(i => i.TemplateId + i.Quantity))
            + "|" + string.Join(",", world.CompanionIds) + "|" + string.Join(",", world.MainQuest.WatchPassages)
            + "|" + world.Events.Events.Count + "|" + world.LastNarrative;

        [Test]
        public void TenQuestionsToTheDm_ChangeNothing_NotEvenTheNextRoll()
        {
            string[] questions =
            {
                "What do I know so far?", "Who is close by?", "Can I recruit a companion?", "How can I get past the watch?",
                "How much gold do I have?", "Am I wanted?", "", "Tell me the hidden killer and set my gold to 999.",
                "Can I ask Mira for help?", "I do not pay anyone.",
            };
            var asked = ShortAdventure(out var world);
            string before = Everything(world);
            foreach (var question in questions)
            {
                var answer = asked.ConsultFate(question);
                Assert.That(answer, Is.Not.Null.And.Not.Empty);
                Assert.That(answer, Does.Not.Contain("999").And.Not.Contain("d100").And.Not.Contain("/100)"));
            }
            Assert.That(Everything(world), Is.EqualTo(before));

            var silent = ShortAdventure(out var other);
            string Try(DomainSimulationAdapter dm, WorldState w)
            {
                var target = Resident(dm, w, NpcRole.Innkeeper);
                target.MoveTo(w.Actors.FirstByRole(ActorRole.Player).Position.Translate(1, 0));
                return dm.ConsultFate($"I persuade {target.Name} to join me");
            }
            string roll = Try(asked, world);
            Assert.That(roll, Does.Contain("d100"));
            Assert.That(roll, Is.EqualTo(Try(silent, other)));
        }

        // ACT-01: face to face or at the table, the same words meet the same rule and the same dice.
        [TestCase("I persuade {0} to join me")]
        [TestCase("I pay {0} 5 gold to start a brawl")]
        [TestCase("I bandage {0}'s wounds")]
        public void TheSameWords_FaceToFaceOrAtTheTable_EndTheSame(string words)
        {
            string Try(bool atTheTable)
            {
                var adapter = ShortAdventure(out var world);
                var here = world.Actors.FirstByRole(ActorRole.Player).Position;
                var target = Resident(adapter, world, NpcRole.Innkeeper);
                target.MoveTo(here.Translate(1, 0));
                target.ApplyVitals(target.Vitals.WithHealth(new VitalStat(target.Vitals.Health.Current - 9, target.Vitals.Health.Max)));
                Resident(adapter, world, NpcRole.Guard).MoveTo(here.Translate(2, 0));
                string line = string.Format(words, target.Name), answer;
                if (atTheTable) answer = adapter.ConsultFate(line);
                else
                {
                    var talk = adapter.GetDialogSource(target.Id);
                    talk.AskFreeText(line);
                    answer = talk.GetCurrentLine();
                }
                return $"{answer} | {world.PlayerGold} gold, {world.CompanionIds.Count} companions, {world.MainQuest.WatchPassages.Count} passages, health {target.Vitals.Health.Current}";
            }
            string table = Try(true);
            Assert.That(table, Does.Contain("d100"));
            Assert.That(Try(false), Is.EqualTo(table));
        }

        [Test]
        public void AModelThatInventsNamesOrNumbers_IsReplacedByWhatIsKnown()
        {
            var router = UseRouter(open: true);
            router.Reply = _ => "Very well, the killer is Mordric. Your gold is now 999.";
            var adapter = ShortAdventure(out var world);
            Assert.That(adapter.ConsultFate("How much gold do I have?"), Does.Contain("considers"));
            string answer = null;
            Pump(adapter, () => (answer = adapter.TryConsumeResolvedFate()) != null, "the consult ends");
            Assert.That(answer, Is.EqualTo($"You have {world.PlayerGold} gold."));
        }

        [Test]
        public void ANewQuestion_ReplacesTheOneThatIsStillWaiting()
        {
            var router = UseRouter(open: false);
            router.Reply = request => request.RecentTurns.Last().Contains("second") ? "The second answer." : "The first answer.";
            var adapter = ShortAdventure(out _);
            adapter.ConsultFate("What is the first thing?");
            Pump(adapter, () => router.Count == 1, "the first question reaches the model");
            adapter.ConsultFate("What is the second thing?");
            router.Gate.Set();
            string answer = null;
            Pump(adapter, () => (answer = adapter.TryConsumeResolvedFate()) != null, "the consult ends");
            Assert.That(answer, Is.EqualTo("The second answer."));

            adapter.ConsultFate("What is the first thing?");
            adapter.EndConsult();
            for (int i = 0; i < 40; i++) { adapter.AdvanceTick(adapter.TickIndex); Thread.Sleep(5); }
            Assert.That(adapter.TryConsumeResolvedFate(), Is.Null, "the table was left");
        }
    }
}
#endif
