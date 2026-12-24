using System.Linq;
using EmberCrpg.Data.Save;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Actors.Actions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Living.Actions;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>FRP-10 SOC-01..03: who saw it, who was told, and what the watch makes of it.</summary>
    public sealed class SocialFactsTests
    {
        private static readonly GameTime Noon = new GameTime(12 * 60);
        private static readonly GameTime Night = new GameTime(23 * 60);
        private static readonly GridPosition Culprit = new GridPosition(4, 5);

        private static WorldState World()
        {
            var world = new WorldState { Time = Noon, PlayerGold = 100 };
            world.EnsureInvariants();
            world.Sites.Add(new SiteRecord(new SiteId(1), SiteKind.Settlement, "Town", new GridPosition(0, 0), new GridPosition(40, 40)));
            Add(world, 1, "Rook", ActorRole.Player, 20, 20); // the simulated body waits at the plaza
            return world;
        }

        private static ActorRecord Add(WorldState world, ulong id, string name, ActorRole role, int x, int y)
        {
            var at = new GridPosition(x, y);
            var actor = new ActorRecord(new ActorId(id), name, role, new EmberStatBlock(60, 60, 60, 60, 60, 60),
                new ActorVitals(new VitalStat(30, 30), new VitalStat(10, 10), new VitalStat(10, 10)), at, 50, 10, 0, 2)
                .WithHomeAndAnchor(at, at);
            world.Actors.Add(actor);
            return actor;
        }

        private static void Kill(ActorRecord actor) => actor.ApplyVitals(actor.Vitals.WithHealth(actor.Vitals.Health.Damage(999)));

        private static void Live(WorldState world, ActionLifecycleSystem lifecycle, int minutes)
        {
            for (int i = 0; i < minutes; i++)
            {
                world.Time = new GameTime(world.Time.TotalMinutes + 1);
                lifecycle.Decide(world, world.Time);
                lifecycle.Advance(world, world.Time);
            }
        }

        private static ActionLifecycleSystem Lifecycle() => new ActionLifecycleSystem(new ActionLogManager(), enableGuardAndCombat: true);

        private static int Count(WorldState world, WorldEventKind kind) => world.Events.Events.Count(e => e.Kind == kind);

        [Test]
        public void WitnessListenerAndStranger_KnowDifferentThings_AlsoAfterALoad()
        {
            var world = new WorldFactory().Create(roomSeed: 17); // a whole world, because it is saved below
            world.Time = Noon;
            var victim = Add(world, 902, "Osric", ActorRole.Talker, 505, 505);
            var witness = Add(world, 903, "Nera", ActorRole.Talker, 508, 505);
            var listener = Add(world, 904, "Tamsin", ActorRole.Talker, 517, 505);
            var stranger = Add(world, 905, "Brannoc", ActorRole.Talker, 528, 528);
            Kill(victim);
            Assert.That(PlayerCrimeRules.Commit(world, victim, new GridPosition(504, 505), Noon), Is.EqualTo(CrimeOutcome.Seen));
            Assert.That(world.PlayerBountyGold, Is.Zero, "seen is not yet reported");
            Assert.That(NpcMemoryLlmEnvelope.SpokenMemory(world, listener.Id), Is.Empty);

            witness.MoveTo(new GridPosition(515, 505));
            world.Time = new GameTime(13 * 60);
            Assert.That(NpcExchangeService.Exchange(world, world.Time), Is.EqualTo(1));

            var loaded = WorldSaveMapper.ToWorld(WorldSaveMapper.ToData(world), new WorldFactory().Create(roomSeed: 17));
            foreach (var now in new[] { world, loaded })
            {
                Assert.That(string.Join(" ", NpcMemoryLlmEnvelope.SpokenMemory(now, witness.Id)), Does.Contain("You saw this traveller kill Osric"));
                Assert.That(NpcLocalVoice.Recall(now, witness.Id), Does.Contain("I saw what you did to Osric"));
                string hearsay = string.Join(" ", NpcMemoryLlmEnvelope.SpokenMemory(now, listener.Id));
                Assert.That(hearsay, Does.Contain("only heard this").And.Contain("Nera told me").And.Contain("Osric"));
                Assert.That(NpcExchangeService.RecentNews(now, listener.Id), Does.Contain("Nera told me"));
                Assert.That(now.NpcMemory.TryGet(stranger.Id, out var none) && none.Events.Count > 0, Is.False);
                Assert.That(NpcLocalVoice.Recall(now, stranger.Id), Is.Null);
                Assert.That(PlayerCrimeRules.Holds(now, witness.Id), Is.True);
                Assert.That(PlayerCrimeRules.Holds(now, listener.Id), Is.False, "being told is not having seen it");
            }

            string refusal = PlayerActionRules.Resolve(world, PlayerAttempt.Recruit, witness, witness.Position, false, false);
            Assert.That(refusal, Does.Contain("saw what you did").And.Not.Contain("d100"));
            Assert.That(PlayerActionRules.Resolve(world, PlayerAttempt.Recruit, listener, listener.Position, false, false), Does.Contain("d100"));
        }

        [Test]
        public void TenBlowsAndTenReports_AreOneCrimeAndOneFine()
        {
            var world = World();
            var victim = Add(world, 2, "Osric", ActorRole.Talker, 5, 5);
            var guard = Add(world, 3, "Watch", ActorRole.Guard, 7, 5);
            Assert.That(PlayerCrimeRules.Commit(world, victim, Culprit, Noon), Is.EqualTo(CrimeOutcome.Fined));
            for (int i = 0; i < 9; i++)
                Assert.That(PlayerCrimeRules.Commit(world, victim, Culprit, Noon), Is.EqualTo(CrimeOutcome.Known));
            for (int i = 0; i < 10; i++)
            {
                Assert.That(PlayerCrimeRules.FileReport(world, victim, Noon), Is.False);
                Assert.That(PlayerCrimeRules.FileReport(world, guard, Noon), Is.False);
            }
            Assert.That(world.PlayerBountyGold, Is.EqualTo(PlayerCrimeRules.AssaultFine));
            Assert.That(world.PlayerReputation, Is.EqualTo(-2));
            Assert.That(world.Events.Events.Count(e => e.Reason == "reported player_crime"), Is.EqualTo(1));

            world.PlayerGold = 39;
            Assert.That(PlayerCrimeRules.TryPayFine(world, guard, Noon, out string poor), Is.False);
            Assert.That(poor, Does.Contain("40").And.Contain("39"));
            Assert.That((world.PlayerGold, world.PlayerBountyGold), Is.EqualTo((39, 40)));
            world.PlayerGold = 100;
            Assert.That(PlayerCrimeRules.TryPayFine(world, guard, Noon, out _), Is.True);
            Assert.That(PlayerCrimeRules.TryPayFine(world, guard, Noon, out _), Is.False, "a second click pays nothing");
            Assert.That((world.PlayerGold, world.PlayerBountyGold), Is.EqualTo((60, 0)));
            Assert.That(PlayerCrimeRules.FileReport(world, victim, Noon), Is.False, "a paid crime is not fined again");
            Assert.That(PlayerCrimeRules.Holds(world, victim.Id), Is.False);

            Assert.That(PlayerCrimeRules.Commit(world, victim, Culprit, Noon), Is.EqualTo(CrimeOutcome.Fined), "a new blow is a new crime");
            Assert.That(world.PlayerBountyGold, Is.EqualTo(PlayerCrimeRules.AssaultFine));
        }

        [Test]
        public void WhatNobodySaw_LeavesNoWitnessNoReportAndNoFine()
        {
            var world = World();
            var victim = Add(world, 2, "Osric", ActorRole.Talker, 5, 5);
            var sleeper = Add(world, 3, "Nera", ActorRole.Talker, 6, 6);
            sleeper.ApplyActionState(ActorActionState.ForIntent(ActorIntent.Rest).Start(ActorActionType.Sleep, new SiteId(1),
                ItemId.Empty, ReservationId.Empty, Noon.TotalMinutes, ActionInterruptPolicy.Interruptible, default));
            Add(world, 4, "Tamsin", ActorRole.Talker, 4, 9); // behind the wall below
            for (int x = 0; x < 12; x++) world.Blocked.Add(new GridPosition(x, 7));
            Add(world, 5, "Brannoc", ActorRole.Guard, 13, 5); // awake, but nine cells away
            Add(world, 6, "Hound", ActorRole.Enemy, 5, 4);
            Kill(victim);

            Assert.That(PlayerCrimeRules.Commit(world, victim, Culprit, Noon), Is.EqualTo(CrimeOutcome.Unseen));
            Assert.That(world.Events.Events, Is.Empty);
            foreach (ulong id in new ulong[] { 3, 4, 5, 6 })
                Assert.That(world.NpcMemory.TryGet(new ActorId(id), out var memory) && memory.Events.Count > 0, Is.False);
            Assert.That(NpcExchangeService.Exchange(world, new GameTime(13 * 60)), Is.Zero);
            Assert.That((world.PlayerBountyGold, world.PlayerReputation), Is.EqualTo((0, 0)));
        }

        [Test]
        public void Walls_HideTheStreet_ButNotTheRoomYouStandIn_AndATableHidesNobody()
        {
            var world = World();
            for (int x = 10; x < 16; x++)
                for (int y = 10; y < 16; y++)
                    if (x == 10 || x == 15 || y == 10 || y == 15) world.Blocked.Add(new GridPosition(x, y));
            world.Blocked.Add(new GridPosition(12, 12), low: true);
            var nav = world.NavView;
            Assert.That(nav.IsWalkable(new GridPosition(12, 12)), Is.False, "nobody walks through a table");
            Assert.That(Sight.Clear(nav, new GridPosition(11, 11), new GridPosition(14, 14)), Is.True, "one room, the table between them");
            Assert.That(Sight.Clear(nav, new GridPosition(8, 12), new GridPosition(13, 12)), Is.False, "street to back room");
            Assert.That(Sight.Clear(nav, new GridPosition(8, 12), new GridPosition(10, 12)), Is.True, "street to doorway");
            Assert.That(Sight.Clear(nav, new GridPosition(8, 12), new GridPosition(18, 12)), Is.False, "through the house");
            world.Blocked.Add(new GridPosition(12, 12));
            Assert.That(Sight.Clear(nav, new GridPosition(11, 11), new GridPosition(14, 14)), Is.False, "a wall where the table was");
        }

        [Test]
        public void AFaceNobodyMadeOut_ConvictsNobody()
        {
            var world = World();
            world.Time = Night;
            var victim = Add(world, 2, "Osric", ActorRole.Talker, 5, 5);
            var witness = Add(world, 3, "Nera", ActorRole.Talker, 10, 5);
            var guard = Add(world, 4, "Watch", ActorRole.Guard, 13, 5);
            Kill(victim);
            Assert.That(PlayerCrimeRules.Commit(world, victim, Culprit, Night), Is.EqualTo(CrimeOutcome.Seen));
            Live(world, Lifecycle(), 30);
            witness.MoveTo(new GridPosition(12, 5));
            guard.MoveTo(new GridPosition(13, 5));
            witness.ApplyActionState(default);
            guard.ApplyActionState(default);
            Assert.That(NpcExchangeService.Exchange(world, world.Time), Is.EqualTo(1));
            Assert.That(string.Join(" ", NpcMemoryLlmEnvelope.SpokenMemory(world, guard.Id)), Does.Contain("someone I could not make out"));
            Assert.That((world.PlayerBountyGold, world.PlayerReputation), Is.EqualTo((0, 0)));
        }

        [Test]
        public void TheWitnessWalksToTheWatch_AndIsNamedByTheGuard()
        {
            var world = World();
            var victim = Add(world, 2, "Osric", ActorRole.Talker, 5, 5);
            var witness = Add(world, 3, "Nera", ActorRole.Talker, 8, 5);
            var guard = Add(world, 4, "Watch", ActorRole.Guard, 20, 5);
            Kill(victim);
            PlayerCrimeRules.Commit(world, victim, Culprit, Noon);
            var lifecycle = Lifecycle();
            Live(world, lifecycle, 3);
            Assert.That(world.PlayerBountyGold, Is.Zero, "the report takes a walk");
            Live(world, lifecycle, 60);
            Assert.That(world.PlayerBountyGold, Is.EqualTo(PlayerCrimeRules.MurderFine));
            Assert.That(world.PlayerReputation, Is.EqualTo(-5));
            Assert.That(PlayerCrimeRules.Accusation(world, guard.Id), Does.StartWith("Nera told me").And.Contain("Osric"));
            Assert.That(world.GuardPursuits, Is.Empty, "the player's parked body is not chased across the plaza");
            Assert.That(witness.ActionState.CurrentAction, Is.Not.EqualTo(ActorActionType.ReportCrime), "back to their own day");
        }

        [Test]
        public void HearsayAlone_FinesNobody()
        {
            var world = World();
            var victim = Add(world, 2, "Osric", ActorRole.Talker, 5, 5);
            var witness = Add(world, 3, "Nera", ActorRole.Talker, 8, 5);
            Add(world, 4, "Tamsin", ActorRole.Talker, 10, 5);
            Kill(victim);
            PlayerCrimeRules.Commit(world, victim, new GridPosition(1, 5), Noon); // Nera saw it, Tamsin stood too far away
            Assert.That(NpcExchangeService.Exchange(world, Noon), Is.EqualTo(1));
            Kill(witness);
            Add(world, 5, "Watch", ActorRole.Guard, 11, 5);
            var lifecycle = Lifecycle();
            for (int hour = 13; hour < 20; hour++)
            {
                Assert.That(NpcExchangeService.Exchange(world, new GameTime(hour * 60)), Is.Zero);
                Live(world, lifecycle, 10);
            }
            Assert.That(world.PlayerBountyGold, Is.Zero);
        }

        [Test]
        public void TwoAccounts_AskTheDmOnce_AndBothGoOnWithTheirWork()
        {
            var world = World();
            world.Time = Night;
            var victim = Add(world, 2, "Osric", ActorRole.Talker, 5, 5);
            var close = Add(world, 3, "Nera", ActorRole.Talker, 6, 5);
            var far = Add(world, 4, "Tamsin", ActorRole.Talker, 9, 5);
            foreach (var worker in new[] { close, far })
                worker.ApplyActionState(ActorActionState.ForIntent(ActorIntent.Work).Start(ActorActionType.PerformWork, new SiteId(1),
                    ItemId.Empty, ReservationId.Empty, Night.TotalMinutes, ActionInterruptPolicy.Interruptible, default));
            var before = (close.ActionState, far.ActionState, close.Position, far.Position);
            Kill(victim);
            Assert.That(PlayerCrimeRules.Commit(world, victim, Culprit, Night), Is.EqualTo(CrimeOutcome.Seen));

            for (int hour = 0; hour < 12; hour++) NpcExchangeService.Exchange(world, new GameTime(Night.TotalMinutes + hour * 60));

            Assert.That(Count(world, WorldEventKind.ToolInvoked), Is.EqualTo(1), "one request, no chain");
            var talks = world.Events.Events.Where(e => e.Kind == WorldEventKind.ActorTalked).ToList();
            Assert.That(talks.Count, Is.EqualTo(1), "news never runs back to where it came from");
            Assert.That(NpcExchangeService.Overheard(world, talks[0], out string to), Does.StartWith("I saw a stranger").And.Contain("Osric"));
            Assert.That(to, Is.EqualTo("Tamsin"));
            Assert.That(string.Join(" ", NpcMemoryLlmEnvelope.SpokenMemory(world, far.Id)), Does.Contain("could not settle it"));
            Assert.That((close.ActionState, far.ActionState, close.Position, far.Position), Is.EqualTo(before));
        }
    }
}
