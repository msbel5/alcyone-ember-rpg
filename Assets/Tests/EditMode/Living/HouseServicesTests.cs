#if UNITY_EDITOR
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Living
{
    /// <summary>FRP-32 HOUSE-03: a service is somebody at work in the same room. Else it costs nothing and does nothing.</summary>
    public sealed class HouseServicesTests
    {
        private static (int Gold, int Health, long Clock) Ledger(WorldState world)
            => (world.PlayerGold, Player(world).Vitals.Health.Current, world.Time.TotalMinutes);

        // From the middle of the house toward the door and beyond it.
        private static void StandBeforeTheDoor(DomainSimulationAdapter adapter, WorldState world, int house, float metresFromTheWall)
        {
            var place = PlanOf(adapter, world).Buildings[house];
            float far = (place.DoorX != 0 ? place.SizeX : place.SizeZ) / 2f + metresFromTheWall;
            adapter.StandAt(place.OriginX + place.DoorX * far, place.OriginZ + place.DoorZ * far);
        }

        [Test]
        public void TheTemple_HealsInside_NotFromTheDoorwayNorThroughTheWall()
        {
            var adapter = Begin(out var world);
            Hurt(Player(world), 9);
            var before = Ledger(world);
            foreach (float metres in new[] { 1.5f, 0.4f, 0f, -0.2f })
            {
                StandBeforeTheDoor(adapter, world, PlanOf(adapter, world).Temple, metres);
                Assert.That(adapter.TryTempleHeal(), Is.EqualTo("Step inside first."), $"{metres} m before the door");
                Assert.That(Ledger(world), Is.EqualTo(before));
            }
            var temple = PlanOf(adapter, world).Buildings[PlanOf(adapter, world).Temple];
            adapter.StandAt(temple.OriginX - temple.DoorX * (temple.SizeX / 2f + 0.6f), temple.OriginZ - temple.DoorZ * (temple.SizeZ / 2f + 0.6f));
            Assert.That(adapter.TryTempleHeal(), Is.EqualTo("Step inside first."), "behind the back wall, two metres from the altar");
            Assert.That(Ledger(world), Is.EqualTo(before));

            StepInto(adapter, world, PlanOf(adapter, world).Temple);
            Assert.That(adapter.TryTempleHeal(), Does.Contain("mends your wounds"));
            Assert.That(Ledger(world), Is.EqualTo((before.Gold - 8, Player(world).Vitals.Health.Max, before.Clock)));
        }

        [Test]
        public void WhoeverServes_HasToBeThere_WhenTheCoinChangesHands()
        {
            var adapter = Begin(out var world);
            StepInto(adapter, world, PlanOf(adapter, world).Temple);
            Hurt(Player(world), 9);
            var before = Ledger(world);
            var host = adapter.HostOf(PlanOf(adapter, world).Temple, out _);
            Assert.That(host, Is.Not.Null);

            foreach (var role in new[] { NpcRole.Priest, NpcRole.Healer }) Resident(adapter, world, role).MoveTo(host.Position.Translate(30, 0));
            Assert.That(adapter.TryTempleHeal(), Does.EndWith("is out. Come back later."));
            Assert.That(Ledger(world), Is.EqualTo(before));
        }

        [Test]
        public void ByNight_TheTempleSleeps_AndTheInnkeeperGetsUp()
        {
            var adapter = Begin(out var world);
            adapter.WaitHours(19); // three in the morning
            Assert.That(world.Time.Hour, Is.EqualTo(3));
            Hurt(Player(world), 9);
            StepInto(adapter, world, PlanOf(adapter, world).Temple);
            Assert.That(adapter.TryTempleHeal(), Does.EndWith("is asleep. Come back in the morning."));

            StepInto(adapter, world, PlanOf(adapter, world).Tavern);
            string line = adapter.TrySleepAtTavern();
            Assert.That(line, Does.StartWith(Resident(adapter, world, NpcRole.Innkeeper).Name + " gets up to let you in."));
            Assert.That(Player(world).Vitals.Health.Current, Is.EqualTo(Player(world).Vitals.Health.Max));
        }

        [Test]
        public void TheCounter_IsServedByWhoeverStandsThere()
        {
            var adapter = Begin(out var world);
            StandBeforeTheDoor(adapter, world, PlanOf(adapter, world).Shop, 0.5f);
            Assert.That(adapter.TryStepUpToTheCounter(out var why), Is.False);
            Assert.That(why, Is.EqualTo("Step inside first."));
            StepInto(adapter, world, PlanOf(adapter, world).Shop);
            Assert.That(adapter.TryStepUpToTheCounter(out why), Is.True, why);
            Assert.That(adapter.ReadTradeState().MerchantName, Is.EqualTo(adapter.HostOf(PlanOf(adapter, world).Shop, out _).Name));
        }

        [Test]
        public void ALightBurns_WhereSomebodyIsUp()
        {
            var adapter = Begin(out var world);
            var plan = PlanOf(adapter, world);
            Assert.That(adapter.LitHouses(), Does.Contain(PlanOf(adapter, world).Tavern));
            adapter.WaitHours(19);
            var asleep = adapter.LitHouses();
            Assert.That(asleep, Is.Empty, "three in the morning");
            var smith = Resident(adapter, world, NpcRole.Blacksmith);
            int house = plan.HouseAt(smith.Home.X - Origin(adapter).X, smith.Home.Y - Origin(adapter).Y);
            smith.ApplyActionState(ActorActionState.Idle);
            Assert.That(adapter.LitHouses(), Is.EquivalentTo(new[] { house }), "one is up");
        }

        private static GridPosition Origin(DomainSimulationAdapter adapter) => adapter.BillboardOriginCell();
    }
}
#endif
