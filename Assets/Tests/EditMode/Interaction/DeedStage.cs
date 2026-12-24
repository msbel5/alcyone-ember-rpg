#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Interaction
{
    /// <summary>Puts the body of the player where a deed needs it, in the real town of the short adventure.</summary>
    internal static class DeedStage
    {
        public static TownThing Thing(DomainSimulationAdapter adapter, int house, FixtureKind kind, int which = 0)
            => (house < 0 ? TownThings.OfSquare(adapter.Town) : TownThings.OfHouse(adapter.Town, house)).Where(thing => thing.Id.Kind == kind).ElementAt(which);

        /// <summary>That far before the door, in the street. A negative number is inside.</summary>
        public static TownThing AtTheDoor(DomainSimulationAdapter adapter, int house, float metres = 1.2f)
        {
            var door = Thing(adapter, house, FixtureKind.Door);
            var place = adapter.Town.Plan.Buildings[house];
            adapter.StandAt(door.X + place.DoorX * metres, door.Z + place.DoorZ * metres);
            return door;
        }

        /// <summary>Beside something in a room, on a spot from which it can be reached.</summary>
        public static TownThing Beside(DomainSimulationAdapter adapter, TownThing thing)
        {
            for (int ring = 6; ring <= 16; ring += 2)
                for (int turn = 0; turn < 16; turn++)
                {
                    float x = thing.X + ring * 0.1f * (float)System.Math.Cos(turn * System.Math.PI / 8), z = thing.Z + ring * 0.1f * (float)System.Math.Sin(turn * System.Math.PI / 8);
                    var cell = adapter.Town.CellAt(x, z);
                    if (((IWorldNavigability)adapter.World).IsWalkable(cell) == false) continue;
                    adapter.StandAt(x, z);
                    if (adapter.Reaches(thing.Id)) return thing;
                }
            Assert.Fail($"nowhere to stand by {thing.Id}");
            return default;
        }

        /// <summary>A house in which people live and which has a chest, with somebody of it awake inside or not.</summary>
        public static int Home(DomainSimulationAdapter adapter, bool somebodyIn, System.Func<TownThing, bool> chest = null)
        {
            var town = adapter.Town;
            int house = Enumerable.Range(TownPlan.Services, town.Plan.Buildings.Count - TownPlan.Services).First(i => Household.Of(adapter.World, town, i).Count > 0
                && TownThings.OfHouse(town, i).Any(thing => thing.Id.Kind == FixtureKind.Chest && (chest == null || chest(thing))));
            foreach (var person in Household.Of(adapter.World, town, house))
                person.MoveTo(somebodyIn ? person.Home : town.Centre.Translate(30, 30));
            return house;
        }

        /// <summary>Nobody of the town is anywhere near, so nobody sees or hears anything.</summary>
        public static void SendEverybodyAway(DomainSimulationAdapter adapter)
        {
            foreach (var person in adapter.World.Actors.Records.ToList())
                if (person.Role != ActorRole.Player) person.MoveTo(person.Position.Translate(400, 400));
        }

        public static InventoryItem Give(WorldState world, string id, string name, int quantity = 1, ActorId owner = default)
        {
            ulong number = world.PlayerInventory.NextItemId().Value + 50_000UL;
            Assert.That(world.PlayerInventory.TryAdd(new InventoryItem(new ItemId(number), id, name, quantity, EquipmentSlot.None, 0, 0, owner)), Is.True);
            return world.PlayerInventory.Items.First(item => item.TemplateId == id && item.Owner.Equals(owner));
        }

        public static DeedResult Do(DomainSimulationAdapter adapter, Deed verb, FixtureId target, ItemId item = default, int quantity = 1)
            => adapter.Do(new DeedCommand(verb, target, item, quantity, agreed: true));

        /// <summary>All units of a kind that exist outside the shops, wherever they are.</summary>
        public static int CountOf(WorldState world, string id)
            => Heaps(world).Where(item => item.TemplateId == id).Sum(item => item.Quantity);

        public static IEnumerable<InventoryItem> Heaps(WorldState world)
            => world.PlayerInventory.Items.Concat(world.Fixtures.Rows.Where(row => row.Contents != null).SelectMany(row => row.Contents.Items)).Concat(world.LooseItems.Select(loose => loose.Item));
    }
}
#endif
