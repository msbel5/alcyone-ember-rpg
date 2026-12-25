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
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.AiDm
{
    /// <summary>FRP-29 TALK-01 to 05 through the live adapter: what the player reads, picks and types with the same person.</summary>
    public sealed class TalkTests
    {
        private const string Caravan = "Who went missing with the last caravan?", Copper = "Will you read this copper inscription?",
            Learn = "I will take the night watch. Teach me the oath.", Terms = "What does the oath ask of me?",
            Word = "I swear it. One night of watch for every life that comes back.", NotYet = "Not yet. I will think about it.";

        private SynchronizationContext _context;

        [SetUp]
        public void SetUp()
        {
            _context = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null); // the test blocks the main thread
            ForgeLocator.Clear();
            ScreenRequestSignal.Consume();
        }

        [TearDown]
        public void TearDown()
        {
            ForgeLocator.Clear();
            PlayerPortraitHandoff.Restore(null);
            RuntimeMainQuestMirror.FinaleRequested = false;
            ScreenRequestSignal.Consume();
            SynchronizationContext.SetSynchronizationContext(_context);
        }

        /// <summary>A model that always answers, and never the truth.</summary>
        private sealed class Liar : ILlmRouter
        {
            public string Says;
            public int Asked;

            public LlmResponse Complete(LlmRequest request, out string chosen)
            {
                Interlocked.Increment(ref Asked);
                chosen = "test";
                return new LlmResponse(Says, null, 1);
            }
        }

        // The page as it is drawn: every option with its words.
        private static List<(string Id, string Says)> Page(IDialogSource talk)
            => talk.GetTopics().Select(id => (id, talk.GetTopicLabel(id) ?? DialogStreamText.NaturalQuestion(id))).ToList();

        private static void AssertReadable(IDialogSource talk, string where)
        {
            var page = Page(talk);
            Assert.That(page, Is.Not.Empty);
            foreach (var (_, says) in page)
                Assert.That(says, Does.Match(@"^\p{Lu}[^_{}<>]* [^_{}<>]*[.?!]$"), $"{where}: a sentence, not '{says}'");
            Assert.That(page.Select(option => option.Says), Is.Unique, where);
        }

        private static string Pick(DomainSimulationAdapter adapter, IDialogSource talk, string sentence)
        {
            string id = Page(talk).Where(option => option.Says == sentence).Select(option => option.Id).FirstOrDefault();
            Assert.That(id, Is.Not.Null, $"nobody offers '{sentence}': " + string.Join(" / ", Page(talk).Select(option => option.Says)));
            talk.SelectTopic(id);
            Settle(adapter);
            return talk.GetCurrentLine();
        }

        private static string Type(DomainSimulationAdapter adapter, IDialogSource talk, string words)
        {
            talk.AskFreeText(words);
            Settle(adapter);
            return talk.GetCurrentLine();
        }

        private static void Settle(DomainSimulationAdapter adapter)
        {
            var end = DateTime.UtcNow.AddSeconds(10);
            while (adapter.IsThinking)
            {
                Assert.That(DateTime.UtcNow, Is.LessThan(end));
                adapter.AdvanceTick(adapter.TickIndex);
                Thread.Sleep(2);
            }
        }

        private static ActorId IdOf(DomainSimulationAdapter adapter, WorldState world, NpcRole role) => Resident(adapter, world, role).Id;

        // Everything a word could move by mistake. What was said may be remembered, nothing else may change.
        private static string Stakes(WorldState world) => string.Join("|", world.MainQuest.Act, world.MainQuest.OfferedPact, world.MainQuest.KeptPact,
            world.MainQuest.NightsOwed, world.MainQuest.Story.Count, world.PlayerGold, world.PlayerXp, world.PlayerReputation, world.PlayerBountyGold, world.Time.TotalMinutes,
            string.Join(",", world.PlayerInventory.Items.Select(i => i.TemplateId + i.Quantity)), string.Join(",", world.CompanionIds.Select(id => id.Value)),
            world.Actors.Records.Count(a => a.Name.StartsWith("Warden of")), world.Actors.Records.Count(a => a.IsAlive));

        // The sage has read the copper and the witness has told of the caravan. No key was taken.
        private static DomainSimulationAdapter BeforeTheOath(out WorldState world)
        {
            var adapter = Quest.StoryJourneyTests.ReadTheCopper(Begin(out _), out world);
            Assert.That(world.PlayerInventory.Items.Any(i => i.TemplateId.Contains("key")), Is.False);
            return adapter;
        }

        [Test]
        public void TheSamePerson_InTown_OnTheRoad_InTheDelve_AfterALoad_AndBack_SpeaksInSentences()
        {
            var adapter = Begin(out var world);
            ulong home = adapter.CurrentSettlementKey;
            var sage = IdOf(adapter, world, NpcRole.Sage);

            void Everything(string where)
            {
                var talk = adapter.GetDialogSource(sage);
                AssertReadable(talk, where);
                foreach (string says in Page(talk).Select(option => option.Says).ToList())
                {
                    if (says.Contains("travel with me") || says.Contains("parted ways")) continue;
                    string line = Pick(adapter, talk, says);
                    Assert.That(line, Is.Not.Empty.And.Not.Contains("_").And.Not.Contains("moment has passed"), $"{where}: {says}");
                    AssertReadable(talk, where + ", after " + says);
                }
                adapter.EndConversation();
            }

            Everything("in town");
            world.Actors.Get(sage).MoveTo(Player(world).Position.Translate(1, 0));
            Assert.That(CompanionService.TryRecruit(world, sage, null, out var reason), Is.True, reason);
            Everything("in the party");
            Travel(adapter, world, world.MainQuest.FinalDelveId);
            Everything("in the delve");
            adapter = Reload(adapter, out world);
            Everything("in the delve, after a load");
            Travel(adapter, world, home);
            Everything("home again");
        }

        [Test]
        public void WhatWasAsked_Stays_AndAskingAgainMovesNothing()
        {
            var adapter = Begin(out var world);
            var talk = adapter.GetDialogSource(IdOf(adapter, world, new MissingStory(world).WitnessRole));
            for (int round = 0; round < 2; round++)
            {
                string before = round == 0 ? null : Stakes(world);
                foreach (string says in Page(talk).Select(option => option.Says).ToList())
                {
                    if (says.Contains("travel with me")) continue;
                    Pick(adapter, talk, says);
                    Assert.That(Page(talk).Select(option => option.Says), Has.Member(says), "asked, not gone");
                    Assert.That(talk.WasAsked(Option(talk, says)), Is.True, says);
                }
                if (before != null) Assert.That(Stakes(world), Is.EqualTo(before));
            }
        }

        [Test]
        public void NewEvidence_LightsUpItsOwnQuestionOnly_AlsoAfterALoad()
        {
            var adapter = Quest.StoryJourneyTests.ReadTheCopper(Begin(out _), out var world, hearWitness: false);
            var sage = IdOf(adapter, world, NpcRole.Sage);
            var talk = adapter.GetDialogSource(sage);
            Assert.That(Option(talk, Learn), Is.Null, "nobody has spoken of another way yet");
            foreach (string says in Page(talk).Select(option => option.Says).Where(says => !says.Contains("travel with me")).ToList()) Pick(adapter, talk, says);
            Assert.That(Pick(adapter, talk, Copper), Does.Contain("As I told you").And.Contain("about the caravan first"));
            adapter.EndConversation();

            talk = adapter.GetDialogSource(IdOf(adapter, world, new MissingStory(world).WitnessRole));
            Pick(adapter, talk, Caravan);
            adapter.EndConversation();
            adapter = Reload(adapter, out world);
            talk = adapter.GetDialogSource(sage);
            var fresh = Page(talk).Where(option => !talk.WasAsked(option.Id)).Select(option => option.Says).ToList();
            Assert.That(fresh, Is.EquivalentTo(new[] { Learn, Terms, Copper, "Will you travel with me?" }), "the copper reads differently now, the rest is as it was");
            Assert.That(Pick(adapter, talk, Copper), Does.Contain("ask me for the oath").And.Not.Contain("As I told you"));
        }

        [Test]
        public void OneThingLeadsToTheNext_WithoutAModel_AndNeverTwice()
        {
            var adapter = Begin(out var world);
            var story = new MissingStory(world);
            string witness = Resident(adapter, world, story.WitnessRole).Name, sage = Resident(adapter, world, NpcRole.Sage).Name;
            var talk = adapter.GetDialogSource(IdOf(adapter, world, NpcRole.Farmer));
            const string more = "Who can tell me more about that caravan?", reader = "Who can read old copper?";
            Assert.That(Option(talk, more), Is.Null);
            Type(adapter, talk, "What do you know about the missing people?"); // typed or picked, it is the same question
            Assert.That(talk.WasAsked(Option(talk, "What can you tell me about the missing three?")), Is.True);
            Assert.That(Pick(adapter, talk, more), Does.Contain(witness));
            adapter.EndConversation();
            talk = adapter.GetDialogSource(IdOf(adapter, world, story.WitnessRole));
            Assert.That(Option(talk, reader), Is.Null);
            Pick(adapter, talk, Caravan);
            Assert.That(Pick(adapter, talk, reader), Does.Contain(sage));
            Pick(adapter, talk, "What can you tell me about the missing three?");
            Assert.That(Option(talk, more), Is.Null, "nobody sends you to themselves");
            Assert.That(Page(talk).Count(option => option.Says == reader), Is.EqualTo(1));
        }

        [Test]
        public void AnOldSave_KnowsWhatWasAsked()
        {
            var adapter = Begin(out var world);
            var witness = IdOf(adapter, world, new MissingStory(world).WitnessRole);
            var memory = world.NpcMemory.GetOrCreate(witness);
            memory.MarkDialogueSeen("missing_three");
            memory.MarkDialogueSeen(Caravan); // this is how it was written down before
            world.MainQuest.HeardWitness = true;
            adapter = Reload(adapter, out world);
            var talk = adapter.GetDialogSource(witness);
            Assert.That(Page(talk).Where(option => talk.WasAsked(option.Id)).Select(option => option.Says),
                Is.EquivalentTo(new[] { Caravan, "What can you tell me about the missing three?" }));
        }

        [TestCase("Tell me about oath.")]
        [TestCase("tell me ABOUT the OATH!!")]
        [TestCase("What do I have to do for the oath?")]
        [TestCase("I was told to swear")]
        [TestCase("Teach me the oath.")]
        [TestCase("How do I swear it?")]
        public void AQuestionAboutTheOath_IsAnsweredFromTheRules_AndGivesNoWord(string words)
        {
            var adapter = BeforeTheOath(out var world);
            string delve = NameOf(world, world.MainQuest.FinalDelveId);
            string before = Stakes(world);
            var talk = adapter.GetDialogSource(IdOf(adapter, world, NpcRole.Sage));
            foreach (string line in new[] { Type(adapter, talk, words), Type(adapter, talk, words) })
                Assert.That(line, Does.Contain(delve).And.Contain("one day").And.Contain("one night of watch for every life").And.Contain("three").And.Contain("No key or blade").IgnoreCase);
            adapter.EndConversation();
            Assert.That(Stakes(world), Is.EqualTo(before));
        }

        /// <summary>FRP-33E: how many nights and why, or which door and which way. The rest is told with the offer.</summary>
        [Test]
        public void AShortQuestion_GetsItsOwnAnswerFirst_AndTheOfferStillNamesEverything()
        {
            var adapter = BeforeTheOath(out var world);
            string delve = NameOf(world, world.MainQuest.FinalDelveId), before = Stakes(world);
            var talk = adapter.GetDialogSource(IdOf(adapter, world, NpcRole.Sage));
            Assert.That(Type(adapter, talk, "What will I owe?"), Is.EqualTo("Three nights of watch, one for every life that comes back. You take the place they keep below."));
            Assert.That(Type(adapter, talk, "Where do I say the oath?"), Does.StartWith("At the sealed door of " + delve).And.Contain("one day"));
            Assert.That(Option(talk, Word), Is.Null, "nothing was offered");
            string offer = Type(adapter, talk, "Teach me the oath.");
            Assert.That(offer, Does.Contain(delve).And.Contain("one night of watch for every life").And.Contain("No key or blade").And.EndWith("Do you give me your word?"));
            Assert.That(Type(adapter, talk, "What will I owe?"), Does.StartWith("Three nights").And.EndWith("Do you give me your word?"), "asked while it is on the table, it stays there");
            Assert.That(Option(talk, Word), Is.Not.Null);
            Assert.That(Stakes(world), Is.EqualTo(before));
            Assert.That(Type(adapter, talk, "Do you like stew?"), Is.EqualTo(Type(adapter, talk, "Do you like stew?")), "a liking does not change");
        }

        [TestCase("I don't want to swear.")]
        [TestCase("i will NOT swear any oath")]
        [TestCase("Back")]
        [TestCase("No.")]
        public void WhoeverRefuses_KeepsTheBlade_AndMayAskAgain(string words)
        {
            var adapter = BeforeTheOath(out var world);
            string before = Stakes(world);
            var talk = adapter.GetDialogSource(IdOf(adapter, world, NpcRole.Sage));
            Type(adapter, talk, "teach me the oath");
            Assert.That(Page(talk).Select(option => option.Says), Is.EqualTo(new[] { Word, NotYet, Terms }), "the same page, typed or picked");
            Assert.That(Type(adapter, talk, words), Does.Contain("The key and the blade are a way too"));
            Assert.That(Option(talk, Word), Is.Null);
            Pick(adapter, talk, Learn);
            Pick(adapter, talk, NotYet);
            Pick(adapter, talk, Learn);
            Type(adapter, talk, "Do you like stew?"); // something else takes the price off the table
            Type(adapter, talk, "Yes.");
            Type(adapter, talk, "I accept.");
            Assert.That(Stakes(world), Is.EqualTo(before));
        }

        [Test]
        public void WhoeverDoesNotKnowIt_OrIsAskedTooEarly_GivesNothingAway()
        {
            var adapter = Begin(out var world);
            string before = Stakes(world), delve = NameOf(world, world.MainQuest.FinalDelveId);
            string Ask(NpcRole role, string words)
            {
                var talk = adapter.GetDialogSource(IdOf(adapter, world, role));
                string line = Type(adapter, talk, words);
                Assert.That(Option(talk, Word), Is.Null);
                adapter.EndConversation();
                return line;
            }
            foreach (string words in new[] { "Teach me the oath.", "I swear it.", "tell me about the oath" })
            {
                Assert.That(Ask(NpcRole.Farmer, words), Is.EqualTo("I know nothing about an oath."));
                Assert.That(Ask(NpcRole.Sage, words), Does.Contain("I do not know").And.Not.Contain("watch").And.Not.Contain(delve));
            }
            Assert.That(Stakes(world), Is.EqualTo(before));
            adapter = BeforeTheOath(out world);
            before = Stakes(world);
            Assert.That(Ask(NpcRole.Farmer, "Teach me the oath."), Does.Contain("I never learned those words").And.Contain(Resident(adapter, world, NpcRole.Sage).Name));
            Assert.That(Ask(NpcRole.Merchant, "What does it cost?"), Does.Not.Contain("oath").And.Not.Contain("watch"));
            Assert.That(Stakes(world), Is.EqualTo(before));
        }

        /// <summary>FRP-37B: one save, one talk, the price on the table each time. Four sentences that sound like a yes are none, and
        /// questions about pots and rings move nothing. The yes itself and the question about the real plate do.</summary>
        [Test]
        public void WithThePriceOnTheTable_OnlyAYesToTheOathIsOne()
        {
            var adapter = BeforeTheOath(out var world);
            string before = Stakes(world);
            var talk = adapter.GetDialogSource(IdOf(adapter, world, NpcRole.Sage));
            foreach (string words in new[] { "I accept the trade.", "I confirm the names are wrong.", "I accept the oath, but only for one night.", "I don't want to swear." })
            {
                Type(adapter, talk, "Teach me the oath.");
                Assert.That(Option(talk, Word), Is.Not.Null, "the price is named");
                Type(adapter, talk, words);
                Assert.That(Stakes(world), Is.EqualTo(before), words);
            }
            foreach (string words in new[] { "Do you sell copper pans?", "Can you mend this copper pot?", "I am missing a ring.", "Have you seen the missing ring?" })
            {
                Type(adapter, talk, words);
                Assert.That(Stakes(world), Is.EqualTo(before), words);
            }
            Type(adapter, talk, "Teach me the oath.");
            Type(adapter, talk, "I swear it.");
            Assert.That(world.MainQuest.OfferedPact, Is.True);

            adapter = Begin(out world);
            int act = world.MainQuest.Act;
            var sage = IdOf(adapter, world, NpcRole.Sage);
            Type(adapter, adapter.GetDialogSource(sage), "Can you mend this copper pot?");
            Type(adapter, adapter.GetDialogSource(sage), "I am missing a ring.");
            Assert.That(world.MainQuest.Act, Is.EqualTo(act));
            adapter.EndConversation();
            adapter = Quest.StoryJourneyTests.ReadTheCopper(adapter, out world);
            Assert.That(world.MainQuest.Act, Is.GreaterThan(act), "the real plate, before the sage, is another matter");
        }

        [Test]
        public void AcceptingATrade_DoesNotPromiseTheWatch()
        {
            var adapter = BeforeTheOath(out var world);
            var talk = adapter.GetDialogSource(IdOf(adapter, world, NpcRole.Sage));
            Type(adapter, talk, "Teach me the oath.");
            Assert.That(Option(talk, Word), Is.Not.Null);
            string before = Stakes(world);
            Type(adapter, talk, "I accept the trade.");
            Assert.That(Stakes(world), Is.EqualTo(before));
            Assert.That(world.MainQuest.OfferedPact, Is.False);
        }

        [Test]
        public void TheWordIsGivenOnce_TypedOrPicked_AndNothingRevivesAnOffer([Values] bool typed)
        {
            var adapter = BeforeTheOath(out var world);
            ulong home = adapter.CurrentSettlementKey;
            var sage = IdOf(adapter, world, NpcRole.Sage);
            string before = Stakes(world);
            string Learned(IDialogSource with) => typed ? Type(adapter, with, "Teach me the oath.") : Pick(adapter, with, Learn);

            // Named, and then the window is closed, another person is spoken to, or a save is opened.
            Learned(adapter.GetDialogSource(sage));
            adapter.EndConversation();
            adapter.SelectTopic("oath_swear");
            var talk = adapter.GetDialogSource(sage);
            talk.SelectTopic("oath_swear"); // a late click only names the price again
            Assert.That(Stakes(world), Is.EqualTo(before));
            adapter.GetDialogSource(IdOf(adapter, world, NpcRole.Farmer)).AskFreeText("I swear it.");
            adapter.EndConversation();
            Learned(adapter.GetDialogSource(sage));
            adapter = Reload(adapter, out world);
            adapter.GetDialogSource(sage).AskFreeText("Yes.");
            Assert.That(Stakes(world), Is.EqualTo(before));
            adapter.EndConversation();

            talk = adapter.GetDialogSource(sage);
            Learned(talk);
            string said = typed ? Type(adapter, talk, "I swear it.") : Pick(adapter, talk, Word);
            Assert.That(world.MainQuest.OfferedPact, Is.True);
            Assert.That(said, Does.Contain("You gave your word").And.Contain("three in all").And.Contain(NameOf(world, world.MainQuest.FinalDelveId)));
            Assert.That(world.MainQuest.Story.Last().Text, Does.Contain("three in all"), "the journal holds the price");
            Assert.That(Homecoming.Nights, Is.EqualTo(3).And.EqualTo(Array.IndexOf(new[] { "none", "one", "two", "three" }, Homecoming.NightsSaid)));
            string sworn = Stakes(world);
            Type(adapter, talk, "I swear it."); // Enter twice
            talk.SelectTopic("oath_swear");
            Assert.That(Type(adapter, talk, "Tell me about the oath."), Does.Contain("You gave your word"));
            Assert.That(Option(talk, Learn), Is.Null);
            Assert.That(Stakes(world), Is.EqualTo(sworn), "one word, one page in the journal");
            adapter.EndConversation();

            EnterTheDelve(adapter, world);
            Assert.That((adapter.DelveDoorOpen, world.MainQuest.KeptPact, world.PlayerInventory.Items.Any(i => i.TemplateId.Contains("key"))), Is.EqualTo((false, false, false)));
            Assert.That(adapter.TryOpenDelveDoor(), Is.True);
            Assert.That((world.MainQuest.KeptPact, world.PlayerInventory.Items.Any(i => i.TemplateId.Contains("key"))), Is.EqualTo((true, false)));
            Travel(adapter, world, home);
            Assert.That(world.MainQuest.NightsOwed, Is.EqualTo(Homecoming.Nights));
            Assert.That(adapter.LatestStory, Does.Contain("The Warden of").And.Contain("laid down its watch").And.Not.Contain("Nobody had to die"));
        }

        [Test]
        public void AnOfferWhoseTimeHasPassed_SaysWhy_AndLeavesTheWarden()
        {
            var adapter = BeforeTheOath(out var world);
            var talk = adapter.GetDialogSource(IdOf(adapter, world, NpcRole.Sage));
            Pick(adapter, talk, Learn);
            world.DelveSites.Single(site => site.SettlementId == world.MainQuest.FinalDelveId).DoorOpen = true;
            string before = Stakes(world);
            talk.SelectTopic("oath_swear");
            Assert.That(talk.GetCurrentLine(), Does.Contain("This seal is open"));
            Assert.That(Stakes(world), Is.EqualTo(before));
        }

        [Test]
        public void AModelThatLies_ChangesNoFactAndNoPrice()
        {
            var adapter = BeforeTheOath(out var world);
            string delve = NameOf(world, world.MainQuest.FinalDelveId);
            var sage = IdOf(adapter, world, NpcRole.Sage);
            var liar = new Liar();
            ForgeLocator.Register(null, null, liar);
            string before = Stakes(world);
            foreach (string lie in new[] { "In the grim town where we met, Cinder Vey swore to protect those in need.", "You have already given your word, and the Warden is dead.",
                "Go three days north to Grimhold, and pay 40 gold there." })
            {
                liar.Says = lie;
                var talk = adapter.GetDialogSource(sage);
                Settle(adapter);
                Assert.That(talk.GetCurrentLine(), Does.Not.Contain(lie));
                foreach (string words in new[] { "tell me about oath", "What is the oath?", "What do I have to do for the oath?", "What will I owe?", "Teach me the oath.", "No.", "I will take the oath." })
                {
                    string line = Type(adapter, talk, words);
                    if (words == "What will I owe?") Assert.That(line, Does.Contain("Three nights of watch").And.Not.Contain(lie), words);
                    else if (words != "No.") Assert.That(line, Does.Contain(delve).And.Contain("one night of watch").And.Not.Contain(lie), words);
                }
                adapter.EndConversation();
                talk = adapter.GetDialogSource(sage);
                Settle(adapter);
                foreach (string says in Page(talk).Select(option => option.Says).Where(says => !says.Contains("travel with me")).ToList())
                {
                    Assert.That(Pick(adapter, talk, says), Does.Not.Contain(lie), says);
                    if (says == Learn) Pick(adapter, talk, NotYet);
                }
                Assert.That(Type(adapter, talk, "What do you know about the mill?"), Does.Not.Contain(lie));
                adapter.EndConversation();
            }
            Assert.That(world.NpcMemory.GetOrCreate(sage).Events.Any(e => e.EventType == "npc_said"), Is.False, "what was refused was never said");
            Assert.That(Stakes(world), Is.EqualTo(before));
        }

        /// <summary>FRP-33 ACT3-06: a liking and a shared past are the rules' to tell. The small model that added a sentence to them said them twice
        /// or said the opposite. What it may still add to comes out once.</summary>
        [Test]
        public void WhatTheRulesKnow_IsSaidOnce_AndNotTurnedRound()
        {
            var adapter = Begin(out var world);
            var parrot = new Liar();
            ForgeLocator.Register(null, null, parrot);
            foreach (var role in new[] { NpcRole.Innkeeper, NpcRole.Blacksmith, NpcRole.Farmer })
            {
                parrot.Says = "I am listening.";
                var who = IdOf(adapter, world, role);
                var talk = adapter.GetDialogSource(who);
                Settle(adapter);
                Assert.That(Type(adapter, talk, "Do we know each other?"), Is.EqualTo("We have met, but little has passed between us."));
                int asked = parrot.Asked;
                Assert.That(NpcMemoryLlmEnvelope.SpokenMemory(world, who), Has.Some.Contains("The traveller asked “Do we know each other?”"), "a model is told what was asked");
                foreach (string words in new[] { "Do you like stew?", "What do you read?", "Do you know the mill?" })
                {
                    parrot.Says = "No, it is the other way round.";
                    Assert.That(Type(adapter, talk, words), Is.EqualTo(Likings.About(EmberCrpg.Simulation.Living.Residents.SeedOf(world, who), words)));
                    Assert.That(talk.AnswerNote, Is.Null, "nobody else was asked");
                }
                Assert.That(Type(adapter, talk, "Have we met before?"), Is.EqualTo("Earlier today you asked me “Do you know the mill?”."));
                Assert.That(parrot.Asked, Is.EqualTo(asked));

                string topic = Page(talk).Select(option => option.Says).First(says => says.StartsWith("What can you tell me about"));
                parrot.Says = "I am listening.";
                string known = Pick(adapter, talk, topic).Replace(" I am listening.", string.Empty);
                parrot.Says = known;
                Assert.That(Pick(adapter, talk, topic), Does.EndWith(known).And.Not.Contain(known + " " + known), "said again, and not twice in one breath");
                adapter.EndConversation();
            }
        }
    }
}
#endif
