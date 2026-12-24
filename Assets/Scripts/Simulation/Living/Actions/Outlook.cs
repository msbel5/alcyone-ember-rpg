using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Living.Actions
{
    /// <summary>
    /// What a person without an errand goes by: the hour, the larders that hold food, the ripe fields and the crimes they
    /// saw. While none of it changes, and nothing about the person either, the answer to "what now?" is the one they gave a
    /// minute ago (<see cref="ActorRecord.IsIdleUnder"/>). A new hour asks everybody again. Food or a ripe field that was
    /// not there before asks those who can reach it. All of it is derived: a clock that starts anew asks everybody once more.
    /// </summary>
    internal sealed class Outlook
    {
        private static long _drawn; // never the same number twice, so a mark from another world or clock means nothing here

        // The stockpiles as they were seen last: how often each had changed by then, and whether it held food.
        private StockpileComponent[] _piles = new StockpileComponent[0];
        private int[] _changes = new int[0];
        private bool[] _food = new bool[0];
        private WorldState _world;
        private long _hour = -1;
        private int _sites = -1, _plants = -1, _soils = -1;

        /// <summary>Another number in every hour.</summary>
        public long Key { get; private set; }
        public List<string> Food { get; private set; } = new List<string>();
        public (FoodPileCache.Entry Larder, int Order)[] Larders { get; private set; } = Array.Empty<(FoodPileCache.Entry, int)>();
        public List<(PlantComponent Plant, SoilComponent Soil)> Ripe { get; private set; } = new List<(PlantComponent, SoilComponent)>();

        public void Look(WorldState world, GameTime now, IReadOnlyList<PlantSpeciesDef> plants)
        {
            long hour = now.TotalMinutes / GameTime.MinutesPerHour;
            bool anew = !ReferenceEquals(world, _world) || hour != _hour || _sites != (world.Sites?.Count ?? 0);
            (_world, _hour, _sites) = (world, hour, world.Sites?.Count ?? 0);

            if (anew || _plants != (world.Plants?.Changes ?? 0) || _soils != (world.Soils?.Changes ?? 0))
            {
                (_plants, _soils) = (world.Plants?.Changes ?? 0, world.Soils?.Changes ?? 0);
                var food = FoodPileCache.FoodTags(world);
                if (!food.SequenceEqual(Food)) (Food, anew) = (food, true);
                var before = Ripe;
                if (plants != null && plants.Count > 0) Ripe = FarmOperations.Ripe(world, plants);
                foreach (var field in Ripe)
                    if (!anew && !before.Contains(field)) WakeNear(world, field.Plant.Position, MovementService.RouteRadiusBudget);
            }
            LookAtTheStocks(world, anew);

            if (world.NpcMemory != null && world.NpcMemory.NewWitnesses.Count > 0)
            {
                foreach (var witness in world.NpcMemory.NewWitnesses) if (world.Actors.TryGet(witness, out var who)) who.Stir();
                world.NpcMemory.NewWitnesses.Clear();
            }
            if (!anew) return;
            Key = Interlocked.Increment(ref _drawn);
            world.Actors.WakeAll();
        }

        private void LookAtTheStocks(WorldState world, bool anew)
        {
            var piles = world.Stockpiles;
            int count = piles?.Count ?? 0;
            bool changed = anew || count != _piles.Length;
            if (changed) (_piles, _changes, _food) = (new StockpileComponent[count], new int[count], new bool[count]);
            for (int i = 0; i < count; i++)
            {
                var pile = piles[i];
                bool known = pile == _piles[i];
                if (known && (pile == null || pile.Changes == _changes[i])) continue;
                bool has = pile != null && Food.Exists(tag => pile.Get(tag) > 0), had = known && _food[i];
                changed |= !known || has != had;
                if (has && !had && !anew)
                    if (NeedConsumptionSystem.TryGetSiteCentre(world, pile.SiteId, out var middle)) WakeNear(world, middle, MovementService.RouteRadiusBudget + CommunalSeat.Reach);
                    else WakeNear(world, default, int.MaxValue);
                (_piles[i], _changes[i], _food[i]) = (pile, pile?.Changes ?? 0, has);
            }
            if (changed) Larders = FoodPileCache.ByPlace(FoodPileCache.Build(world, Food));
        }

        private static void WakeNear(WorldState world, GridPosition place, int reach)
        {
            foreach (var actor in world.Actors.Records) if (actor.Position.ChebyshevDistanceTo(place) <= reach) actor.Stir();
        }
    }
}
