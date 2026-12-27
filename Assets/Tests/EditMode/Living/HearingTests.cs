#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>FRP-44 HEAR-01 and HEAR-02: who hears the player in the world, how much of it, and what comes of it.</summary>
    public sealed class HearingTests
    {
        private static void Put(ActorRecord actor, GridPosition at)
        {
            actor.ApplyActionState(default);
            actor.MoveTo(at);
        }

        // The player before the inn, somebody beside them in the street, the keeper in the taproom and a third upstairs.
        private static (ActorRecord Street, ActorRecord Below, ActorRecord Above) Stage(DomainSimulationAdapter adapter, WorldState world)
        {
            var town = adapter.Town;
            int inn = town.Plan.Tavern;
            var door = town.Plan.Doorstep(inn);
            foreach (var actor in world.Actors.Records.Where(actor => actor.Role != ActorRole.Player)) Put(actor, town.Centre.Translate(60, 60));
            var people = world.Actors.Records.Where(actor => actor.Role == ActorRole.Talker && Residents.SeedOf(world, actor.Id) is { Role: not NpcRole.Innkeeper }).Take(2).ToList();
            var keeper = Resident(adapter, world, NpcRole.Innkeeper);
            Put(people[0], town.Centre.Plus(town.Plan.Free(door.Translate(1, 1))));
            Put(keeper, town.Centre.Plus(town.Plan.Room(inn)[0]));
            Put(people[1], town.Centre.Plus(town.Plan.Room(town.Plan.UpperOf(inn))[0]));
            adapter.StandAt(door.X, door.Y);
            world.Fixtures.Touch(TownThings.DoorOf(town, inn)).Open = false;
            return (people[0], keeper, people[1]);
        }

        [Test]
        public void TheSameSentence_ReachesEachEarDifferently()
        {
            var adapter = Begin(out var world);
            var (street, below, above) = Stage(adapter, world);
            var door = world.Fixtures.Find(TownThings.DoorOf(adapter.Town, adapter.Town.Plan.Tavern));
            var from = adapter.Hands.Cell;
            Heard Ear(ActorRecord who, Loudness loud) => Hearing.Of(world, adapter.Town, from, loud, who);
            string Row(string what) => what + ": " + string.Join(" | ", new[] { Loudness.Whisper, Loudness.Speak, Loudness.Call }.Select(loud => $"{loud} street {Ear(street, loud)}, taproom {Ear(below, loud)}, upstairs {Ear(above, loud)}"));
            TestContext.WriteLine(Row("door shut"));
            Assert.That((Ear(street, Loudness.Whisper), Ear(below, Loudness.Whisper), Ear(above, Loudness.Whisper)), Is.EqualTo((Heard.EveryWord, Heard.Nothing, Heard.Nothing)));
            Assert.That((Ear(street, Loudness.Speak), Ear(below, Loudness.Speak)), Is.EqualTo((Heard.EveryWord, Heard.AVoice)), "a voice through a shut door, and no words");
            Assert.That(Ear(above, Loudness.Speak), Is.LessThan(Heard.SomeWords));
            Assert.That(Ear(below, Loudness.Call), Is.GreaterThanOrEqualTo(Heard.SomeWords));
            door.Open = true;
            TestContext.WriteLine(Row("door open"));
            Assert.That(Ear(below, Loudness.Speak), Is.GreaterThan(Heard.AVoice), "through the open door the words come in");
            Assert.That(Ear(below, Loudness.Call), Is.EqualTo(Heard.EveryWord));
            Assert.That(Ear(above, Loudness.Call), Is.LessThan(Ear(below, Loudness.Call)), "upstairs less of it arrives");

            // Asleep they hear a voice at most, and in the rain everybody hears less.
            below.ApplyActionState(ActorActionState.ForIntent(ActorIntent.Rest).Start(ActorActionType.Sleep, default, ItemId.Empty, default, world.Time.TotalMinutes, ActionInterruptPolicy.Interruptible));
            Assert.That(Ear(below, Loudness.Call), Is.LessThanOrEqualTo(Heard.AVoice));
            Assert.That(Hearing.Of(world, adapter.Town, from, Loudness.Whisper, street, noise: 2), Is.LessThan(Heard.EveryWord));
        }

        [Test]
        public void NobodyKnowsMoreThanTheyHeard_AndTheTableIsPrivate()
        {
            var adapter = Begin(out var world);
            var (street, below, above) = Stage(adapter, world);
            IEnumerable<string> Remembers(ActorRecord who) => world.NpcMemory.TryGet(who.Id, out var memory) ? memory.Events.Where(row => row.EventType == PublicSpeech.Memory).Select(row => (row.ActorSeen.IsEmpty ? "somebody" : "the player") + " of " + row.SubjectId) : new string[0];
            const string secret = "I know where the lantern of the temple is hidden, behind the third stone.";
            adapter.ConsultFate(secret);
            Assert.That(world.Actors.Records.SelectMany(Remembers), Is.Empty, "what the Dungeon Master is told, the town does not hear");
            Assert.That(world.SpokenAloud, Is.Zero);

            var said = adapter.SayAloud(secret, Loudness.Speak);
            Assert.That((said.Number, said.About, said.Addressed), Is.EqualTo((1L, "a lantern", street)));
            Assert.That(said.OpensATalk, Is.True, "they stand beside each other");
            Assert.That(Remembers(street), Is.EqualTo(new[] { "the player of a lantern" }));
            Assert.That(Remembers(below), Is.Empty, "a voice through the door tells nobody what it was about");
            Assert.That(world.NpcMemory.TryGet(street.Id, out var known) && known.Events.All(row => !row.SubjectId.Contains("third stone")), Is.True, "the words themselves are kept nowhere");
            Assert.That(adapter.ExportStateJson(), Does.Not.Contain("third stone"));
            Assert.That(NpcMemoryLlmEnvelope.SpokenMemory(world, street.Id), Has.Some.Contains("You heard the traveller speak aloud of a lantern"));
            Assert.That(adapter.TryReadActor(street.Id, out var view) && view.Activity == "listens", Is.True, "and one sees them listen");

            // Once more after a load it is another event and not the same one again.
            adapter = Reload(adapter, out world);
            Assert.That(world.SpokenAloud, Is.EqualTo(1L));
        }

        [Test]
        public void SomebodyIsCalledByTradeOrName_AndAnswersFromWhereTheyStand()
        {
            var adapter = Begin(out var world);
            var (street, below, above) = Stage(adapter, world);
            world.Fixtures.Find(TownThings.DoorOf(adapter.Town, adapter.Town.Plan.Tavern)).Open = true;
            var said = adapter.SayAloud("Innkeeper! Is there a bed for tonight?", Loudness.Call);
            Assert.That((said.Addressed, said.OpensATalk, said.About), Is.EqualTo((below, false, "a bed")), "not whoever stands nearest");
            Assert.That(said.Answer, Is.Not.Empty);
            string first = street.Name.Split(' ')[0];
            Assert.That(adapter.SayAloud($"{first}, a word with you.", Loudness.Speak).Addressed, Is.EqualTo(street));
            Assert.That(adapter.SayAloud($"Has anybody seen {below.Name.Split(' ')[0]}?", Loudness.Whisper).Addressed, Is.EqualTo(street), "who is not in earshot is not meant");
        }

        /// <summary>The body of somebody who walks is some steps behind their cell. A guard on patrol was spoken to face to face and had only caught half of it.</summary>
        [Test]
        public void WhoeverStandsBeforeThePlayer_HearsEveryWord_HoweverFarTheirOwnWayHasGone()
        {
            var adapter = Begin(out var world);
            var (street, _, _) = Stage(adapter, world);
            Put(street, street.Position.Translate(8, 0));
            Utterance Said(ActorId faced = default) => adapter.SayAloud("Is the watch still taking volunteers?", Loudness.Speak, faced);
            Assert.That(Said().OpensATalk, Is.False, "nobody talks across the square");
            var said = Said(street.Id);
            Assert.That((said.Addressed, said.OpensATalk, said.Listeners.Count(row => row.Who == street)), Is.EqualTo((street, true, 1)));
            street.ApplyActionState(ActorActionState.ForIntent(ActorIntent.Rest).Start(ActorActionType.Sleep, default, ItemId.Empty, default, world.Time.TotalMinutes, ActionInterruptPolicy.Interruptible));
            Assert.That(Said(street.Id).OpensATalk, Is.False, "in their sleep they answer nobody");
        }

        /// <summary>Three steps off, in the rain and in the middle of people, one still understands who speaks to one.</summary>
        [Test]
        public void RainAndACrowd_DoNotMakeSomebodyDeaf()
        {
            var adapter = Begin(out var world);
            Stage(adapter, world);
            var town = adapter.Town;
            var here = town.Centre.Plus(town.Plan.Free(new GridPosition(-3, -3)));
            var people = world.Actors.Records.Where(actor => actor.Role != ActorRole.Player && actor.IsAlive).Take(8).ToList();
            foreach (var person in people) Put(person, here.Translate(3, 0));
            Assert.That(Hearing.Around(world, town, here, Loudness.Speak, null, rains: true).Select(row => row.Level), Is.All.EqualTo(Heard.EveryWord));
            foreach (var person in people) Put(person, here.Translate(6, 0));
            Assert.That(Hearing.Around(world, town, here, Loudness.Speak, null, rains: true).Select(row => row.Level), Is.All.EqualTo(Heard.SomeWords), "and farther off the rain takes a part");
        }

        [Test]
        public void TwentyPeopleRound_AndOneSentence()
        {
            var adapter = Quest.EmberStoryTests.Large(out var world); // the small world has sixteen people in all
            var town = adapter.Town;
            foreach (var actor in world.Actors.Records.Where(actor => actor.Role != ActorRole.Player)) Put(actor, town.Centre.Translate(60, 60));
            var square = town.Plan.Free(new GridPosition(-3, -3));
            adapter.StandAt(square.X, square.Y);
            var crowd = world.Actors.Records.Where(actor => actor.Role != ActorRole.Player && actor.Role != ActorRole.Enemy && Residents.SeedOf(world, actor.Id)?.Home.Value == adapter.CurrentSettlementKey).Take(20).ToList();
            for (int i = 0; i < crowd.Count; i++) Put(crowd[i], town.Centre.Plus(town.Plan.Free(square.Translate(i % 5 - 2, i / 5 + 1))));
            int bounty = world.PlayerBountyGold;
            var said = adapter.SayAloud("Is the watch still taking volunteers?", Loudness.Speak);
            Assert.That((crowd.Count, said.Listeners.Count), Is.EqualTo((20, 20)));
            int texts = (said.OpensATalk ? 1 : 0) + (said.Answer != null ? 1 : 0) + (said.Aside != null ? 1 : 0);
            Assert.That(texts, Is.InRange(1, 2), "one answers, and one other at most has something to say");
            Assert.That(said.Bystander, Is.Not.EqualTo(said.Addressed));
            Assert.That(world.PlayerBountyGold, Is.EqualTo(bounty));
            foreach (var row in said.Listeners.Where(row => row.Level >= Heard.SomeWords))
                Assert.That(world.NpcMemory.TryGet(row.Who.Id, out var memory) ? memory.Events.Count(fact => fact.EventType == PublicSpeech.Memory) : 0, Is.EqualTo(1), row.Who.Name);
            TestContext.WriteLine($"{crowd.Count} people, {said.Listeners.Count} heard it: " + string.Join(", ", said.Listeners.GroupBy(row => row.Level).Select(group => $"{group.Key} {group.Count()}")) + $". {texts} said something.");
        }
    }
}
#endif
