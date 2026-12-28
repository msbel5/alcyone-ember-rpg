#if UNITY_EDITOR
using System;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>FRP-48: the last meeting of the large world. It opens once, whatever was done there before, it has two ways out of it, and
    /// each of them is paid for, told and kept once.</summary>
    public sealed class LastWatchTests
    {
        private const string Read = "Will you read this copper inscription?", Scratched = "What did the scratched line on the copper say?";

        [TearDown]
        public void TearDown() => RuntimeMainQuestMirror.FinaleRequested = false;

        private static ActorRecord Warden(WorldState world)
            => world.Actors.TryGet(Residents.BodyOf(DelveDwellers.At(world.MainQuest.FinalDelveId, DelveDwellers.WardenSlot)), out var warden) ? warden : null;

        // The whole delve as the scene fills it, the one behind the seal too.
        private static DelveGround Enter(DomainSimulationAdapter adapter, WorldState world)
        {
            var ground = EnterTheDelve(adapter, world);
            var (x, z) = ground.ToTown(ground.Warden);
            adapter.EnsureDungeonDwellers(Array.Empty<UnityEngine.Vector3>(), new UnityEngine.Vector3(x, 0f, z), RuntimeDungeonArchetype.For(unchecked((int)ground.Seed)).Name);
            return ground;
        }

        private static void StandAtTheSeal(DomainSimulationAdapter adapter, DelveGround ground)
        {
            var door = ground.Passages.First(passage => passage.Sealed);
            var last = ground.Middle(ground.Last);
            // Two metres before it, on the side one comes from.
            var at = door.Deeper ? (door.X, door.Z + Math.Sign(door.Z - last.Z) * 1.6f) : (door.X + Math.Sign(door.X - last.X) * 1.6f, door.Z);
            var (x, z) = ground.ToTown(at);
            adapter.StandAt(x, z);
        }

        // Three pieces of copper from three delves nobody needs to see again.
        private static void GatherTheCopper(WorldState world)
        {
            for (ulong delve = 1001UL; world.MainQuest.Act == 1; delve++) world.MainQuest.TryFindInscription(delve, out _);
        }

        // Goes to whom the tracker names and has it read. Gives back the one who read it.
        private static NpcSeedRecord HaveItRead(DomainSimulationAdapter adapter, WorldState world)
        {
            var way = adapter.ReadQuestGuidance();
            Assert.That(way.Step, Is.EqualTo("Read the inscription"));
            if (way.Place != 0UL) Travel(adapter, world, way.Place);
            string name = adapter.ReadQuestGuidance().TargetName;
            var reader = world.NpcSeeds.First(npc => npc.Name == name && npc.Home.Value == adapter.CurrentSettlementKey);
            Pick(adapter, reader, Read);
            Assert.That(world.MainQuest.Act, Is.EqualTo(3));
            return reader;
        }

        private static string Pick(DomainSimulationAdapter adapter, NpcSeedRecord who, string sentence)
        {
            var talk = adapter.GetDialogSource(Residents.BodyOf(who.Id));
            string topic = Option(talk, sentence);
            Assert.That(topic, Is.Not.Null, $"nobody offers '{sentence}': {string.Join(" | ", talk.GetTopics().Select(talk.GetTopicLabel))}");
            talk.SelectTopic(topic);
            string line = talk.GetCurrentLine();
            adapter.EndConversation();
            return line;
        }

        private static DeedResult AtTheSeal(DomainSimulationAdapter adapter, Deed verb, bool agreed = false) => adapter.Do(new DeedCommand(verb, SealRules.IdOf(adapter.CurrentSettlementKey), agreed: agreed));

        private static void Befriend(WorldState world, NpcSeedRecord whose)
            => world.NpcMemory.GetOrCreate(Residents.BodyOf(whose.Id)).RecordEvent(new EmberCrpg.Domain.Memory.InteractionEvent(world.Time, PaidWork.Memory, Player(world).Id, "brought my goat home", "Stray", 12, default));

        /// <summary>END-01.</summary>
        [Test]
        public void HoweverOneComesToIt_ThereIsOneLastFight_AndOneEnd(
            [Values("never been there", "it fell too early", "one ran from it", "it was only hurt", "an old third act")] string before, [Values(true, false)] bool byTheBlade)
        {
            var adapter = EmberStoryTests.Large(out var world);
            ulong last = world.MainQuest.FinalDelveId;
            int others = 0;
            if (before != "never been there")
            {
                Enter(adapter, world);
                Assert.That(Warden(world).Vitals.Health.Max, Is.LessThan(60), "in the first two acts it is one of many");
                Assert.That(adapter.TryPickUpDelveKey(out string key), Is.True, key);
                Assert.That(adapter.TryOpenDelveDoor(), Is.True);
                if (before == "it fell too early" || before == "an old third act") foreach (var foe in Dwellers(world, last)) Hurt(foe, 0);
                if (before == "it was only hurt") Hurt(Warden(world), 3);
                others = Dwellers(world, last).Count(foe => foe.IsAlive && foe != Warden(world));
            }
            GatherTheCopper(world);
            if (before == "an old third act") world.MainQuest.Act = 3; // as version 6 left it, with everything as it was
            else HaveItRead(adapter, world);

            for (int opened = 0; opened < 2; opened++) adapter = Reload(adapter, out world);
            string story = string.Join("\n", world.MainQuest.Story.Select(entry => entry.Text));
            Assert.That(world.MainQuest.Story.Count(entry => entry.Text.Contains("the key hangs where it hung")), Is.EqualTo(before == "never been there" ? 0 : 1), story);
            Assert.That(DelveSiteRules.Read(world, last).DoorOpen, Is.False, "it is behind a shut seal, whatever was open");
            var journal = ((IJournalSource)adapter).GetChapters()[0].Entries[0].Body;
            TestContext.WriteLine(journal);
            foreach (string part in new[] { NameOf(world, last), "stronger than anything you have met", "The last line is scratched out", "Next: " }) Assert.That(journal, Does.Contain(part));

            var ground = Enter(adapter, world);
            Assert.That(Warden(world).Vitals.Health, Is.EqualTo(new VitalStat(DelveSiteRules.LastWardenHealth, DelveSiteRules.LastWardenHealth)));
            Assert.That(Dwellers(world, last).Count(foe => foe.IsAlive && foe != Warden(world)), before == "never been there" ? Is.GreaterThanOrEqualTo(0) : Is.EqualTo(others), "nobody else has risen or gone");
            StandAtTheSeal(adapter, ground);
            for (float now = 1f; now < 20f; now += 0.25f) { adapter.TickHostileAi(now); adapter.TickWorldEncounter(now); }
            Assert.That(Player(world).Vitals.Health.Current, Is.EqualTo(Player(world).Vitals.Health.Max), "nothing comes through a shut door");

            if (byTheBlade)
            {
                Assert.That(adapter.TryPickUpDelveKey(out string key), Is.True, key);
                StandAtTheSeal(adapter, ground);
                Assert.That(AtTheSeal(adapter, Deed.Unlock).Reason, Is.EqualTo("consent"));
                Assert.That(AtTheSeal(adapter, Deed.Unlock, agreed: true).Done, Is.True);
                // Struck, left alone and met again after a load: its wounds are its own.
                Hurt(Warden(world), 120);
                Walk(adapter, ground.ToTown(ground.Middle(ground.First)));
                adapter = Reload(adapter, out world);
                Enter(adapter, world);
                Assert.That((Warden(world).Vitals.Health.Current, DelveSiteRules.Read(world, last).DoorOpen), Is.EqualTo((120, true)), "a fight that is under way is not begun anew");
                Strike(adapter, world, ground);
            }
            else
            {
                world.MainQuest.HeardWitness = true;
                Assert.That(AtTheSeal(adapter, Deed.Give, agreed: true).Done, Is.True);
            }
            Assert.That((world.MainQuest.Act, world.MainQuest.KeptPact, RuntimeMainQuestMirror.FinaleRequested), Is.EqualTo((4, !byTheBlade, true)));
            int told = world.MainQuest.Story.Count, gold = world.PlayerGold, most = Player(world).Vitals.Health.Max;
            TestContext.WriteLine(adapter.LatestStory);
            adapter = Reload(adapter, out world);
            Enter(adapter, world);
            for (float now = 1f; now < 5f; now += 0.25f) { adapter.TickHostileAi(now); adapter.TickWorldEncounter(now); }
            Assert.That((world.MainQuest.Story.Count, world.PlayerGold, Player(world).Vitals.Health.Max, world.MainQuest.Act, RuntimeMainQuestMirror.FinaleRequested), Is.EqualTo((told, gold, most, 4, false)), "it ended once");
            Assert.That(Warden(world)?.IsAlive ?? false, Is.False);
        }

        private static System.Collections.Generic.List<ActorRecord> Dwellers(WorldState world, ulong delve)
            => world.NpcSeeds.Where(seed => seed.Home.Value == delve && seed.Role == NpcRole.Outlaw && world.Actors.Contains(Residents.BodyOf(seed.Id))).Select(seed => world.Actors.Get(Residents.BodyOf(seed.Id))).ToList();

        private static void Strike(DomainSimulationAdapter adapter, WorldState world, DelveGround ground)
        {
            Walk(adapter, ground.ToTown(ground.Warden));
            var warden = Warden(world);
            Hurt(warden, 1);
            for (int i = 0; i < 100 && warden.IsAlive; i++)
            {
                warden.MoveTo(Body(adapter, world).Translate(1, 0));
                adapter.StrikeAimed(warden.Id, 10);
            }
            Assert.That(warden.IsAlive, Is.False);
        }

        /// <summary>END-03: who tells the line, what it costs, and that neither a question nor a second thought costs anything.</summary>
        [Test]
        public void TheOtherWay_IsToldToWhomTheTownTrusts_AndPaidOnce_AfterAYes()
        {
            var adapter = EmberStoryTests.Large(out var world);
            GatherTheCopper(world);
            var reader = HaveItRead(adapter, world);
            Assert.That(Pick(adapter, reader, "What did the copper say about the ember?"), Does.Contain("The last line is scratched out."));
            string refused = Pick(adapter, reader, Scratched);
            TestContext.WriteLine(refused);
            Assert.That(refused, Does.Contain("I do not know you").And.Contain("Do something for somebody here in"));
            Assert.That(world.MainQuest.HeardWitness, Is.False);

            var ground = Enter(adapter, world);
            StandAtTheSeal(adapter, ground);
            var page = adapter.ReadThing(SealRules.IdOf(adapter.CurrentSettlementKey));
            foreach (var row in page.Deeds) TestContext.WriteLine($"[{(row.Possible ? "x" : " ")}] {row.Label}: {row.Note}");
            Assert.That(page.Deeds.Select(row => (row.Wish.Verb, row.Possible)), Is.EqualTo(new[] { (Deed.Look, true), (Deed.Unlock, false), (Deed.Give, false) }));
            Assert.That(page.Deeds[2].Note, Does.Contain("Whoever reads old script may know what it said"));
            Assert.That(AtTheSeal(adapter, Deed.Give, agreed: true).Done, Is.False, "nobody offers what they have not heard of");

            // Something done for a neighbour of the reader, and a fine in between.
            Travel(adapter, world, reader.Home.Value);
            var neighbour = world.NpcSeeds.First(npc => npc.Home.Equals(reader.Home) && !npc.Id.Equals(reader.Id) && !TownFolk.IsFolk(npc.Id) && world.Actors.Contains(Residents.BodyOf(npc.Id)));
            Befriend(world, neighbour);
            world.PlayerBountyGold = 40;
            Assert.That(Pick(adapter, reader, Scratched), Does.Contain("the watch wants 40 gold"));
            world.PlayerBountyGold = 0;
            string line = Pick(adapter, reader, Scratched);
            TestContext.WriteLine(line);
            Assert.That(line, Does.Contain($"{neighbour.Name} told me that you brought their goat home").And.Contain("a part of their own life in the stone"));
            Assert.That(world.MainQuest.HeardWitness, Is.True);
            adapter = Reload(adapter, out world);
            Assert.That(world.MainQuest.Reason, Does.Contain(neighbour.Name).And.Contain(reader.Name));

            ground = Enter(adapter, world);
            StandAtTheSeal(adapter, ground);
            var player = Player(world);
            int most = player.Vitals.Health.Max, price = most / 5, gold = world.PlayerGold, xp = world.PlayerXp;
            foreach (string asked in new[] { "What does it cost to leave a part of my life in the stone?", "What do I know of the Warden?", "Would it be wise to give my life?" })
            {
                adapter.ConsultFate(asked);
            }
            var warned = AtTheSeal(adapter, Deed.Give);
            TestContext.WriteLine(warned.Text);
            Assert.That((warned.Reason, warned.Text.Contains($"leave {price} of your {most} health"), warned.Text.Contains($"more than {most - price}")), Is.EqualTo(("consent", true, true)));
            Assert.That((player.Vitals.Health.Max, world.MainQuest.Act, world.MainQuest.LifeGiven, Warden(world).IsAlive), Is.EqualTo((most, 3, 0, true)), "a question and a second thought cost nothing");

            Assert.That(AtTheSeal(adapter, Deed.Give, agreed: true).Done, Is.True);
            Assert.That((player.Vitals.Health.Max, player.Vitals.Health.Current, world.MainQuest.Act, world.MainQuest.LifeGiven), Is.EqualTo((most - price, most - price, 4, price)));
            Assert.That((world.PlayerGold, world.PlayerXp, world.MainQuest.NightsOwed, Warden(world)), Is.EqualTo((gold, xp, 0, (ActorRecord)null)), "no spoils, no watch to keep, nobody to fight");
            Assert.That(DelveSiteRules.Read(world, adapter.CurrentSettlementKey).DoorOpen, Is.True);
            Assert.That(adapter.LatestStory, Does.Contain("has its rest").And.Contain(neighbour.Name).And.Contain($"{price} of your health"));
            Assert.That(AtTheSeal(adapter, Deed.Give, agreed: true).Done, Is.False, "nobody pays twice");
            adapter = Reload(adapter, out world);
            Assert.That((Player(world).Vitals.Health.Max, world.MainQuest.LifeGiven, world.MainQuest.KeptPact), Is.EqualTo((most - price, price, true)));

            // Whoever told the line hears how it ended, keeps it, and the town talks.
            Travel(adapter, world, reader.Home.Value);
            string answer = Pick(adapter, reader, "The Warden has its rest.");
            TestContext.WriteLine(answer);
            Assert.That(answer, Does.StartWith("So it was true"));
            var talk = adapter.GetDialogSource(Residents.BodyOf(reader.Id));
            Assert.That(Option(talk, "The Warden has its rest."), Is.Null, "told once");
            adapter.EndConversation();
            for (int minute = 0; minute < 130; minute++) adapter.AdvanceTick(adapter.TickIndex + 1);
            Assert.That(world.Rumors.Select(rumour => rumour.Text), Has.Some.Contains("has lain down"));
            Assert.That(NpcLocalVoice.Recall(world, Residents.BodyOf(reader.Id)), Does.Contain("you gave a part of your own life so that the Warden could rest"));
        }

        /// <summary>The words of a player do what the page does, and no more.</summary>
        [Test]
        public void InWords_ItIsOfferedFirst_AndDoneOnlyWithAnyway()
        {
            var adapter = EmberStoryTests.Large(out var world);
            GatherTheCopper(world);
            adapter.ProofConsultSage();
            world.MainQuest.HeardWitness = true;
            var ground = Enter(adapter, world);
            StandAtTheSeal(adapter, ground);
            int most = Player(world).Vitals.Health.Max;
            Assert.That(adapter.ConsultFate("I look at the sealed door"), Does.Contain("turns over behind the stone"));
            Assert.That(adapter.ConsultFate("I unlock the sealed door"), Does.Contain("no key"));
            string told = adapter.ConsultFate("I leave a part of my life in the stone");
            TestContext.WriteLine(told);
            Assert.That((told.Contains("anyway"), Player(world).Vitals.Health.Max), Is.EqualTo((true, most)));
            adapter.ConsultFate("I leave a part of my life in the stone anyway");
            Assert.That((Player(world).Vitals.Health.Max, world.MainQuest.Act), Is.EqualTo((most - most / 5, 4)));
        }

        /// <summary>The end that was fought for knows whether there was another, and nothing is taken for the one that was not chosen.</summary>
        [Test]
        public void WhoeverFights_KeepsTheirHealth_AndIsToldWhatTheyKnew([Values(true, false)] bool knew)
        {
            var adapter = EmberStoryTests.Large(out var world);
            GatherTheCopper(world);
            var reader = HaveItRead(adapter, world);
            world.MainQuest.HeardWitness = knew;
            var ground = Enter(adapter, world);
            Assert.That(adapter.TryPickUpDelveKey(out string key), Is.True, key);
            StandAtTheSeal(adapter, ground);
            Assert.That(AtTheSeal(adapter, Deed.Unlock, agreed: true).Done, Is.True);
            Assert.That(adapter.ReadThing(SealRules.IdOf(adapter.CurrentSettlementKey)), Is.Null, "with the door open there is nothing left to choose");
            Assert.That(AtTheSeal(adapter, Deed.Give, agreed: true).Done, Is.False, "one does not pay for both");
            int most = Player(world).Vitals.Health.Max, gold = world.PlayerGold;
            Strike(adapter, world, ground);
            Assert.That((Player(world).Vitals.Health.Max, world.MainQuest.LifeGiven), Is.EqualTo((most, 0)));
            Assert.That(world.PlayerGold - gold, Is.GreaterThanOrEqualTo(25), "a fight has its spoils");
            Assert.That(adapter.LatestStory, Does.Contain("falls").And.Contain(knew ? "You knew of another way" : "You never learned what the last line"));
            Travel(adapter, world, reader.Home.Value);
            Assert.That(Pick(adapter, reader, "The Warden is dead."), Does.Contain(knew ? "still you took the blade" : "you never asked me about"));
        }

        /// <summary>The short adventure keeps its own seal, its own Warden and its own two ends.</summary>
        [Test]
        public void TheShortAdventure_KnowsNothingOfIt()
        {
            var adapter = Begin(out var world);
            world.MainQuest.Act = 3;
            world.MainQuest.HeardWitness = true;
            var ground = EnterTheDelve(adapter, world);
            StandAtTheSeal(adapter, ground);
            Assert.That((adapter.SealWaits, LastWatch.IsAt(world, adapter.CurrentSettlementKey), adapter.ReadThing(SealRules.IdOf(adapter.CurrentSettlementKey))), Is.EqualTo((false, false, (ThingPage)null)));
            Assert.That(LastWatch.Rouse(world), Is.Null);
            Assert.That(adapter.TryPickUpDelveKey(out string key), Is.True, key);
            Assert.That(adapter.TryOpenDelveDoor(), Is.True);
            Assert.That(Warden(world).Vitals.Health.Max, Is.EqualTo(DelveSiteRules.WardenHealth));
            Assert.That(((IWorldNavigability)world).IsWalkable(ground.Cell(adapter.BillboardOriginCell(), ground.Middle(ground.Last))), Is.True, "its room has no pillar");
        }
    }
}
#endif
