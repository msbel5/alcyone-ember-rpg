using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Data.Save;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;
using EmberCrpg.Tests.EditMode.Living;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>FRP-14: the cast, the clue and the return follow from the save, and each thing happens once.</summary>
    public sealed class MissingStoryTests
    {
        private static readonly SettlementId Town = TownEconomyTests.Town, Delve = new SettlementId(2UL);

        private static WorldState World(int seed = 7, string winter = "a")
        {
            var world = TownEconomyTests.World(7u, TownEconomyTests.Roles);
            var region = new RegionId(1UL);
            world.Overland = new OverlandMap(2, 1, new[]
            {
                new RegionTile(0, 0, region, EmberCrpg.Domain.Overland.BiomeKind.Plains, new[] { Town }, 7u),
                new RegionTile(1, 0, region, EmberCrpg.Domain.Overland.BiomeKind.Plains, new[] { Delve }, (uint)seed),
            }, new[]
            {
                new OverlandSettlement(Town, SettlementKind.Town, new GridPosition(0, 0), "Testburg", "test"),
                new OverlandSettlement(Delve, SettlementKind.Dungeon, new GridPosition(1, 0), "Gloomwarren", "delve"),
            });
            world.RoomSeed = seed;
            world.IsShortAdventure = true;
            world.MainQuest.Configure(1, Delve.Value);
            world.PlayerProfile = Profile(winter);
            return world;
        }

        private static PlayerCreationProfile Profile(string winter, string last = "a") => new PlayerCreationProfile("warden", "the_kiln", "neutral_good",
            "court", null, null, new[] { "a", "a", "a", "a", "a", winter, "a", "a", "a", last }, 1u, 1u, null, null);

        [Test]
        public void TheCast_IsFixedByTheSave_AndChangesWithTheSeedAndThePast()
        {
            var casts = new HashSet<string>();
            var witnesses = new HashSet<NpcRole>();
            for (int seed = 0; seed < 200; seed++)
            {
                var story = new MissingStory(World(seed));
                var again = new MissingStory(World(seed));
                Assert.That(story.Others, Is.EqualTo(again.Others));
                Assert.That(new[] { story.Lost, story.First.Name, story.Second.Name }, Is.Unique);
                casts.Add(story.Lost + story.Others);
            }
            Assert.That(casts.Count, Is.GreaterThan(60));

            var welcomes = new HashSet<string>();
            var relations = new HashSet<string>();
            foreach (var winter in new[] { "a", "b", "c" })
                foreach (var last in new[] { "a", "b", "c" })
                {
                    var world = World();
                    world.PlayerProfile = Profile(winter, last);
                    var story = new MissingStory(world);
                    witnesses.Add(story.WitnessRole);
                    relations.Add(story.Kin);
                    welcomes.Add(story.Welcome("Kael").Replace(story.Lost, "X"));
                    Assert.That(story.Debt("Kael"), Does.Contain("Kael").And.Contain(story.Lost));
                }
            Assert.That(relations.Count, Is.EqualTo(3));
            Assert.That(witnesses, Is.EquivalentTo(new[] { NpcRole.Guard, NpcRole.Innkeeper }));
            Assert.That(welcomes.Count, Is.GreaterThanOrEqualTo(4), "how you lived through the winter decides how they greet you");
        }

        [Test]
        public void TheCopper_CountsTheDoorsOfThisVeryDelve()
        {
            var words = new[] { "no stroke", "one stroke", "two strokes", "three strokes", "four strokes", "five strokes", "six strokes", "seven strokes", "eight strokes", "nine strokes" };
            var seen = new HashSet<int>();
            for (int seed = 1; seed <= 100; seed++)
            {
                var world = World(seed);
                string clue = new MissingStory(world).Clue();
                int said = System.Array.FindIndex(words, word => clue.Contains(" " + word));
                // The scene builds the delve from this number, see WorldSceneDirector.Realize.
                var layout = new MultiRoomDungeonGenerator().Generate((int)TownPlan.At(world.Overland, new GridPosition(1, 0)).Seed);
                int boss = DelvePlan.BossRoomId(layout), key = DelvePlan.KeyRoomId(layout), walked = 0;
                var reached = new HashSet<int> { layout.StartRoomId };
                while (!reached.Contains(key))
                {
                    walked++;
                    foreach (int here in reached.ToList())
                        foreach (var door in layout.Doors.Where(d => d.FromRoomId == here || d.ToRoomId == here))
                        {
                            int next = door.FromRoomId == here ? door.ToRoomId : door.FromRoomId;
                            if (next != boss) reached.Add(next);
                        }
                    Assert.That(walked, Is.LessThan(12), $"seed {seed}: the key can be reached");
                }
                Assert.That(said, Is.EqualTo(walked), $"seed {seed}: {clue}");
                seen.Add(walked);
            }
            Assert.That(seen.Count, Is.GreaterThan(1));
        }

        [Test]
        public void AModel_MayWordTheReason_OnlyBeforeAnybodyToldIt()
        {
            var world = World();
            var story = new MissingStory(world);
            var ground = story.ReasonGround("Testburg", "Gloomwarren");
            var quest = world.MainQuest;
            foreach (var refused in new[] { "", "Bells.", "The key lies in the third room.", "You must swear an oath to go there.", "The well below it had killed 12 goats.",
                "It was the old steward Baron Keld who wanted them gone.", "The wells had turned bitter. The river too.", "The Warden had escaped from the hall.", "The wells had turned bitter" })
                Assert.That(MissingStory.TryWordReason(quest, ground, refused), Is.False, refused);
            Assert.That(quest.Reason, Is.Empty);
            Assert.That(MissingStory.TryWordReason(quest, ground, "The wells of Testburg had turned bitter overnight."), Is.True);
            Assert.That(story.Account("Gloomwarren"), Does.Contain("The wells of Testburg had turned bitter overnight."));
            Assert.That(MissingStory.TryWordReason(quest, ground, "The river had run dry before the harvest."), Is.False);

            var local = World();
            string told = new MissingStory(local).Account("Gloomwarren");
            Assert.That(local.MainQuest.Reason, Is.Not.Empty);
            Assert.That(MissingStory.TryWordReason(local.MainQuest, ground, "The wells of Testburg had turned bitter overnight."), Is.False, "a late answer changes nothing");
            Assert.That(new MissingStory(local).Account("Gloomwarren"), Is.EqualTo(told));
        }

        [Test]
        public void TheReturn_PaysOnce_AndBringsThreePeopleHome([Values] bool oath)
        {
            var world = World();
            world.PlayerGold = 100;
            world.MainQuest.Act = 4;
            world.MainQuest.KeptPact = oath;
            int people = world.NpcSeeds.Count, wheat = world.Stockpiles[0].Get("wheat"), plots = world.Soils.Rows.Count();
            Assert.That(Homecoming.TryReturn(world, Delve, Town), Is.False, "the delve is not home");
            Assert.That(Homecoming.TryReturn(world, Town, Town), Is.True);
            for (int again = 0; again < 2; again++)
            {
                Assert.That(world.PlayerGold, Is.EqualTo(oath ? 100 : 135));
                Assert.That(world.MainQuest.NightsOwed, Is.EqualTo(oath ? 3 : 0));
                Assert.That(world.MainQuest.WatchPassages, oath ? Is.EqualTo(new[] { Town.Value }) : (NUnit.Framework.Constraints.IResolveConstraint)Is.Empty);
                Assert.That(world.NpcSeeds.Count, Is.EqualTo(people + 3));
                Assert.That(world.Stockpiles[0].Get("wheat"), Is.EqualTo(wheat + 60));
                Assert.That(world.Soils.Rows.Count(), Is.EqualTo(plots + 3), "more mouths, more ground");
                Assert.That(world.Events.Events.Count(e => e.Reason == Homecoming.News), Is.EqualTo(1));
                Assert.That(Homecoming.TryReturn(world, Town, Town), Is.False);
                Homecoming.MoveIn(world, Town);
            }
            var three = Enumerable.Range(0, 3).Select(slot => { world.Actors.TryGet(Homecoming.BodyOf(Town, slot), out var body); return body; }).ToList();
            Assert.That(world.Actors.Records.Select(a => a.Home).Distinct().Count(), Is.EqualTo(world.Actors.Records.Count()), "a bed for everybody");
            Assert.That(three.All(person => !world.Blocked.Contains(person.Position)), Is.True);
            Assert.That(RumorMillSystem.Distill(world.Events.Events.Last(e => e.Reason == Homecoming.News)), Is.EqualTo(Homecoming.NewsLine));
            Assert.That(Homecoming.NewsLine, Does.Not.Contain("oath").And.Not.Contain("Warden"), "how it was done is not public");

            // Only the three, the sage and the witness know how. The others keep no private memory of it.
            var story = new MissingStory(world);
            var insiders = world.NpcMemory.Memories.Where(row => row.Events.Any(e => e.ItemTemplateId == NpcLocalVoice.Together)).Select(row => row.ActorId).ToList();
            Assert.That(insiders, Is.EquivalentTo(three.Select(p => p.Id).Concat(new[] { NpcRole.Sage, story.WitnessRole }
                .Select(role => Residents.BodyOf(MissingStory.Living(world, Town, role).Id)))));
            Assert.That(NpcLocalVoice.Recall(world, three[0].Id), Does.StartWith("Earlier today you ").And.EndWith("."));

            // Someone who dies stays dead, also when the town is opened again.
            three[1].ApplyVitals(three[1].Vitals.WithHealth(new VitalStat(0, three[1].Vitals.Health.Max)));
            Homecoming.MoveIn(world, Town);
            Assert.That(three[1].IsAlive, Is.False);
            Assert.That(world.NpcSeeds.Count, Is.EqualTo(people + 3));

            string closing = Homecoming.Closing(world, Town, "Testburg", "Gloomwarren");
            Assert.That(closing, Does.Contain(story.Lost).And.Contain(story.First.Name).And.Contain(oath ? "three nights" : "35 gold"));
            Assert.That(closing, Does.Not.Contain(oath ? "gold" : "nights"));
        }

        [Test]
        public void ThreeNights_AreOwedAndPaid_AndASaveKeepsTheCount()
        {
            var world = new WorldFactory().Create(roomSeed: 17);
            world.MainQuest.NightsOwed = 3;
            world.MainQuest.Reason = "The wells had turned bitter.";
            Assert.That(world.MainQuest.TryKeepWatch(), Is.True);
            world = WorldSaveMapper.ToWorld(WorldSaveMapper.ToData(world), new WorldFactory().Create(roomSeed: 17));
            Assert.That((world.MainQuest.NightsOwed, world.MainQuest.Reason), Is.EqualTo((2, "The wells had turned bitter.")));
            Assert.That(world.MainQuest.TryKeepWatch() && world.MainQuest.TryKeepWatch(), Is.True);
            Assert.That(world.MainQuest.TryKeepWatch(), Is.False);
            Assert.That(Homecoming.IsWatchHour(new GameTime(18 * 60)) && Homecoming.IsWatchHour(new GameTime(60)), Is.True);
            Assert.That(Homecoming.IsWatchHour(new GameTime(12 * 60)), Is.False);
        }

        [Test]
        public void TheSeal_GivesWhatNobodyLeftAliveCanTell()
        {
            var world = World();
            var quest = world.MainQuest;
            Assert.That(DelveSiteRules.ReadSeal(world, Delve.Value, sageLives: true), Does.Contain("strip of copper in the first room"));
            Assert.That(quest.TryFindInscription(Delve.Value, out _), Is.True);
            Assert.That(DelveSiteRules.ReadSeal(world, Delve.Value, sageLives: true), Does.Contain("sage"));
            Assert.That(quest.Act, Is.EqualTo(2), "while the sage lives the sage reads it");
            Assert.That(DelveSiteRules.ReadSeal(world, Delve.Value, sageLives: false), Does.Contain("the watch ends when another takes it"));
            Assert.That(quest.Act, Is.EqualTo(3));
            Assert.That(quest.HeardWitness && quest.TryOfferPact(false), Is.True, "the way out without blood is open too");
            Assert.That(DelveSiteRules.ReadSeal(world, 99UL, sageLives: false), Does.StartWith("Locked."));
        }
    }
}
