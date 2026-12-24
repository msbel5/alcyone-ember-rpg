#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Presentation
{
    /// <summary>The short adventure through the live adapter, the way the scene drives it.</summary>
    internal static class AdventureStage
    {
        public static DomainSimulationAdapter Begin(out WorldState world, string winter = "b", uint seed = 7u, string classId = "warrior")
        {
            world = new WorldFactory().Create(roomSeed: 7);
            world.IsShortAdventure = true;
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", seed);
            adapter.ApplyCharacterCreation(new EmberWorldGenIntent("grim", "survival", "crossroads", "Cinder Vey", classId, "the_kiln",
                "neutral_good", "court", new[] { "athletics", "deception", "history" },
                new[] { "MIG=15", "AGI=11", "END=13", "MND=6", "INS=16", "PRE=8" }, seed, 82,
                new[] { "a", "b", "c", "a", "a", winter, "b", "b", "a", "b" }, "{}"));
            adapter.BeginPersonalStory();
            adapter.AdvanceTick(0); // the host starts the clock like this
            return adapter;
        }

        /// <summary>The option that says this on the page, or null when nobody offers it.</summary>
        public static string Option(IDialogSource talk, string sentence) => talk.GetTopics().FirstOrDefault(id => talk.GetTopicLabel(id) == sentence);

        /// <summary>What a cold start of the game would open.</summary>
        public static DomainSimulationAdapter Reload(DomainSimulationAdapter adapter, out WorldState world)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            var later = new DomainSimulationAdapter(world);
            later.RestoreStateJson(adapter.ExportStateJson());
            later.AdvanceTick(adapter.TickIndex); // so does the save service
            return later;
        }

        public static ActorRecord Player(WorldState world) => world.Actors.FirstByRole(ActorRole.Player);

        public static string NameOf(WorldState world, ulong settlement) =>
            world.Overland.Settlements.First(s => s.Id.Value == settlement).Name;

        public static ActorRecord Resident(DomainSimulationAdapter adapter, WorldState world, NpcRole role)
        {
            var here = new SettlementId(adapter.CurrentSettlementKey);
            return world.Actors.Get(Residents.BodyOf(world.NpcSeeds.First(n => n.Role == role && n.Home.Equals(here)).Id));
        }

        public static void Travel(DomainSimulationAdapter adapter, WorldState world, ulong settlement) =>
            Assert.That(adapter.TryTravelToSettlement(NameOf(world, settlement), out var road), Is.True, road);

        /// <summary>Goes to the story's delve and puts its dwellers where the scene puts them.</summary>
        public static DelveGround EnterTheDelve(DomainSimulationAdapter adapter, WorldState world)
        {
            ulong delve = world.MainQuest.FinalDelveId;
            if (adapter.CurrentSettlementKey != delve) Travel(adapter, world, delve);
            var ground = DelveGround.For(TownPlan.At(world.Overland,
                world.Overland.Settlements.First(s => s.Id.Value == delve).TilePosition).Seed);
            var spots = new List<UnityEngine.Vector3>();
            foreach (var spot in ground.Dwellers())
            {
                var (x, z) = ground.ToTown(spot);
                spots.Add(new UnityEngine.Vector3(x, 0f, z));
            }
            adapter.EnsureDungeonDwellers(spots, null);
            Walk(adapter, ground.ToTown(ground.Middle(ground.First)));
            return ground;
        }

        /// <summary>The first-person body stands here now, in metres from the middle of the place.</summary>
        public static void Walk(DomainSimulationAdapter adapter, (float X, float Z) spot) =>
            adapter.UpdateQuestGuidancePlayerLocalPosition(new GridPosition(
                UnityEngine.Mathf.RoundToInt(spot.X), UnityEngine.Mathf.RoundToInt(spot.Z)));

        public static TownPlan PlanOf(DomainSimulationAdapter adapter, WorldState world) => TownPlan.At(world.Overland,
            world.Overland.Settlements.First(s => s.Id.Value == adapter.CurrentSettlementKey).TilePosition);

        /// <summary>Goes in by the door of a house, to the free spot nearest the middle of its front room.</summary>
        public static void StepInto(DomainSimulationAdapter adapter, WorldState world, int house)
        {
            var spot = PlanOf(adapter, world).Room(house)[0];
            Walk(adapter, (spot.X, spot.Y));
        }

        /// <summary>Steps up to whoever sells the most in this town, close enough to hand something over.</summary>
        public static ActorRecord AtTheCounter(DomainSimulationAdapter adapter, WorldState world)
        {
            var trader = Resident(adapter, world, NpcRole.Merchant);
            var middle = adapter.BillboardOriginCell();
            adapter.StandAt(trader.Position.X - middle.X, trader.Position.Y - middle.Y);
            adapter.ChooseTrader(trader.Id.Value);
            return trader;
        }

        public static GridPosition Body(DomainSimulationAdapter adapter, WorldState world) =>
            CompanionService.PlayerCell(world, Player(world));

        public static ActorRecord Dweller(DomainSimulationAdapter adapter, WorldState world)
        {
            var here = new SettlementId(adapter.CurrentSettlementKey);
            return world.Actors.Get(Residents.BodyOf(world.NpcSeeds.First(n => n.Role == NpcRole.Outlaw && n.Home.Equals(here)).Id));
        }

        public static void Hurt(ActorRecord actor, int leave) =>
            actor.ApplyVitals(actor.Vitals.WithHealth(new VitalStat(leave, actor.Vitals.Health.Max)));
    }
}
#endif
