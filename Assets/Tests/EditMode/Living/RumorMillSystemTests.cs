using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>P1 pin: the mill turns real events into talk, prunes the stale, never re-mills.</summary>
    public sealed class RumorMillSystemTests
    {
        private static WorldState World()
        {
            var world = new WorldState();
            world.EnsureInvariants();
            world.Sites.Add(new SiteRecord(new SiteId(1), SiteKind.Settlement, "Town",
                new GridPosition(0, 0), new GridPosition(10, 10)));
            return world;
        }

        [Test]
        public void Tick_DistillsEventsOnce_AndCursorNeverReMills()
        {
            var world = World();
            world.Events.Append(new WorldEvent(new GameTime(60), WorldEventKind.VerminTheft,
                default, new SiteId(1), "vermin_theft item:wheat critter:9"));

            var mill = new RumorMillSystem();
            Assert.That(mill.Tick(world, new GameTime(61)), Is.EqualTo(1), "one event, one rumor");
            Assert.That(mill.Tick(world, new GameTime(121)), Is.EqualTo(0), "the cursor never re-mills");
            Assert.That(world.Rumors[0].Text, Does.Contain("Rats"));
        }

        [Test]
        public void Tick_StaleRumors_ArePruned()
        {
            var world = World();
            world.Rumors.Add(new RumorEntry { BornMinutes = 0, SiteId = new SiteId(1), Text = "old news" });
            new RumorMillSystem().Tick(world, new GameTime(RumorMillSystem.LifeMinutes + 61));
            Assert.That(world.Rumors, Is.Empty, "three-day-old talk dies");
        }

        [Test]
        public void Distill_TheftShapedNeedChanged_IsNotTreatedAsVerminTheft()
        {
            var legacyMisclassified = new WorldEvent(
                new GameTime(60), WorldEventKind.NeedChanged,
                default, new SiteId(1), "vermin_theft item:wheat qty:1");

            Assert.That(RumorMillSystem.Distill(legacyMisclassified), Is.Null,
                "NeedChanged is reserved for actual need transitions");
        }

        /// <summary>A hundred towns with a cat each used to fill the one list, and no crime was ever spoken of.</summary>
        [Test]
        public void EveryTown_KeepsItsOwnNews_WhateverHappensElsewhere()
        {
            var world = World();
            var mill = new RumorMillSystem();
            var here = new SiteId(200_005UL);
            world.Events.Append(new WorldEvent(new GameTime(1), WorldEventKind.WitnessRecorded, default, here, "reported player_crime"));
            mill.Tick(world, new GameTime(60));
            for (int day = 0; day < 2; day++)
            {
                for (ulong town = 1; town <= 100; town++) world.Events.Append(new WorldEvent(new GameTime(day * 1440 + 90), WorldEventKind.CritterCaught, default, new SiteId(200_000UL + town), "cat"));
                mill.Tick(world, new GameTime(day * 1440 + 120));
            }
            Assert.That(world.Rumors.FindAll(rumor => rumor.SiteId.Equals(here)).ConvertAll(rumor => rumor.Text), Is.EquivalentTo(new[] { "Someone ran to the watch about an attack - they say the guards took up the chase.", "The tavern cat caught another rat. Good beast." }));
            Assert.That(world.Rumors.Count, Is.EqualTo(101), "the same again is one rumour");
        }

        [Test]
        public void PickFor_IsDeterministic_AndPrefersLocalTalk()
        {
            var world = World();
            world.Rumors.Add(new RumorEntry { BornMinutes = 0, SiteId = new SiteId(1), Text = "local tale" });
            world.Rumors.Add(new RumorEntry { BornMinutes = 0, SiteId = new SiteId(2), Text = "far tale" });

            var pick1 = RumorMillSystem.PickFor(world, 42UL, new SiteId(1), new GameTime(600));
            var pick2 = RumorMillSystem.PickFor(world, 42UL, new SiteId(1), new GameTime(700));
            Assert.That(pick1, Is.EqualTo("local tale"), "site-local talk wins");
            Assert.That(pick2, Is.EqualTo(pick1), "same asker, same day, same tale");
        }
    }
}
