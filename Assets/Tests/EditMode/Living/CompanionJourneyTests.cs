#if UNITY_EDITOR
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>FRP-13: the person who agreed to come is the person who arrives.</summary>
    public sealed class CompanionJourneyTests
    {
        private static DomainSimulationAdapter ShortAdventure(out WorldState world)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            world.IsShortAdventure = true;
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            return adapter;
        }

        private static ActorRecord Recruit(DomainSimulationAdapter adapter, WorldState world, NpcRole role)
        {
            var player = world.Actors.FirstByRole(ActorRole.Player);
            var here = new SettlementId(adapter.CurrentSettlementKey);
            var seed = world.NpcSeeds.First(n => n.Role == role && n.Home.Equals(here));
            var friend = world.Actors.Records.First(a => a.Name == seed.Name);
            friend.MoveTo(player.Position.Translate(1, 0));
            Assert.That(CompanionService.TryRecruit(world, friend.Id, null, out var reason), Is.True, reason);
            return friend;
        }

        private static string DelveName(WorldState world) =>
            world.Overland.Settlements.First(s => s.Id.Value == world.MainQuest.FinalDelveId).Name;

        [Test]
        public void TheParty_ArrivesTogether_AndSomeoneLetGoThere_IsHomeAndNowhereElse()
        {
            var adapter = ShortAdventure(out var world);
            var friend = Recruit(adapter, world, NpcRole.Innkeeper);
            ulong home = adapter.CurrentSettlementKey;

            Assert.That(adapter.TryTravelToSettlement(DelveName(world), out var road), Is.True, road);

            var player = world.Actors.FirstByRole(ActorRole.Player);
            Assert.That(friend.Position.ChebyshevDistanceTo(player.Position), Is.LessThanOrEqualTo(1), "a day on the road did not separate them");
            Assert.That(adapter.GetSpawnableActors().Count(a => a.Id == friend.Id.Value), Is.EqualTo(1));
            Assert.That(adapter.TryReadActor(friend.Id, out var seen) && seen.Visible && seen.WithPlayer, Is.True);

            adapter.GetDialogSource(friend.Id).SelectTopic("companion_leave: Part ways");
            Assert.That(world.CompanionIds, Is.Empty);
            Assert.That(friend.Position, Is.EqualTo(friend.Home));
            Assert.That(adapter.GetSpawnableActors().Any(a => a.Id == friend.Id.Value), Is.False);
            Assert.That(adapter.TryReadActor(friend.Id, out seen) && !seen.Visible, Is.True, "no ghost stays behind");

            var town = world.Overland.Settlements.First(s => s.Id.Value == home).Name;
            Assert.That(adapter.TryTravelToSettlement(town, out road), Is.True, road);
            Assert.That(adapter.GetSpawnableActors().Count(a => a.Id == friend.Id.Value), Is.EqualTo(1));
        }

        [Test]
        public void ASageInTheParty_StillReadsTheInscription_OnTheRoad()
        {
            var adapter = ShortAdventure(out var world);
            var sage = Recruit(adapter, world, NpcRole.Sage);
            world.MainQuest.Act = 2;
            Assert.That(adapter.TryTravelToSettlement(DelveName(world), out var road), Is.True, road);

            var talk = adapter.GetDialogSource(sage.Id);
            const string Read = "Will you read this copper inscription?";
            Assert.That(talk.GetTopics(), Does.Contain(Read));
            talk.SelectTopic(Read);
            Assert.That(world.MainQuest.Act, Is.EqualTo(3));
        }

        [Test]
        public void AFallenCompanion_DoesNotComeBackInTheNextPlace()
        {
            var adapter = ShortAdventure(out var world);
            var friend = Recruit(adapter, world, NpcRole.Innkeeper);
            string town = adapter.StartingSettlementName;
            Assert.That(adapter.TryTravelToSettlement(DelveName(world), out _), Is.True);
            friend.ApplyVitals(friend.Vitals.WithHealth(friend.Vitals.Health.Damage(9999)));
            Assert.That(adapter.TryTravelToSettlement(town, out var road), Is.True, road);
            Assert.That(world.CompanionIds, Is.Empty);
            Assert.That(adapter.GetSpawnableActors().Any(a => a.Id == friend.Id.Value), Is.False);
        }
    }
}
#endif
