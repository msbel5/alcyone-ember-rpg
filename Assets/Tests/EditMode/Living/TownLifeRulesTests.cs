using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Actors.Actions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Living.Actions;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>FRP-07 LIFE-02: a talk holds one person up without costing them their work, and a blocked road is
    /// not tried for ever.</summary>
    public sealed class TownLifeRulesTests
    {
        private static WorldState World(params int[] larderX)
        {
            var world = new WorldState();
            world.EnsureInvariants();
            world.Time = new GameTime(8 * 60);
            for (int i = 0; i < larderX.Length; i++)
            {
                var id = new SiteId((ulong)(i + 1));
                world.Sites.Add(new SiteRecord(id, SiteKind.Settlement, "Town" + i,
                    new GridPosition(larderX[i] - 5, 0), new GridPosition(larderX[i] + 5, 10)));
                var pile = new StockpileComponent(id);
                pile.Add("wheat", 10);
                world.Stockpiles.Add(pile);
            }
            return world;
        }

        private static ActorRecord Hungry(WorldState world, ulong id, int x, int y)
        {
            var actor = new ActorRecord(new ActorId(id), "Diner" + id, ActorRole.Talker, new EmberStatBlock(10, 10, 10, 10, 10, 10),
                new ActorVitals(new VitalStat(10, 10), new VitalStat(10, 10), new VitalStat(10, 10)), new GridPosition(x, y), 10, 5, 0, 1);
            actor.ApplyNeeds(actor.Needs.WithHunger(new NeedValue(80)));
            world.Actors.Add(actor);
            return actor;
        }

        private static void Pump(WorldState world, ActionLifecycleSystem lifecycle, int minutes)
        {
            for (int i = 0; i < minutes; i++)
            {
                world.Time = world.Time.AddMinutes(1);
                lifecycle.Decide(world, world.Time);
                lifecycle.Advance(world, world.Time);
            }
        }

        private static int Meals(WorldState world) => world.Events.Events.Count(e => e.Reason != null && e.Reason.StartsWith("meal_eaten"));

        private static void WallOff(WorldState world, int x)
        {
            for (int d = -3; d <= 3; d++)
            {
                world.Blocked.Add(new GridPosition(x + d, 2));
                world.Blocked.Add(new GridPosition(x + d, 8));
                world.Blocked.Add(new GridPosition(x - 3, 5 + d));
                world.Blocked.Add(new GridPosition(x + 3, 5 + d));
            }
        }

        [Test]
        public void ABlockedLarder_IsTriedThreeTimes_ThenTheNextOneFeedsThem()
        {
            var world = World(5, 30);
            WallOff(world, 5);
            var diner = Hungry(world, 7, 12, 5);
            Pump(world, new ActionLifecycleSystem(new ActionLogManager()), 60);
            Assert.That(BlockedRoutes.Tries(world, diner.Id, ActorIntent.Eat, new SiteId(1), world.Time), Is.EqualTo(BlockedRoutes.MaxTries));
            Assert.That(Meals(world), Is.EqualTo(1));
            Assert.That(world.Stockpiles[0].Get("wheat"), Is.EqualTo(10), "nothing is eaten through a wall");
            Assert.That(world.Stockpiles[1].Get("wheat"), Is.EqualTo(9));
            Assert.That(world.Reservations.Rows, Is.Empty);
        }

        [Test]
        public void WithNoOtherLarder_TheyWaitAnHour_AndTheWallIsNamed()
        {
            var world = World(5);
            WallOff(world, 5);
            var diner = Hungry(world, 7, 12, 5);
            var lifecycle = new ActionLifecycleSystem(new ActionLogManager());
            Pump(world, lifecycle, 50);
            Assert.That(world.ActionLog.TotalPushed, Is.LessThanOrEqualTo(12), "three tries, not a storm");
            Assert.That(BlockedRoutes.Last(world, diner.Id, world.Time), Is.EqualTo(ActorIntent.Eat));
            Assert.That(world.Reservations.Rows, Is.Empty, "the meal is free for someone who can reach it");
            world.Blocked = new BlockedCellSet();
            Pump(world, lifecycle, 60);
            Assert.That(Meals(world), Is.EqualTo(1), "the door opened, the hour passed");
        }

        [Test]
        public void TheOneThePlayerTalksTo_Waits_AndThenEatsTheirOneMeal()
        {
            var world = World(5);
            var diner = Hungry(world, 7, 9, 9);
            var lifecycle = new ActionLifecycleSystem(new ActionLogManager());
            while (diner.ActionState.CurrentAction != ActorActionType.ConsumeFood) Pump(world, lifecycle, 1);
            var before = (diner.Position, diner.ActionState, world.Stockpiles[0].Get("wheat"));
            Assert.That(before.Item3, Is.EqualTo(9));

            world.TalkingTo = diner.Id;
            for (int i = 0; i < 200; i++) // far longer than the claim would last
            {
                Pump(world, lifecycle, 1);
                new ScheduleSystem().Advance(world.Actors, world.Time, world);
            }
            Assert.That((diner.Position, diner.ActionState, world.Stockpiles[0].Get("wheat")), Is.EqualTo(before));
            Assert.That(Meals(world), Is.Zero);

            world.TalkingTo = default;
            Pump(world, lifecycle, 5);
            Assert.That(Meals(world), Is.EqualTo(1));
            Assert.That(world.Stockpiles[0].Get("wheat"), Is.EqualTo(9), "one meal, one unit");
            Assert.That(world.Reservations.Rows, Is.Empty);
        }

        [Test]
        public void DangerWoundsAndDeath_EndATalk()
        {
            var world = World(5);
            var speaker = Hungry(world, 7, 9, 9);
            Assert.That(TalkRules.Interruption(world, 10), Is.Null, "nobody is talking");
            world.TalkingTo = speaker.Id;
            Assert.That(TalkRules.Interruption(world, 10), Is.Null);
            Assert.That(TalkRules.Interruption(world, 11), Does.Contain("Diner7 is hurt"));
            var hound = new ActorRecord(new ActorId(8), "Hound", ActorRole.Enemy, speaker.Stats, speaker.Vitals, new GridPosition(30, 9), 10, 5, 0, 1);
            world.Actors.Add(hound);
            world.HuntTargets.Add(new HuntTargetRecord { HunterId = 8, TargetId = 7, UntilMinutes = 9999 });
            Assert.That(TalkRules.Interruption(world, 10), Is.Null, "still far away");
            hound.MoveTo(new GridPosition(13, 9));
            Assert.That(TalkRules.Interruption(world, 10), Does.Contain("Hound is coming"));
            speaker.ApplyVitals(speaker.Vitals.WithHealth(speaker.Vitals.Health.Damage(99)));
            Assert.That(TalkRules.Interruption(world, 10), Is.EqualTo("Diner7 is dead."));
        }
    }
}
