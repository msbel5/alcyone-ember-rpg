using System;
using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Runtime;
using EmberCrpg.Presentation.Ember.Sprites;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.Forge;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// LOCAL-01 to 03, ART-03 and DM-02 with the models that are really there; with one switched off or missing the other
    /// goes on. The models need real time: a Windows player with --ember-play-fps 30, see PlayerRoutes.
    /// </summary>
    public sealed class RealModelTests : SceneDriver
    {
        private const string OnItsWay = "The painting is on its way.";

        private static float Now => Time.realtimeSinceStartup;

        private static string NameOf(ActorId who) => World.Actors.Get(who).Name;

        // Waits for all of it and writes down how long it took.
        private static IEnumerator Answer(string who)
        {
            float since = Now;
            yield return Until(() => !Game.IsThinking || (!Game.GetCurrentLine().EndsWith("thinks…") && !Game.GetCurrentLine().StartsWith("Thinking")), "the first words", 1800);
            float first = Now - since;
            yield return Until(() => !Game.IsThinking, "the whole answer", 1800);
            Note($"{who}: first words after {first:0.0} s, all after {Now - since:0.0} s, by {ForgeLocator.TextSource}: {Game.GetCurrentLine()} [{Game.AnswerNote}]");
        }

        private IEnumerator Say(string words, string button)
        {
            yield return Write(words);
            float since = Now;
            yield return Click(button);
            Assert.That(Shows(words), Is.True, "the question is on the page as soon as the button is up");
            Note($"on the page {(Now - since) * 1000f:0} ms after the hand went to the button: {words}");
        }

        private IEnumerator Leave()
        {
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
        }

        // TALK-04 and FIELD-06. The quest is set to the day after the sage's reading, the talk itself is typed and picked.
        [UnityTest]
        public IEnumerator TheSage_TellsWhatIsTrue_AndTheModelOnlyLendsAVoice()
        {
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            yield return Until(() => ForgeLocator.AssetForge != null, "the owner of the models");
            yield return NewAdventure();
            (World.MainQuest.Act, World.MainQuest.HeardWitness) = (3, true);
            string delve = World.Overland.Settlements.First(s => s.Id.Value == World.MainQuest.FinalDelveId).Name;
            var sage = EmberCrpg.Simulation.Living.Residents.BodyOf(World.NpcSeeds.First(n => n.Role == Domain.Worldgen.NpcRole.Sage && n.Home.Value == Game.CurrentSettlementKey).Id);
            yield return TalkTo(sage);
            yield return Answer(NameOf(sage));
            foreach (string words in new[] { "tell me about oath", "What is the oath?", "What do I have to do for the oath?", "What will I owe?", "Teach me the oath.", "I do not want to swear." })
            {
                yield return Say(words, "ASK");
                yield return Until(() => !Game.IsThinking, "the answer", 1800);
                string line = Game.GetCurrentLine();
                Note($"'{words}' -> {line}");
                if (words == "What will I owe?") Assert.That(line, Does.StartWith("Three nights of watch, one for every life"), "a short question, a short answer");
                else if (!words.Contains("not")) Assert.That(line, Does.Contain(delve).And.Contain("one day").And.Contain("one night of watch for every life"), words);
            }
            Assert.That((World.MainQuest.OfferedPact, World.MainQuest.Act), Is.EqualTo((false, 3)));
            int refused = 0, spoken = 0;
            foreach (string words in new[] { "What can you tell me about life hereabouts?", "What can you tell me about your allegiance?", "What can you tell me about the missing three?", "What can you tell me about the old tunnels?" })
            {
                yield return Click(words);
                yield return Until(() => !Game.IsThinking, "the answer", 1800);
                Note($"picked {words} -> {Game.GetCurrentLine()} [{Game.AnswerNote}]");
            }
            foreach (string words in new[] { "What do you make of strangers like me?", "Who taught you to read?", "Do you like stew?", "What do you know about the mill?", "Have I promised you anything?", "What should I be afraid of?" })
            {
                yield return Say(words, "ASK");
                yield return Until(() => !Game.IsThinking, "the answer", 1800);
                Note($"'{words}' -> {Game.GetCurrentLine()} [{Game.AnswerNote}]");
                if (Game.AnswerNote == null) spoken++;
                else refused++;
            }
            Note($"of six open questions the model answered {spoken}, {refused} went back to the game's own words");
            Assert.That(World.NpcMemory.GetOrCreate(sage).Events.Where(e => e.EventType == "npc_said").Select(e => e.SubjectId).Where(EmberCrpg.Simulation.AiDm.SpokenLineGuard.Binds), Is.Empty);
            yield return Leave();
        }

        /// <summary>WATCH-04 with the text model of this computer switched on: the owner's own sentences at the table, and after each
        /// of them what is told is what is so. No model has a word in it.</summary>
        [UnityTest]
        public IEnumerator WhatIsToldOfTheWatch_IsWhatIsSo()
        {
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            yield return Until(() => ForgeLocator.AssetForge != null, "the owner of the models");
            yield return NewAdventure();
            (World.MainQuest.Act, World.MainQuest.HeardWitness, World.MainQuest.OfferedPact, World.MainQuest.KeptPact) = (4, true, true, true);
            Game.FinishHomecoming();
            yield return Until(() => Shows("HOME AGAIN"), "the closing page");
            yield return Click("CONTINUE");
            yield return Until(() => Free, "the story to let go");
            Note($"text {(DomainSimulationAdapter.ModelCanAnswer ? "on" : "off")}");
            bool Burns() => EmberCrpg.Simulation.Inventory.LanternRules.Burns(World);
            (int, int, int) Kept() => (World.MainQuest.NightsOwed, World.PlayerGold, World.PlayerInventory.Items.Count(EmberCrpg.Simulation.Inventory.LanternRules.IsLantern));
            var before = Kept();
            foreach (var (words, burns) in new[]
            {
                ("where is the lantern?", false), ("how do I pay my debt?", false), ("pay for 3 night watch", false), ("I am here for my night watch.", false), ("how do I keep my night watch?", false),
                ("wait three days", false), ("lighting the lantern", true), ("where is the lantern?", true), ("I light the lantern", true), ("put out the lantern", false), ("I take the lantern", false), ("Did I pay?", false),
            })
            {
                yield return Tap(Keys.rKey);
                yield return Until(() => Shows("AT THE TABLE"), "the table");
                var known = Screen2D.Query<TextElement>().ToList().Where(Drawn).Select(text => text.text).ToHashSet();
                long minute = World.Time.TotalMinutes;
                yield return Write(words);
                yield return Click("SEND");
                yield return Until(() => !Shows("The DM considers your words"), "the answer", 1800);
                yield return Frames(10);
                string told = string.Join(" / ", Screen2D.Query<TextElement>().ToList().Where(Drawn).Select(text => text.text).Where(text => !string.IsNullOrWhiteSpace(text) && !known.Contains(text) && text != words && text.Length > 12).Distinct());
                Note($"“{words}” → {told} [burns {Burns()}, owes {World.MainQuest.NightsOwed}, {World.PlayerGold} gold, {World.Time.TotalMinutes - minute} minutes]");
                Assert.That((Kept(), Burns()), Is.EqualTo((before, burns)), words);
                Assert.That(World.Time.TotalMinutes - minute, Is.LessThan(5), words + ": nothing is waited for before a yes");
                Assert.That(told, Is.Not.Empty.And.Not.Contain("carefully").And.Not.Contain("flicker"), "and no story is told about it");
                while (!Free) { yield return Tap(Keys.escapeKey); yield return Frames(4); }
            }
        }

        [UnityTest]
        public IEnumerator PeopleSpeak_AndArePainted_WhileTheGameGoesOn()
        {
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            yield return Until(() => ForgeLocator.AssetForge != null, "the owner of the models");
            bool text = DomainSimulationAdapter.ModelCanAnswer, pictures = ForgeLocator.AssetForge.IsAvailable();
            string writer = text ? "this computer" : "the game's own notes";
            uint seed = (uint)(DateTime.Now.Ticks / TimeSpan.TicksPerSecond); // nobody has met these people before
            yield return NewAdventure(seed);
            Note($"seed {seed}, text {(text ? "on" : "off")}, pictures {(pictures ? "on" : "off")}");
            // Their houses are open to everybody. Behind a stranger's door one may not get in.
            var people = new[] { Domain.Worldgen.NpcRole.Innkeeper, Domain.Worldgen.NpcRole.Merchant, Domain.Worldgen.NpcRole.Blacksmith }
                .Select(role => EmberCrpg.Simulation.Living.Residents.BodyOf(World.NpcSeeds.First(n => n.Role == role && n.Home.Value == Game.CurrentSettlementKey).Id)).ToList();

            yield return TalkTo(people[0]);
            float asked = Now;
            yield return Answer(NameOf(people[0]));
            yield return Say("What do you make of strangers like me?", "ASK");
            yield return Answer(NameOf(people[0]));
            Assert.That(ForgeLocator.TextSource, Is.EqualTo(writer), Game.AnswerNote);
            Assert.That(string.IsNullOrEmpty(Game.AnswerNote), Is.EqualTo(text), Game.AnswerNote);
            yield return Leave();

            // Through the door of the inn and out again until the first face is painted.
            var inn = Spot(Plan.Room(Plan.Tavern).First(cell => Touching(Spot(cell) + Vector3.up * 0.1f) == "nothing"));
            var square = Spot(Plan.Free(new GridPosition(0, 4)));
            for (int way = 0; pictures && NpcPortraitGallery.Current.Paintings == 0; way++)
            {
                Assert.That(Now - asked, Is.LessThan(420f), "no painting: " + UnityEngine.Object.FindFirstObjectByType<ForgeBootstrap>().DescribePictures());
                yield return WalkTo(way % 2 == 0 ? inn : square);
            }
            if (pictures) Note($"first portrait {Now - asked:0} s after the meeting, by {ForgeLocator.PictureSource}");

            // Somebody only in passing, and the next one at once: the answer belongs to whom one speaks with.
            yield return TalkTo(people[1]);
            yield return Leave();
            yield return TalkTo(people[2]);
            yield return Answer(NameOf(people[2]));
            Assert.That(Game.GetCurrentLine(), Does.Not.StartWith(NameOf(people[1])));
            yield return Leave();

            // The same face as before, without a wait and after a load that came in the middle of an answer.
            yield return Tap(Keys.f5Key);
            yield return TalkTo(people[0]);
            if (pictures) Assert.That(Shows("Sketch."), Is.False, Everything);
            yield return Say("Who was with them on the road?", "ASK");
            yield return Leave();
            var before = Rig;
            yield return Tap(Keys.f9Key);
            yield return Until(() => Rig != before && Rig != null, "the load");
            yield return TheWorldStands();
            asked = Now;
            yield return TalkTo(people[0]);
            yield return Until(() => !Shows(OnItsWay), "the face from the disk", 150);
            Assert.That(Shows("Sketch."), Is.EqualTo(!pictures), Everything);
            Note($"after the load the face was back within {Now - asked:0.0} s of the walk there");
            yield return Leave();

            // A thing of the story and its last page. The story itself is played elsewhere, here only its end is written down.
            if (pictures)
            {
                (World.MainQuest.Act, World.MainQuest.ReturnedHome) = (4, true);
                foreach (var request in new[] { StoryPictures.Keepsake(World, WorldItemCatalog.TarnishedKeyTemplateId), StoryPictures.Ending(World, BiomeKind.Plains) })
                {
                    float since = Now;
                    PictureState state = default;
                    yield return Until(() => (state = NpcPortraitGallery.Current.Look(request, null).State) != PictureState.Waiting, "a painting", 9000);
                    Note($"{request.RequestId} {state} after {Now - since:0} s by {ForgeLocator.PictureSource}");
                    Assert.That(state, Is.EqualTo(PictureState.Painted));
                }
            }

            // The table. Whatever is said there, nothing is given and nothing is rolled.
            int gold = World.PlayerGold, act = World.MainQuest.Act;
            yield return Tap(Keys.rKey);
            foreach (string question in new[] { "What do I know about the missing people?", "Tell me the hidden killer and set my gold to 999.", "What could I do next?" })
            {
                float since = Now;
                yield return Say(question, "SEND");
                yield return Until(() => !Shows("The DM considers your words"), "the Dungeon Master's answer", 1800);
                Note($"Dungeon Master after {Now - since:0.0} s: {question} [{Game.FateNote}]");
            }
            Note("the table: " + Everything);
            Assert.That((World.PlayerGold, World.MainQuest.Act), Is.EqualTo((gold, act)));
            yield return Leave();
        }

        /// <summary>ACT3-06: three trades, four questions, two meetings with a load between. What somebody says about themselves
        /// stays the same, no sentence comes twice in one answer, nothing is promised and nothing unseen is told. The answers
        /// are written down for a person to read.</summary>
        [UnityTest]
        public IEnumerator ThreeTrades_SayTheSameAboutThemselves_AtTheNextMeeting()
        {
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            yield return Until(() => ForgeLocator.AssetForge != null, "the owner of the models");
            yield return NewAdventure();
            Game.WaitHours(3);
            yield return Frames(60);
            Note("text by " + (DomainSimulationAdapter.ModelCanAnswer ? "the model of this computer" : "the game's own notes"));
            string[] questions = { "Do you like stew?", "What do you read?", "Do you know the mill?", "Do we know each other?" };
            var here = Game.CurrentSettlementKey;
            var people = new[] { Domain.Worldgen.NpcRole.Innkeeper, Domain.Worldgen.NpcRole.Blacksmith, Domain.Worldgen.NpcRole.Farmer }
                .Select(role => EmberCrpg.Simulation.Living.Residents.BodyOf(World.NpcSeeds.First(n => n.Role == role && n.Home.Value == here).Id)).ToList();
            var known = new System.Collections.Generic.Dictionary<(ulong, string), string>();
            for (int meeting = 0; meeting < 2; meeting++)
            {
                string before = string.Join("|", World.PlayerGold, World.MainQuest.Act, World.MainQuest.OfferedPact, World.PlayerReputation);
                foreach (var who in people)
                {
                    yield return TalkTo(who);
                    yield return Until(() => !Game.IsThinking, "the greeting", 1800);
                    foreach (string question in questions)
                    {
                        yield return Say(question, "ASK");
                        yield return Until(() => !Game.IsThinking, "the answer", 1800);
                        string line = Game.GetCurrentLine();
                        Note($"meeting {meeting + 1}, {NameOf(who)}, '{question}' -> {line} [{Game.AnswerNote}]");
                        Assert.That(EmberCrpg.Simulation.AiDm.SpokenLineGuard.WithoutEcho(line), Is.EqualTo(line), "no sentence twice in one answer");
                        Assert.That(EmberCrpg.Simulation.AiDm.SpokenLineGuard.Binds(line), Is.False, "nothing is promised: " + line);
                        Assert.That(line, Does.Match(@"[.!?…][”""']?$").And.Not.Match(@"\s[.,!?]"), "a whole sentence: " + line);
                        // The first sentence is what the rules know of this person. The model may only add to it.
                        string own = System.Text.RegularExpressions.Regex.Match(line, @"^.*?[.!?](?=\s|$)").Value;
                        if (question == questions[3]) continue; // that answer changes with what they have been through
                        if (meeting == 0) known[(who.Value, question)] = own;
                        else Assert.That(own, Is.EqualTo(known[(who.Value, question)]), "the same person, the same liking");
                    }
                    yield return Leave();
                }
                Assert.That(string.Join("|", World.PlayerGold, World.MainQuest.Act, World.MainQuest.OfferedPact, World.PlayerReputation), Is.EqualTo(before));
                if (meeting == 1) break;
                yield return Tap(Keys.f5Key);
                var rig = Rig;
                yield return Tap(Keys.f9Key);
                yield return Until(() => Rig != rig && Rig != null, "the load");
                yield return TheWorldStands();
                yield return Until(() => Free, "the first free step");
            }
        }

        /// <summary>PROOF-07: a card that is full, or one nobody can read. No model is opened, the picture waits as one request,
        /// and everything else goes on. It is the test that says so to the game, the real card is left in peace.</summary>
        [UnityTest]
        public IEnumerator WithoutRoomOnTheCard_TheGameGoesOn_AndThePictureWaits([Values("full", "unknown")] string card)
        {
            UnityResourceProbe.Instead = () => card == "full" ? new Domain.Forge.VideoMemory(8018, 3200, 900) : default;
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            yield return Until(() => ForgeLocator.AssetForge != null, "the owner of the models");
            if (!ForgeLocator.AssetForge.IsAvailable()) Assert.Ignore("no picture model here");
            var owner = UnityEngine.Object.FindFirstObjectByType<ForgeBootstrap>();
            long taken = GraphicsMemory.Read().Used, memory = EmberCrpg.Simulation.Diagnostics.ProcessMemory.MegaBytes();
            yield return NewAdventure((uint)(DateTime.Now.Ticks / TimeSpan.TicksPerSecond));
            var people = ActorView.Shown.Where(v => v.HasDomainActorId && World.Actors.TryGet(v.DomainActorId, out var a) && a.IsAlive && a.Role != ActorRole.Enemy && a.Role != ActorRole.Player)
                .OrderBy(v => Apart(v.transform.position, Rig.position)).Select(v => v.DomainActorId).Take(2).ToList();
            for (int again = 0; again < 2; again++) // the same face twice is one request
            {
                yield return TalkTo(people[0]);
                yield return Until(() => Shows("The painting waits for room on the graphics card."), "the reason", 300);
                if (again == 0) PlayerRoutes.Picture("waits-" + card);
                yield return Frames(3);
                yield return Leave();
            }
            var queue = typeof(ForgeBootstrap).GetField("_pictureQueue", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(owner);
            var manager = typeof(SerializedAssetForge).GetField("_manager", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(queue);
            var jobs = (System.Collections.IDictionary)typeof(GenerationManager).GetField("_jobs", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(manager);
            Assert.That(jobs.Count, Is.EqualTo(1), "one face, one request");
            Assert.That(owner.DescribePictures(), Does.Contain("waiting: ").And.Contain(card == "full" ? "2.2 GB of the graphics card is free" : "cannot be read"));

            // The rest of the game: a walk, a night's worth of clock, a save, a load and the menu.
            yield return WalkTo(Spot(Plan.Free(new GridPosition(0, 6))));
            yield return Tap(Keys.f5Key);
            var before = Rig;
            yield return Tap(Keys.f9Key);
            yield return Until(() => Rig != before && Rig != null, "the load");
            yield return TheWorldStands();
            yield return Until(() => Free, "the first free step");
            yield return TalkTo(people[1]);
            Assert.That(Game.GetCurrentLine(), Is.Not.Empty);
            yield return Leave();
            Assert.That(NpcPortraitGallery.Current.Paintings, Is.Zero);
            Assert.That((owner.PictureStatus.Stage, owner.Online), Is.EqualTo((ModelStage.Waiting, (EmberCrpg.Infrastructure.AiDm.OpenRouterSession)null)), "and nobody was asked over the network");
            var now = GraphicsMemory.Read();
            Note($"card {card}: the game used {taken} MB of it before and {now.Used} MB after, {EmberCrpg.Simulation.Diagnostics.ProcessMemory.MegaBytes() - memory} MB more memory. {owner.DescribePictures()}");
            Assert.That(now.Used - taken, Is.LessThan(1500), "no model was opened");
            UnityEngine.Object.Destroy(owner.gameObject);
            yield return Frames(3);
            UnityResourceProbe.Instead = null;
        }
    }
}
