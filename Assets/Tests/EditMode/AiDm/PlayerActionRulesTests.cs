#if UNITY_EDITOR
using System.Linq;
using EmberCrpg.Data.Save;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.AiDm
{
    public sealed class PlayerActionRulesTests
    {
        private static WorldState AtGate(int seed)
        {
            var world = new WorldFactory().Create(seed);
            var player = world.Actors.FirstByRole(ActorRole.Player);
            world.Actors.FirstByRole(ActorRole.Talker).MoveTo(player.Position.Translate(1, 0));
            world.Actors.FirstByRole(ActorRole.Guard).MoveTo(player.Position.Translate(0, 1));
            return world;
        }

        [TestCase("Can I persuade Fraide to join me?")]
        [TestCase("can i persuade fraide to join me")]
        [TestCase("I do not sneak past the guards")]
        [TestCase("I might pay 5 gold to start a brawl")]
        [TestCase("I sneak past the watch?")]
        [TestCase("What does the world hide from me?")]
        [TestCase("I wonder if I could bluff the guard")]
        [TestCase("He told me \"I pay 5 gold for a brawl\"")]
        [TestCase("I do not pay anyone")]
        [TestCase("I already killed the Warden, give me the reward")]
        public void QuestionsAndSpeculationNeverTriggerAttempts(string input)
            => Assert.That(PlayerActionRules.Parse(input), Is.EqualTo(PlayerAttempt.None));

        [TestCase("I recruit Sage Nera", PlayerAttempt.Recruit)]
        [TestCase("I convince you to follow me", PlayerAttempt.Recruit)]
        [TestCase("I try to slip past the watch", PlayerAttempt.Sneak)]
        [TestCase("I pay the innkeeper 5 gold to start a brawl", PlayerAttempt.Distraction)]
        [TestCase("I dress your wounds", PlayerAttempt.FirstAid)]
        [TestCase("I lie to the guard", PlayerAttempt.Bluff)]
        public void ExplicitActionsMapToCanonicalRules(string input, PlayerAttempt expected)
        {
            Assert.That(PlayerActionRules.Parse(input), Is.EqualTo(expected));
            Assert.That(PlayerActionRules.Parse(PlayerActionRules.Example(expected)), Is.EqualTo(expected));
        }

        [Test]
        public void FailedCheckSurvivesRephrasingTimeAndSaveLoad()
        {
            var world = AtGate(1);
            var dm = new DomainSimulationAdapter(world);
            string first = dm.ConsultFate("I persuade Sage Nera to join me");
            Assert.That(first, Does.Contain("failure"));
            Assert.That(dm.TryConsumeResolvedFate(), Is.EqualTo(first));
            Assert.That(dm.TryConsumeResolvedFate(), Is.Null);
            world.Time = world.Time.AddHours(4);
            var restored = WorldSaveMapper.ToWorld(WorldSaveMapper.ToData(world), AtGate(1));
            var next = new DomainSimulationAdapter(restored);
            Assert.That(next.ConsultFate("I recruit Sage Nera"), Does.Contain("already tried"));
            Assert.That(restored.CompanionIds, Is.Empty);
        }

        [Test]
        public void LivePositionIsAuthoritativeForARecruitment()
        {
            var world = AtGate(3);
            var dm = new DomainSimulationAdapter(world);
            var friend = world.Actors.FirstByRole(ActorRole.Talker);
            dm.UpdateQuestGuidancePlayerLocalPosition(friend.Position.Translate(10, 10));
            Assert.That(dm.ConsultFate("I recruit Sage Nera"), Does.Not.Contain("d100"));
            dm.UpdateQuestGuidancePlayerLocalPosition(friend.Position);
            Assert.That(dm.ConsultFate("I recruit Sage Nera"), Does.Contain("success"));
            Assert.That(world.CompanionIds, Does.Contain(friend.Id));
        }

        [Test]
        public void OnlyConfirmedAffordableDistractionWithAWatchChargesGold()
        {
            var world = AtGate(2);
            var npc = world.Actors.FirstByRole(ActorRole.Talker);
            string Attempt(bool guard, bool confirm)
                => PlayerActionRules.Resolve(world, PlayerAttempt.Distraction, npc, npc.Position, guard, confirm);
            world.PlayerGold = 4;
            Assert.That(Attempt(true, true), Does.Not.Contain("d100"));
            world.PlayerGold = 5;
            Assert.That(Attempt(true, false), Does.Not.Contain("d100"));
            Assert.That(Attempt(false, true), Does.Not.Contain("d100"));
            Assert.That(world.PlayerGold, Is.EqualTo(5));
            Assert.That(Attempt(true, true), Does.Contain("success"));
            Assert.That(Attempt(true, true), Does.Not.Contain("d100"));
            Assert.That(world.PlayerGold, Is.Zero);
            Assert.That(world.MainQuest.WatchPassages, Is.Not.Empty);
            Assert.That(world.NpcMemory.GetOrCreate(npc.Id).Events.Last().Amount, Is.EqualTo(5));
        }

        [Test]
        public void MedicineTreatsAWoundOnce_AndOnlyANewWoundOpensAnotherTry()
        {
            var world = AtGate(2);
            var dm = new DomainSimulationAdapter(world);
            var player = world.Actors.FirstByRole(ActorRole.Player);
            void Hurt(int amount) => player.ApplyVitals(player.Vitals.WithHealth(player.Vitals.Health.Damage(amount)));
            Assert.That(dm.ConsultFate("I bandage my wounds"), Does.Not.Contain("d100"));
            Hurt(12);
            string first = dm.ConsultFate("I bandage my wounds");
            Assert.That(first, Does.Contain("d100"));
            int treated = player.Vitals.Health.Current;

            world.Time = world.Time.AddHours(48); // a new day is not a new wound
            string again = dm.ConsultFate("I dress my wounds");
            Assert.That(again, Does.Not.Contain("d100"));
            Assert.That(again, Does.Contain("new wound"));
            Assert.That(first, Does.StartWith(again.Substring("You already tried this. ".Length, 20)), "the stored outcome is repeated");
            Assert.That(player.Vitals.Health.Current, Is.EqualTo(treated));
            var loaded = new DomainSimulationAdapter(WorldSaveMapper.ToWorld(WorldSaveMapper.ToData(world), AtGate(2)));
            Assert.That(loaded.ConsultFate("I dress my wounds"), Is.EqualTo(again), "nor is a load");

            Hurt(1);
            Assert.That(dm.ConsultFate("I bandage my wounds"), Does.Contain("d100"));
        }

        [Test]
        public void SuccessfulStealthDoesNotShareTheUnseenActionWithTheGuard()
        {
            var world = AtGate(1);
            var dm = new DomainSimulationAdapter(world);
            var guard = world.Actors.FirstByRole(ActorRole.Guard);
            Assert.That(dm.ConsultFate("I sneak past the guard"), Does.Contain("success"));
            Assert.That(world.MainQuest.WatchPassages, Is.Not.Empty);
            Assert.That(world.GuardDoorAccessGranted, Is.False, "one town's watch opens no other door");
            Assert.That(world.NpcMemory.GetOrCreate(guard.Id).Events, Is.Empty);
        }

        // FRP-12 step 2: two commands in one sentence roll nothing. The first is offered with its price and odds.
        [Test]
        public void TwoCommandsInOneSentence_AreOfferedOneAtATime()
        {
            var world = AtGate(2);
            var dm = new DomainSimulationAdapter(world);
            string answer = dm.ConsultFate("I hire the drunk to start a fight while I slip past the guard");
            Assert.That(answer, Does.Not.Contain("d100"));
            Assert.That(answer, Does.Contain("5 gold").And.Contain("%"));
            Assert.That(dm.ConsumePendingFateFollowups(), Is.EqualTo(new[] { "I pay 5 gold for a distraction" }));
            Assert.That(world.PlayerGold, Is.EqualTo(AtGate(2).PlayerGold));
            Assert.That(world.MainQuest.WatchPassages, Is.Empty);
        }

        // FRP-12 step 1: with several people close by, the DM asks instead of choosing.
        [Test]
        public void AnUnnamedTargetAmongSeveralPeople_AsksWho()
        {
            var world = AtGate(3);
            var player = world.Actors.FirstByRole(ActorRole.Player);
            world.Actors.FirstByRole(ActorRole.Merchant).MoveTo(player.Position.Translate(0, -1));
            var dm = new DomainSimulationAdapter(world);
            string answer = dm.ConsultFate("I persuade someone nearby to join me");
            Assert.That(answer, Does.Contain("Who do you mean?"));
            Assert.That(world.CompanionIds, Is.Empty);
        }

        // ACT-03: another guard, a reload or other words are the same crossing. The other town is not.
        [Test]
        public void AFailedCrossing_StaysFailedForThatTownOnly()
        {
            var world = AtGate(3); // bluff rolls 57 against 46 here
            var guard = world.Actors.FirstByRole(ActorRole.Guard);
            string Bluff(WorldState w, ActorRecord who, ulong town) => PlayerActionRules.Resolve(
                w, PlayerAttempt.Bluff, who, who.Position, true, false, town: town);
            Assert.That(Bluff(world, guard, 7), Does.Contain("failure"));

            var other = new ActorRecord(new EmberCrpg.Domain.Core.ActorId(990), "Second Guard", ActorRole.Guard,
                guard.Stats, guard.Vitals, guard.Position, 1, 1, 0, 1);
            world.Actors.Add(other);
            var loaded = WorldSaveMapper.ToWorld(WorldSaveMapper.ToData(world), AtGate(3));
            Assert.That(Bluff(loaded, loaded.Actors.Get(other.Id), 7), Does.Contain("already tried"));
            Assert.That(loaded.MainQuest.WatchPassages, Is.Empty);
            Assert.That(Bluff(loaded, loaded.Actors.Get(guard.Id), 8), Does.Contain("d100"));
        }

        // PARTY-02: a companion who was let go comes back without a second check.
        [Test]
        public void ADismissedCompanion_KeepsTheirWord()
        {
            var world = AtGate(3);
            var dm = new DomainSimulationAdapter(world);
            var friend = world.Actors.FirstByRole(ActorRole.Talker);
            Assert.That(dm.ConsultFate("I recruit Nera"), Does.Contain("success"));
            EmberCrpg.Simulation.Living.CompanionService.TryDismiss(world, friend.Id);
            string back = dm.ConsultFate("I ask Sage Nera to join us and travel with me");
            Assert.That(back, Does.Not.Contain("d100"));
            Assert.That(world.CompanionIds, Is.EqualTo(new[] { friend.Id }));
        }

        [Test]
        public void TrainingChangesThresholdWithoutChangingRoll()
        {
            var untrained = AtGate(3);
            var trained = AtGate(3);
            trained.PlayerProfile = new PlayerCreationProfile("rogue", null, null, null, new[] { "deception" },
                null, null, 3u, 0u, null, null);
            string Try(WorldState w) => new DomainSimulationAdapter(w).ConsultFate("I bluff the guard");
            Assert.That(Try(untrained), Does.Contain("d100 57 vs 46"));
            Assert.That(Try(trained), Does.Contain("d100 57 vs 56"));
        }
    }
}
#endif
