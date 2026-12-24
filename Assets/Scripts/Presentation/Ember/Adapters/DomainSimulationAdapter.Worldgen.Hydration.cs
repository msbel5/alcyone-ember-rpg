using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Data.Quests;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.Worldgen;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        private void HydrateGeneratedWorld(EmberCrpg.Simulation.Worldgen.GeneratedWorld generated)
        {
            HydrateSites(generated);
            HydrateFactions(generated);
            HydrateNpcs(generated);
            HydrateHistory(generated);
            SeedWorldQuests(); // F2/quest variety: kill + visit quests join the forge errand
            MovePlayerToStartingSettlement();
            OpenTown();
        }

        private TownPlan _town; // the place the player is in

        /// <summary>
        /// The place the player is in becomes solid: people there walk round the walls the scene is built from,
        /// live in those houses and work the fields between them. Never saved, so it runs after every load and
        /// arrival too. A failure costs walls, not the session (marathon-FAIL 2026-07-26).
        /// shortcut: every other town is walked as open ground until the player is there, give each its own
        /// blocked cells when somebody can watch one from afar.
        /// </summary>
        private void OpenTown()
        {
            _world.Blocked ??= new BlockedCellSet();
            _world.Blocked.Clear();
            _town = null;
            if (_world.OpenLand != null) return; // no walls, and nobody's home
            try
            {
                var plan = TownPlan.At(_world.Overland, ResolvePlayerOverlandTile());
                plan?.BlockWalls(BillboardOrigin(), _world.Blocked);
                if (plan?.Kind == EmberCrpg.Domain.Overland.SettlementKind.Dungeon)
                    EmberCrpg.Simulation.World.DelveGround.For(plan.Seed).BlockWalls(BillboardOrigin(), _world.Blocked, DelveDoorOpen, _world.IsShortAdventure);
                _town = plan;
                if (Town != null) EmberCrpg.Simulation.Interaction.TownThings.HangDoors(Town, _world.Blocked);
                EmberCrpg.Simulation.Interaction.ComfortRules.StandUp(_world); // whoever comes here or loads is on their feet
                EmberCrpg.Simulation.Living.TownWorkplaces.Ensure(_world, CurrentSettlementOrStart);
                if (_world.IsShortAdventure && _world.MainQuest.ReturnedHome && AtHome) // a game finished before the three had bodies
                    EmberCrpg.Simulation.Quest.Homecoming.MoveIn(_world, StartingSettlement);
                EmberCrpg.Simulation.Living.TownHousing.GiveEverybodyABed(_world, plan, CurrentSettlementOrStart);
                ListTownPrices();
                OpenTheCounters();
                var middle = BillboardOrigin();
                EmberCrpg.Simulation.Living.TownAnimals.Settle(_world, plan, CurrentSettlementOrStart, middle, FarmersHere(),
                    Ground == null ? (System.Func<int, int, bool>)null : (x, z) => !Ground.At(WorldSpot.At(middle).Moved(x, z, Ground.Map)).IsWater);
            }
            catch (System.Exception ex) { UnityEngine.Debug.LogError("[Town] laying out the place failed: " + ex); }
        }

        private int FarmersHere()
        {
            int farmers = 0;
            foreach (var seed in _world.NpcSeeds) if (seed != null && seed.Role == EmberCrpg.Domain.Worldgen.NpcRole.Farmer && seed.Home.Equals(CurrentSettlementOrStart)) farmers++;
            return farmers;
        }

        /// <summary>Where a load may put the player. A delve has one floor and no outside, and its rooms stood
        /// elsewhere in older versions, so a spot that does not lead to its first room becomes the entrance.</summary>
        public UnityEngine.Vector3 SafeSpot(UnityEngine.Vector3 saved)
        {
            if (_world.OpenLand != null)
            {
                if (_world.Journey is { OnBoard: true }) return saved;
                saved.y = UnityEngine.Mathf.Max(saved.y, HeightAt(saved.x, saved.z) + 0.05f); // on the ground, never under it
                return saved;
            }
            if (_world.Overland == null
                || TownPlan.At(_world.Overland, ResolvePlayerOverlandTile())?.Kind != EmberCrpg.Domain.Overland.SettlementKind.Dungeon) return saved;
            var spawn = EmberCrpg.Presentation.Ember.WorldDirector.RuntimePlayerSpawn.Position;
            var origin = BillboardOrigin();
            var cell = origin.Translate(UnityEngine.Mathf.RoundToInt(saved.x), UnityEngine.Mathf.RoundToInt(saved.z));
            var way = MovementService.RouteToward(cell, origin, _world.NavView);
            if (way.Outcome == MovementStepOutcome.NoRoute) return spawn;
            if (_world.NavView.IsWalkable(cell)) return new UnityEngine.Vector3(saved.x, spawn.y, saved.z);
            return new UnityEngine.Vector3(way.Position.X - origin.X, spawn.y, way.Position.Y - origin.Y); // off the wall, onto the floor
        }

        /// <summary>The height of the land in the scene, which stands on the ground in its middle.</summary>
        public float HeightAt(float x, float z)
        {
            if (Ground == null) return 0f;
            var middle = WorldSpot.At(BillboardOrigin());
            return (float)(Ground.At(middle.Moved(x, z, _world.Overland)).Height - Ground.At(middle).Height);
        }

        private void HydrateSites(EmberCrpg.Simulation.Worldgen.GeneratedWorld generated)
        {
            if (_world.Sites == null) _world.Sites = new SiteStore();
            for (int i = 0; i < generated.Regions.Count; i++)
            {
                var region = generated.Regions[i];
                var id = RegionSiteId(region.Id);
                if (_world.Sites.Contains(id)) continue;
                int x = (i % 10) * 96;
                int y = (i / 10) * 96;
                _world.Sites.Add(new SiteRecord(id, SiteKind.Region, region.Name, new GridPosition(x, y), new GridPosition(x + 80, y + 80)));
            }

            for (int i = 0; i < generated.Settlements.Count; i++)
            {
                var settlement = generated.Settlements[i];
                var id = SettlementSiteId(settlement.Id);
                if (_world.Sites.Contains(id)) continue;

                // COORDINATE MERGE (F1, architectural debt paid): the settlement site sits at its overland
                // tile's WORLD offset (tile × 40km, centred in the tile) instead of a compact (i%32)*12m
                // grid where every town overlapped every other. The domain grid and the walkable world now
                // share one coordinate space — cross-city grid distances are real metres, NPCs inherit their
                // town's true position via the site bounds, and the residency filter stops being load-bearing.
                int x, y;
                if (settlement.HasTilePosition)
                {
                    x = (settlement.TileX * 40000) + 20000;
                    y = (settlement.TileY * 40000) + 20000;
                }
                else
                {
                    x = (i % 32) * 12; // legacy worlds without tile data keep the old compact layout
                    y = (i / 32) * 12;
                }
                // Site spans the whole town (~1 cell ≈ 1 m) so NPC homes/day-spots spread across the settlement
                // and align with the building ring (8-24 m), instead of clumping inside a 2-6 m dot at the centre.
                int radius = settlement.Size == SettlementSize.Capital ? 28 : settlement.Size == SettlementSize.City ? 24 : settlement.Size == SettlementSize.Town ? 18 : 14;
                _world.Sites.Add(new SiteRecord(id, SiteKind.Settlement, settlement.Name, new GridPosition(x, y), new GridPosition(x + radius, y + radius)));

                // OYNANABILIRLIK: every settlement eats. Without a local larder the consumption
                // loop was invisible in play — the only wheat pile sat at a far-off anchor site,
                // so no generated town's civilians could ever reach a meal.
                var larder = new StockpileComponent(id);
                larder.Add("wheat", 150);
                _world.Stockpiles.Add(larder);
            }
        }

        private void HydrateFactions(EmberCrpg.Simulation.Worldgen.GeneratedWorld generated)
        {
            _world.Factions = new FactionStore();
            // OYNANABILIRLIK: RuntimeHistorySystem steers relations along the law/craft/trade
            // axes; generated factions carry no such tags, which silently killed runtime history
            // in production. Guarantee the axes by tagging the first three generated factions.
            string[] axisTags =
            {
                EmberCrpg.Simulation.World.RuntimeHistorySystem.CraftTag,
                EmberCrpg.Simulation.World.RuntimeHistorySystem.TradeTag,
                EmberCrpg.Simulation.World.RuntimeHistorySystem.LawTag,
            };
            for (int i = 0; i < generated.Factions.Count; i++)
            {
                var faction = generated.Factions[i];
                if (i < axisTags.Length && !faction.HasTag(axisTags[i]))
                    faction = new FactionRecord(faction.Id, faction.Name,
                        faction.Tags.Concat(new[] { axisTags[i] }));
                _world.Factions.Add(faction);
            }

            foreach (var relation in generated.FactionRelations)
                _world.Factions.WithReputation(relation.FactionA, relation.FactionB, relation.Reputation);

            if (!StartingFaction.IsEmpty)
            {
                foreach (var faction in generated.Factions)
                {
                    if (faction.Id.Equals(StartingFaction)) continue;
                    _world.Factions.WithReputation(StartingFaction, faction.Id, new FactionReputation(15));
                }
            }
        }

    }
}
