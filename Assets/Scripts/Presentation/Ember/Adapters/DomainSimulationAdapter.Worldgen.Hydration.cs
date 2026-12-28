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
            EmberCrpg.Simulation.World.TownTrade.Open(_world);
            SeedWorldQuests(); // F2/quest variety: kill + visit quests join the forge errand
            MovePlayerToStartingSettlement();
            OpenTown();
        }

        private TownPlan _town; // the place the player is in
        private EmberCrpg.Simulation.World.DelveGround _delve; // its rooms, when it is one that lies under the ground

        /// <summary>
        /// The place the player is in becomes solid: people there walk round the walls the scene is built from,
        /// live in those houses and work the fields between them. Never saved, so it runs after every load and
        /// arrival too. A failure costs walls, not the session (marathon-FAIL 2026-07-26).
        /// shortcut: every other town is walked as open ground until the player is there, give each its own
        /// blocked cells when somebody can watch one from afar.
        /// </summary>
        private const int WoodsReach = 2400; // farther than anybody walks before the land is centred on them anew
        private void OpenTown()
        {
            _world.Blocked ??= new BlockedCellSet();
            _world.Blocked.Clear();
            if (Ground is { } land) _world.Blocked.Plant(cell => EmberCrpg.Simulation.WorldDirector.Woods.IsTrunk(land, cell), BillboardOrigin(), WoodsReach);
            _town = null;
            _delve = null;
            _wokenAt = null;
            int forgotten = EmberCrpg.Simulation.Living.TownFolk.Forget(_world, CurrentSettlementOrStart);
            if (forgotten > 0) UnityEngine.Debug.Log($"[folk] {forgotten} went back to their towns unmet, {FolkAbout()} are remembered.");
            if (_world.OpenLand != null) return; // no walls, and nobody's home
            try
            {
                var plan = TownPlan.Of(_world.Overland, CurrentSettlementOrStart) ?? TownPlan.At(_world.Overland, ResolvePlayerOverlandTile());
                plan?.BlockWalls(BillboardOrigin(), _world.Blocked);
                if (plan?.Layout.Grown != null) _world.Blocked.Ways = new WayFields(_world.Blocked, BillboardOrigin(), (int)plan.Layout.GroundRadius + 14);
                _delve = plan?.Kind == EmberCrpg.Domain.Overland.SettlementKind.Dungeon ? EmberCrpg.Simulation.World.DelveGround.For(plan.Seed) : null;
                _delve?.BlockWalls(BillboardOrigin(), _world.Blocked, DelveDoorOpen, _world.IsShortAdventure);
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

        private GridPosition? _wokenAt; // where the body stood when its street was last looked at

        /// <summary>Families of the town who are persons of the world now. Whoever shows people looks again when it changes.</summary>
        public int FolkAwake { get; private set; }

        private int FolkAbout()
        {
            int about = 0;
            foreach (var seed in _world.NpcSeeds) if (seed != null && EmberCrpg.Simulation.Living.TownFolk.IsFolk(seed.Id)) about++;
            return about;
        }

        // Every few steps the houses round the body are looked at, and who lives there is there.
        private void WakeTheStreet(GridPosition body)
        {
            if (_town?.Layout.Grown == null || _world.OpenLand != null || _wokenAt is { } last && last.ChebyshevDistanceTo(body) < 4) return;
            _wokenAt = body;
            int woken = EmberCrpg.Simulation.Living.TownFolk.Wake(_world, _town, CurrentSettlementOrStart, BillboardOrigin(), body);
            if (woken == 0) return;
            FolkAwake = FolkAbout();
            UnityEngine.Debug.Log($"[folk] town={CurrentSettlementKey} woken={woken} about={FolkAwake} of={_town.Layout.Grown.Facts.People}");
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
                || TownPlan.Of(_world.Overland, CurrentSettlementOrStart)?.Kind != EmberCrpg.Domain.Overland.SettlementKind.Dungeon) return saved;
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
                    // The tile of the map, which gives every place one of its own.
                    var tile = _world.Overland != null && _world.Overland.TryGetSettlement(settlement.Id, out var place) ? place.TilePosition : new GridPosition(settlement.TileX, settlement.TileY);
                    x = (tile.X * 40000) + 20000;
                    y = (tile.Y * 40000) + 20000;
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
                var facts = _world.Overland?.FactsOf(settlement.Id);
                larder.Add("wheat", 150 * (facts?.Provision ?? 100) / 100);
                if (facts != null && EmberCrpg.Simulation.World.TownTrade.GoodsOf(facts) is var own && own != "wheat") larder.Add(own, 40);
                _world.Stockpiles.Add(larder);
            }
            foreach (var delve in _world.MainQuest.Delves) // a ruin has a spot, and nobody who eats
            {
                int x = delve.TilePosition.X * 40000 + 20000, y = delve.TilePosition.Y * 40000 + 20000;
                _world.Sites.Add(new SiteRecord(SettlementSiteId(delve.Id), SiteKind.Settlement, delve.Name, new GridPosition(x, y), new GridPosition(x + 14, y + 14)));
            }
        }

        /// <summary>A power that lost its last town. Its people live on, it rules nothing.</summary>
        public const string FallenTag = "fallen";

        private void HydrateFactions(EmberCrpg.Simulation.Worldgen.GeneratedWorld generated)
        {
            _world.Factions = new FactionStore();
            // OYNANABILIRLIK: RuntimeHistorySystem steers relations along the law/craft/trade
            // axes; generated factions carry no such tags, which silently killed runtime history
            // in production. Guarantee the axes by tagging the first three generated factions.
            // In a world with a past only a power that still holds land has a watch. Crafts and carriers are guilds: they never
            // held any, so no war took it from them.
            var outcome = generated.Outcome;
            if (outcome != null)
            {
                var lord = outcome.LordOf.TryGetValue(StartingSettlement, out var own) ? own
                    : outcome.LordOf.Values.GroupBy(id => id).OrderByDescending(group => group.Count()).ThenBy(group => group.Key.Value).Select(group => group.Key).FirstOrDefault();
                foreach (var faction in generated.Factions)
                    _world.Factions.Add(!outcome.Standing.Contains(faction.Id) ? new FactionRecord(faction.Id, faction.Name, faction.Tags.Concat(new[] { FallenTag }))
                        : faction.Id.Equals(lord) ? new FactionRecord(faction.Id, faction.Name, faction.Tags.Concat(new[] { EmberCrpg.Simulation.World.RuntimeHistorySystem.LawTag })) : faction);
                ulong last = generated.Factions.Count == 0 ? 0UL : generated.Factions.Max(faction => faction.Id.Value);
                _world.Factions.Add(new FactionRecord(new FactionId(last + 1UL), "the Makers' Guild", new[] { EmberCrpg.Simulation.World.RuntimeHistorySystem.CraftTag }));
                _world.Factions.Add(new FactionRecord(new FactionId(last + 2UL), "the Carriers' Guild", new[] { EmberCrpg.Simulation.World.RuntimeHistorySystem.TradeTag }));
            }
            string[] axisTags =
            {
                EmberCrpg.Simulation.World.RuntimeHistorySystem.CraftTag,
                EmberCrpg.Simulation.World.RuntimeHistorySystem.TradeTag,
                EmberCrpg.Simulation.World.RuntimeHistorySystem.LawTag,
            };
            for (int i = 0; i < generated.Factions.Count && outcome == null; i++)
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
