using EmberCrpg.Data.Quests;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Quest;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter : IQuestGuidanceSource, IQuestGuidanceTracker
    {
        private GridPosition? _questGuidancePlayerPosition;
        private (float X, float Z)? _bodyMetres; // the same to the centimetre, from the middle of the place

        /// <summary>Where the first-person body stands, in metres from the middle of the place.</summary>
        public void StandAt(float x, float z)
        {
            UpdateQuestGuidancePlayerLocalPosition(new GridPosition((int)System.Math.Round(x), (int)System.Math.Round(z)));
            _bodyMetres = (x, z);
        }

        public void UpdateQuestGuidancePlayerLocalPosition(GridPosition localPosition)
        {
            var origin = BillboardOrigin();
            _bodyMetres = (localPosition.X, localPosition.Y);
            _questGuidancePlayerPosition = new GridPosition(
                origin.X + localPosition.X,
                origin.Y + localPosition.Y);
            CompanionService.RecordPlayerCell(_world, _questGuidancePlayerPosition.Value);
            WakeTheStreet(_questGuidancePlayerPosition.Value);
        }

        public QuestGuidanceRow ReadQuestGuidance()
        {
            if (_world?.Actors == null || _world.Quests == null)
                return QuestGuidanceRow.None;

            if (_world.OpenLand != null) return RoadGuidance();
            if (_world.IsShortAdventure) return PersonalStoryGuidance();

            var state = _world.Quests.TryGet(QuestCatalog.ForgeIronIngotId, out var forgeState)
                ? forgeState
                : null;
            if (state != null && state.IsComplete)
                return NearestDungeonRow(); // F5: the errand is done — guide the explorer to the dark
            if (!TryFindForgeQuestGiver(out var actor, out var npc))
                return NearestDungeonRow();

            // Cross-settlement quests speak OVERLAND (tiles between home settlements). Domain site placement
            // is compact — every town's local grid overlaps — so raw grid distance toward a giver who lives
            // 11 tiles away read "80m east" and pointed at empty ground. Local metres only when the giver
            // actually lives where the player stands.
            int distance;
            string direction;
            string unit;
            var here = CurrentSettlementOrStart;
            if (npc != null && !npc.Home.Equals(here)
                && TryGetSettlementTile(npc.Home, out int gtx, out int gty)
                && TryGetSettlementTile(here, out int htx, out int hty))
            {
                distance = new GridPosition(gtx, gty).ChebyshevDistanceTo(new GridPosition(htx, hty));
                direction = OverlandDirection(gtx - htx, gty - hty);
                unit = "tiles";
            }
            else
            {
                distance = DistanceFromPlayer(actor);
                direction = DirectionFromPlayer(actor);
                unit = "m";
            }

            var title = state == null ? "Quest Lead" : "Quest Marker";
            var line = BuildForgeGuidanceLine(state, actor.Name, distance, direction, unit);
            return new QuestGuidanceRow(true, title, line, actor.Name, distance, direction, unit);
        }

        // Between two places only the way matters.
        private QuestGuidanceRow RoadGuidance()
        {
            string map = Inputs.EmberKeys.Name("worldmap");
            if (WayAhead(out float bearing) && _world.Overland.TryGetSettlement(new SettlementId(_world.Journey.To), out var goal))
            {
                int days = (_world.Journey.MinutesLeft + EmberCrpg.Simulation.Overland.RoadNetwork.DayMinutes - 1) / EmberCrpg.Simulation.Overland.RoadNetwork.DayMinutes;
                string way = Compass(bearing);
                string line = _world.Journey.OnBoard ? $"The ship holds its course {way}. Go on with the map ({map})."
                    : HasLeftTheWay ? $"You have left your way to {goal.Name}. Plan a new one with the map ({map})."
                    : $"Your way to {goal.Name} goes on {way}. Go on with the map ({map}), or walk.";
                return new QuestGuidanceRow(true, "On the road", line, goal.Name, days, way, "tiles");
            }
            return new QuestGuidanceRow(true, "On the road", $"You are in {PlaceInWords}. Open the map with {map}.", PlaceInWords, 0, string.Empty);
        }

        private static string Compass(float bearing)
        {
            string[] names = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            return names[(UnityEngine.Mathf.RoundToInt(bearing / 45f) % 8 + 8) % 8];
        }

        // F9: the delve row is its own HUD line now — quest state no longer gates dungeon discovery.
        public QuestGuidanceRow ReadDelveGuidance() => NearestDungeonRow();

        // F5/dungeon discovery ("dungeon bulamadım"): when the forge errand is complete or has no giver,
        // the compass row guides the EXPLORER — nearest Dungeon-kind settlement by overland tiles.
        private QuestGuidanceRow NearestDungeonRow()
        {
            var map = _world?.Overland;
            if (map == null) return QuestGuidanceRow.None;
            if (_world.OpenLand != null) return QuestGuidanceRow.None;
            if (!TryGetSettlementTile(CurrentSettlementOrStart, out int htx, out int hty))
                return QuestGuidanceRow.None;

            string bestName = null;
            int bestDist = int.MaxValue, bdx = 0, bdy = 0;
            for (int i = 0; i < map.Settlements.Count; i++)
            {
                var s = map.Settlements[i];
                if (s.Kind != EmberCrpg.Domain.Overland.SettlementKind.Dungeon) continue;
                int dx = s.TilePosition.X - htx, dy = s.TilePosition.Y - hty;
                int d = s.TilePosition.ChebyshevDistanceTo(new GridPosition(htx, hty));
                if (d < bestDist) { bestDist = d; bestName = s.Name; bdx = dx; bdy = dy; }
            }
            if (bestName == null) return QuestGuidanceRow.None;

            string direction = OverlandDirection(bdx, bdy);
            string line = bestDist == 0
                ? $"You are in {bestName}. {(DelveDoorOpen ? "Its sealed door is open." : "A key from a side room opens its sealed door.")} The ladder in the first room leads out."
                : $"Nearest delve: {bestName}, {DaysAway(bestDist, direction)}. Travel with the map ({Inputs.EmberKeys.Name("worldmap")}).";
            return new QuestGuidanceRow(true, "Delve Lead", line, bestName, bestDist, direction, "tiles");
        }

        private bool TryFindForgeQuestGiver(out ActorRecord actor, out NpcSeedRecord npc)
        {
            foreach (var candidate in _world.Actors.Records)
            {
                if (candidate.Role == ActorRole.Player)
                    continue;

                var candidateNpc = ResolveNpcForActor(candidate);
                if (!QuestInteractionService.IsForgeQuestGiver(_world, candidate.Id, candidateNpc))
                    continue;

                actor = candidate;
                npc = candidateNpc;
                return true;
            }

            actor = null;
            npc = null;
            return false;
        }

        private NpcSeedRecord ResolveNpcForActor(ActorRecord actor)
            => actor == null ? null : IsGenerated(actor.Id) ? SeedOf(actor.Id) : SeedOfUnplaced(actor.Name);

        private bool TryGetSettlementTile<TId>(TId id, out int tileX, out int tileY)
        {
            tileX = 0;
            tileY = 0;
            var map = _world?.Overland;
            if (map == null) return false;
            for (int i = 0; i < map.Settlements.Count; i++)
            {
                if (!map.Settlements[i].Id.Equals(id)) continue;
                var p = map.Settlements[i].TilePosition;
                tileX = p.X;
                tileY = p.Y;
                return true;
            }
            return false;
        }

        // Same compass convention as the overland map: tileY shrinks northward (atlas row 0 = north).
        internal static string OverlandDirection(int dx, int dy)
        {
            if (dx == 0 && dy == 0) return "here";
            string vertical = dy < 0 ? "north" : (dy > 0 ? "south" : string.Empty);
            string horizontal = dx < 0 ? "west" : (dx > 0 ? "east" : string.Empty);
            if (vertical.Length == 0) return horizontal;
            if (horizontal.Length == 0) return vertical;
            return vertical + "-" + horizontal;
        }

        private int DistanceFromPlayer(ActorRecord target)
        {
            return TryGetGuidancePlayerPosition(out var playerPosition)
                ? playerPosition.ChebyshevDistanceTo(target.Position)
                : 0;
        }

        private string DirectionFromPlayer(ActorRecord target)
        {
            if (!TryGetGuidancePlayerPosition(out var playerPosition))
                return "nearby";

            int dx = target.Position.X - playerPosition.X;
            int dy = target.Position.Y - playerPosition.Y;
            if (dx == 0 && dy == 0) return "nearby";

            // ACTOR-grid convention: ProjectActor maps grid +Y onto Unity +Z, and +Z is north (the
            // test-locked WorldSpaceProjection chain), so a LARGER target Y is NORTH of the player.
            // The previous dy<0=north line copied the OVERLAND row rule (tileY shrinks northward) into the
            // wrong space — the user proved it: walking compass-N grew a "5m north" quest distance.
            string vertical = dy > 0 ? "north" : (dy < 0 ? "south" : string.Empty);
            string horizontal = dx < 0 ? "west" : (dx > 0 ? "east" : string.Empty);
            if (vertical.Length == 0) return horizontal;
            if (horizontal.Length == 0) return vertical;
            return vertical + "-" + horizontal;
        }

        private bool TryGetPlayer(out ActorRecord player)
        {
            return _world.Actors.TryFirstByRole(ActorRole.Player, out player);
        }

        private bool TryGetGuidancePlayerPosition(out GridPosition position)
        {
            if (_questGuidancePlayerPosition.HasValue)
            {
                position = _questGuidancePlayerPosition.Value;
                return true;
            }

            if (TryGetPlayer(out var player))
            {
                position = player.Position;
                return true;
            }

            position = default;
            return false;
        }

        // F14: combat distance math reads the LIVE first-person body (the tracker-fed guidance position),
        // not the parked deterministic player actor — in a delve the actor sits at the plaza centre while
        // the rig walks the chamber; chase/reach/strike must follow the body. Headless proofs and tests
        // never push the tracker, so this falls back to the actor position there — both contexts honest.
        private GridPosition PlayerCombatPosition(ActorRecord player)
        {
            return TryGetGuidancePlayerPosition(out var live) ? live : player.Position;
        }

        private static string BuildForgeGuidanceLine(QuestState state, string actorName, int distance, string direction, string unit)
        {
            var range = distance <= 0 ? "nearby" : unit == "m" ? $"{distance} m {direction}" : DaysAway(distance, direction);
            if (state == null)
                return actorName + " keeps the forge and has work for willing hands (" + range + "). Stand close and press " + Inputs.EmberKeys.Name("interact") + " to speak.";
            if (state.IsTaskTriggered(0))
                return "Return the iron ingot to " + actorName + " (" + range + ").";
            return "Craft one iron ingot, then return to " + actorName + " (" + range + ").";
        }
    }
}
