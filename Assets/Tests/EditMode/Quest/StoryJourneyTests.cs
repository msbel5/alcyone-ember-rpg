#if UNITY_EDITOR
using System;
using System.Linq;
using System.Threading;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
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

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>FRP-14 STORY-01..03: the whole adventure through the live adapter, saved and opened again after every part.</summary>
    public sealed class StoryJourneyTests
    {
        private const string Witness = "Who went missing with the last caravan?";
        private const string Sage = "Will you read this copper inscription?";
        private const string Oath = "I will take the night watch. Teach me the oath.";
        private const string Word = "I swear it. One night of watch for every life that comes back.";
        private const string Home = "How are the people we brought back?";
        private const string Watch = "I will stand the watch until dawn.";

        private SynchronizationContext _context;
        private Router _router;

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
            _router?.Gate.Set();
            _router = null;
            ForgeLocator.Clear();
            PlayerPortraitHandoff.Restore(null);
            RuntimeMainQuestMirror.FinaleRequested = false;
            ScreenRequestSignal.Consume();
            SynchronizationContext.SetSynchronizationContext(_context);
        }

        private sealed class Router : ILlmRouter
        {
            public readonly ManualResetEventSlim Gate = new ManualResetEventSlim(true);
            public Func<LlmRequest, string> Reply;

            public LlmResponse Complete(LlmRequest request, out string chosen)
            {
                Gate.Wait(10000);
                chosen = "test";
                return new LlmResponse(Reply(request), null, 1);
            }
        }

        private static string Ask(DomainSimulationAdapter adapter, ActorId who, string topic)
        {
            var talk = adapter.GetDialogSource(who);
            string option = Option(talk, topic);
            Assert.That(option, Is.Not.Null, topic);
            talk.SelectTopic(option);
            if (topic == Oath) talk.SelectTopic(Option(talk, Word));
            string line = talk.GetCurrentLine();
            adapter.EndConversation();
            return line;
        }

        private static bool Offers(DomainSimulationAdapter adapter, ActorId who, string topic)
        {
            bool offered = Option(adapter.GetDialogSource(who), topic) != null;
            adapter.EndConversation();
            return offered;
        }

        private static ActorId IdOf(DomainSimulationAdapter adapter, WorldState world, NpcRole role) => Resident(adapter, world, role).Id;

        private static void AssertGuided(DomainSimulationAdapter adapter, string word)
        {
            var row = adapter.ReadQuestGuidance();
            Assert.That(row.HasTarget, Is.True, "no part of the story leaves the player without a next step");
            Assert.That(row.Line, Does.Contain(word).IgnoreCase);
        }

        // From the first morning to the sage's reading, with a load in every part.
        internal static DomainSimulationAdapter ReadTheCopper(DomainSimulationAdapter adapter, out WorldState world, bool hearWitness = true)
        {
            adapter = Reload(adapter, out world);
            var story = new MissingStory(world);
            ulong home = adapter.CurrentSettlementKey;
            long began = world.Time.TotalMinutes;
            AssertGuided(adapter, story.Lost);
            if (hearWitness)
            {
                Assert.That(Ask(adapter, IdOf(adapter, world, story.WitnessRole), Witness), Does.Contain(story.Lost).And.Contain(story.First.Name));
                adapter = Reload(adapter, out world);
                AssertGuided(adapter, "chest");
            }
            EnterTheDelve(adapter, world);
            Assert.That(adapter.TryOpenDelveDoor(), Is.False, "nothing opens the seal in the first act");
            adapter.LootDungeonChest();
            Assert.That(world.MainQuest.Act, Is.EqualTo(2));
            int told = world.MainQuest.Story.Count;
            adapter.LootDungeonChest();
            Assert.That(world.MainQuest.Story.Count, Is.EqualTo(told), "the copper is found once");
            adapter = Reload(adapter, out world);
            AssertGuided(adapter, "return");
            Travel(adapter, world, home);
            AssertGuided(adapter, "sage");
            Assert.That(Ask(adapter, IdOf(adapter, world, NpcRole.Sage), Sage), Does.Contain(new MissingStory(world).Clue()));
            Assert.That(world.MainQuest.Act, Is.EqualTo(3));
            Assert.That(world.Time.TotalMinutes, Is.EqualTo(began + 2 * 1440), "a day on the road each way, also right after a load");
            return Reload(adapter, out world);
        }

        internal static void FellTheWarden(DomainSimulationAdapter adapter, WorldState world)
        {
            var ground = EnterTheDelve(adapter, world);
            Assert.That(adapter.TryPickUpDelveKey(out var line), Is.True, line);
            Assert.That(adapter.TryOpenDelveDoor(), Is.True);
            AssertGuided(adapter, "Warden");
            var warden = world.Actors.Records.Single(a => a.Name.StartsWith("Warden of"));
            Walk(adapter, ground.ToTown(ground.Warden));
            warden.MoveTo(Body(adapter, world).Translate(1, 0));
            Hurt(warden, 1); // how long the whole duel takes is measured in LiveFightRulesTests
            for (int i = 0; i < 100 && warden.IsAlive; i++) adapter.StrikeAimed(warden.Id, 10);
            Assert.That(world.MainQuest.Act, Is.EqualTo(4));
        }

        [Test]
        public void TwoWaysFromOneSave_EndInTwoDifferentTowns()
        {
            var start = Begin(out var first);
            ulong home = start.CurrentSettlementKey;
            ulong delve = first.MainQuest.FinalDelveId;
            string save = start.ExportStateJson();

            DomainSimulationAdapter Open(out WorldState world)
            {
                world = new EmberCrpg.Simulation.World.WorldFactory().Create(roomSeed: 7);
                var adapter = new DomainSimulationAdapter(world);
                adapter.RestoreStateJson(save);
                return adapter;
            }

            // The blade.
            var blade = ReadTheCopper(Open(out _), out var fought);
            int purse = fought.PlayerGold;
            FellTheWarden(blade, fought);
            int spoils = fought.PlayerGold - purse;
            blade = Reload(blade, out fought);
            AssertGuided(blade, "return");
            Travel(blade, fought, home);
            Assert.That(fought.MainQuest.ReturnedHome, Is.True);
            Assert.That(fought.PlayerGold - purse, Is.EqualTo(spoils + Homecoming.Reward));

            // The oath, from the same first morning.
            var oath = ReadTheCopper(Open(out _), out var sworn);
            Assert.That(sworn.PlayerGold, Is.EqualTo(purse), "both ways start from the same purse");
            Ask(oath, IdOf(oath, sworn, NpcRole.Sage), Oath);
            oath = Reload(oath, out sworn);
            AssertGuided(oath, "oath");
            EnterTheDelve(oath, sworn);
            Assert.That(oath.TryOpenDelveDoor(), Is.True);
            Assert.That(sworn.MainQuest.KeptPact && sworn.MainQuest.Act == 4, Is.True);
            Assert.That(sworn.Actors.Records.Any(a => a.Name.StartsWith("Warden of")), Is.False, "nobody is left to fight behind an oath");
            Assert.That((sworn.PlayerGold, sworn.PlayerXp), Is.EqualTo((purse, 0)), "an oath is no kill");
            oath = Reload(oath, out sworn);
            Travel(oath, sworn, home);
            Assert.That((sworn.PlayerGold, sworn.MainQuest.NightsOwed), Is.EqualTo((purse, Homecoming.Nights)));

            // Both towns have their three back, and speak of it in their own way.
            Assert.That(blade.LatestStory, Is.Not.EqualTo(oath.LatestStory));
            foreach (NpcRole role in new[] { NpcRole.Sage, new MissingStory(fought).WitnessRole })
                TestContext.WriteLine($"{role}: blade '{Ask(blade, IdOf(blade, fought, role), Home)}' | oath '{Ask(oath, IdOf(oath, sworn, role), Home)}'");
            Assert.That(Ask(blade, IdOf(blade, fought, NpcRole.Sage), Home), Is.Not.EqualTo(Ask(oath, IdOf(oath, sworn, NpcRole.Sage), Home)));
            for (int slot = 0; slot < 3; slot++)
            {
                var body = Homecoming.BodyOf(new SettlementId(home), slot);
                Assert.That(fought.Actors.Get(body).IsAlive && sworn.Actors.Get(body).IsAlive, Is.True);
                Assert.That(Ask(blade, body, Home), Is.Not.EqualTo(Ask(oath, body, Home)));
            }
            TestContext.WriteLine($"blade: gold {purse}->{fought.PlayerGold}, xp {fought.PlayerXp}. {blade.LatestStory}");
            TestContext.WriteLine($"oath: gold {purse}->{sworn.PlayerGold}, xp {sworn.PlayerXp}. {oath.LatestStory}");

            // Coming and going again pays nothing and ends nothing twice.
            blade = Reload(blade, out fought);
            int gold = fought.PlayerGold, rows = fought.MainQuest.Story.Count, people = fought.NpcSeeds.Count;
            RuntimeMainQuestMirror.FinaleRequested = false;
            Travel(blade, fought, delve);
            Travel(blade, fought, home);
            Assert.That((fought.PlayerGold, fought.MainQuest.Story.Count, RuntimeMainQuestMirror.FinaleRequested), Is.EqualTo((gold, rows, false)));
            Assert.That(fought.NpcSeeds.Count(n => n.Home.Value == home), Is.EqualTo(first.NpcSeeds.Count(n => n.Home.Value == home) + 3));
            Assert.That(blade.ReadQuestGuidance().HasTarget, Is.False, "the blade leaves nothing owed");
        }

        [Test]
        public void TheOath_IsPaidInNights_AfterDusk()
        {
            var adapter = ReadTheCopper(Begin(out _), out var world);
            ulong home = adapter.CurrentSettlementKey;
            Ask(adapter, IdOf(adapter, world, NpcRole.Sage), Oath);
            EnterTheDelve(adapter, world);
            Assert.That(adapter.TryOpenDelveDoor(), Is.True);
            Travel(adapter, world, home);

            for (int left = Homecoming.Nights; left > 0; left--)
            {
                AssertGuided(adapter, "watch");
                while (Homecoming.IsWatchHour(world.Time)) adapter.WaitHours(1);
                ActorId Keeper() => NightWatch.KeeperOf(world, new SettlementId(home), NightWatch.NextNight(world)).Id;
                Assert.That(Offers(adapter, Keeper(), Watch), Is.False, "nobody hands the watch over by day");
                while (!Homecoming.IsWatchHour(world.Time)) adapter.WaitHours(1);
                Ask(adapter, Keeper(), Watch);
                Assert.That(ScreenRequestSignal.Consume(), Is.EqualTo("night_watch"));
                adapter.WaitHours(adapter.RestHoursUntilDawn());
                adapter.FinishNightWatch();
                Assert.That(world.MainQuest.NightsOwed, Is.EqualTo(left - 1));
                adapter = Reload(adapter, out world);
            }
            Assert.That(adapter.ReadQuestGuidance().HasTarget, Is.False, "the debt is paid");
            Assert.That(adapter.FinishNightWatch(), Is.EqualTo("Day breaks."));
        }

        [Test]
        public void ASkippedWitness_ALostSage_AndAFullPack_CloseNoWay()
        {
            var adapter = Begin(out var world);
            ulong home = adapter.CurrentSettlementKey, delve = world.MainQuest.FinalDelveId;
            var witness = new MissingStory(world).WitnessRole;
            for (int i = 0; !world.PlayerInventory.IsFull; i++)
                world.PlayerInventory.TryAdd(new InventoryItem(new ItemId(7000UL + (ulong)i), "stone_" + i, "Stone " + i, 1));
            EnterTheDelve(adapter, world);
            adapter.LootDungeonChest();
            Assert.That(world.MainQuest.Act, Is.EqualTo(2), "words on copper weigh nothing");
            Assert.That(adapter.ReadDelveChest().Sword, Is.True, "the sword waits for a free hand");
            Travel(adapter, world, home);

            // Both who know something are dead before anybody asked them.
            foreach (var role in new[] { NpcRole.Sage, witness }) Hurt(Resident(adapter, world, role), 0);
            adapter = Reload(adapter, out world);
            AssertGuided(adapter, "neighbour");
            var neighbour = world.Actors.Get(Residents.BodyOf(world.NpcSeeds.First(n => n.Home.Value == home
                && n.Role == NpcRole.Farmer && world.Actors.Get(Residents.BodyOf(n.Id)).IsAlive).Id));
            Ask(adapter, neighbour.Id, Sage);
            Assert.That(world.MainQuest.Act, Is.EqualTo(3));
            Assert.That(Offers(adapter, neighbour.Id, Oath), Is.False, "nobody has heard of an oath yet");

            // The seal itself says the rest.
            EnterTheDelve(adapter, world);
            Assert.That(adapter.TryOpenDelveDoor(), Is.False);
            adapter.ReadDelveSeal();
            Assert.That(world.MainQuest.HeardWitness, Is.True);
            world.PlayerInventory.TryRemove("stone_0", 1);
            Assert.That(adapter.TryPickUpDelveKey(out var line), Is.True, line);
            adapter = Reload(adapter, out world);
            Travel(adapter, world, home);
            Assert.That(Offers(adapter, neighbour.Id, Oath), Is.True);
            Ask(adapter, neighbour.Id, Oath);
            Travel(adapter, world, delve);
            Assert.That(adapter.TryOpenDelveDoor(), Is.True);
            Travel(adapter, world, home);
            Assert.That(world.MainQuest.ReturnedHome, Is.True);
            Assert.That(adapter.LatestStory, Does.Contain("The sage did not live to see it."));
        }

        [Test]
        public void AnotherPast_IsAnotherStory_FromTheFirstWordToTheLast()
        {
            string Tell(string winter, uint seed, out string kin)
            {
                var adapter = Begin(out var world, winter, seed);
                kin = new MissingStory(world).Kin;
                string opening = adapter.LatestStory;
                var witness = IdOf(adapter, world, new MissingStory(world).WitnessRole);
                string welcome = adapter.GetDialogSource(witness).GetCurrentLine();
                adapter.EndConversation();
                Assert.That(welcome, Does.Contain("Cinder Vey").And.Contain(new MissingStory(world).Lost), "they know you");
                adapter = ReadTheCopper(adapter, out world);
                FellTheWarden(adapter, world);
                Travel(adapter, world, world.Overland.Settlements.First(s => s.Id.Value != adapter.CurrentSettlementKey).Id.Value);
                TestContext.WriteLine($"--- winter {winter}, seed {seed}, {kin}, {new MissingStory(world).WitnessRole}\n{welcome}\n{new MissingStory(world).Clue()}\n{adapter.LatestStory}");
                return opening + welcome + adapter.LatestStory;
            }

            string one = Tell("a", 7u, out var kin), again = Tell("a", 7u, out _), other = Tell("c", 7u, out var otherKin);
            Assert.That(again, Is.EqualTo(one), "the same past tells the same story");
            Assert.That(otherKin, Is.Not.EqualTo(kin));
            Assert.That(other, Is.Not.EqualTo(one));
        }

        [Test]
        public void AModel_WordsTheReason_OnlyInTime_AndOnlyWithinTheFacts()
        {
            const string Good = "The wells had turned bitter overnight.";
            foreach (var (reply, late, taken) in new[] { (Good, false, true), (Good, true, false), ("The key lies behind the third door.", false, false) })
            {
                ForgeLocator.Clear();
                _router = new Router { Reply = request => request.RecentTurns[0].Contains("sent") ? reply : string.Empty };
                if (late) _router.Gate.Reset();
                ForgeLocator.Register(null, null, _router);
                var adapter = Begin(out var world);
                var witness = IdOf(adapter, world, new MissingStory(world).WitnessRole);
                void Drain(int times)
                {
                    for (int i = 0; i < times && !(taken && world.MainQuest.Reason == Good); i++)
                    {
                        adapter.AdvanceTick(adapter.TickIndex);
                        Thread.Sleep(5);
                    }
                }
                if (!late) Drain(taken ? 1000 : 60);
                string told = Ask(adapter, witness, Witness);
                _router.Gate.Set();
                Drain(60);
                Assert.That(told.Contains(Good), Is.EqualTo(taken), reply);
                Assert.That(world.MainQuest.Reason, taken ? Is.EqualTo(Good) : Is.Not.EqualTo(reply));
                Assert.That(told, Does.Contain(world.MainQuest.Reason), "what was told stays true");
            }
        }
    }
}
#endif
