using System.Linq;
using EmberCrpg.Data.Quests;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.Quest;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter : IQuestGuidanceSource, IQuestGuidanceTracker
    {
        private GridPosition? _questGuidancePlayerPosition;
        private (float X, float Z)? _bodyMetres; // the same to the centimetre, from the middle of the place

        private int _bodyFloor;

        /// <summary>Where the first-person body stands, in metres from the middle of the place.</summary>
        /// <param name="y">How high its feet are over the ground of the town. That tells upstairs from downstairs.</param>
        public void StandAt(float x, float z, float y = 0f)
        {
            _bodyFloor = _world?.OpenLand == null && _town != null ? _town.FloorAt(x, y, z) : 0;
            UpdateQuestGuidancePlayerLocalPosition(new GridPosition((int)System.Math.Round(x), (int)System.Math.Round(z), _bodyFloor));
            _bodyMetres = (x, z);
            WalkTheRound(x, z);
        }

        public void UpdateQuestGuidancePlayerLocalPosition(GridPosition localPosition)
        {
            var origin = BillboardOrigin();
            _bodyMetres = (localPosition.X, localPosition.Y);
            _questGuidancePlayerPosition = origin.Plus(localPosition);
            CompanionService.RecordPlayerCell(_world, _questGuidancePlayerPosition.Value);
            if (Strays.Follow(_world, SettlementSiteId(CurrentSettlementOrStart)) is { } goat) PaidWork.BroughtHome(_world, goat.Id, LogCombat);
            WakeTheStreet(_questGuidancePlayerPosition.Value);
        }

        public QuestGuidanceRow ReadQuestGuidance()
        {
            if (_world?.Actors == null || _world.Quests == null) return QuestGuidanceRow.None;
            if (_world.OpenLand != null && _world.Journey != null) return RoadGuidance();
            if (_world.IsShortAdventure) return _world.OpenLand != null ? RoadGuidance() : PersonalStoryGuidance();
            return _world.MainQuest.FinalDelveId == 0UL ? ErrandGuidance() : MainGuidance(); // a world without a story has only its errands
        }

        public QuestGuidanceRow ReadSideGuidance()
        {
            if (_world?.Actors == null || _world.Quests == null || _world.OpenLand != null) return QuestGuidanceRow.None;
            if (WorkGuidance() is { HasTarget: true } work) return work;
            return _world.IsShortAdventure ? NearestDungeonRow() : _world.MainQuest.FinalDelveId == 0UL ? QuestGuidanceRow.None : ErrandGuidance();
        }

        // The story of the large world: what comes next, and where that is. No more than the player has been told.
        private QuestGuidanceRow MainGuidance()
        {
            const string title = "The Name of the Ember";
            var quest = _world.MainQuest;
            string map = $"Travel with the map ({Inputs.EmberKeys.Name("worldmap")}).";
            if (quest.IsComplete) return QuestGuidanceRow.None;
            if (quest.Act == 2)
            {
                const string read = "Read the inscription";
                var reader = InscriptionReader();
                if (reader == null) return new QuestGuidanceRow(true, title, "Nobody you can reach reads the old copper. Sleep over the pieces, and try it yourself.", "the copper", 0, string.Empty, step: read);
                return RowOf(reader, _world.Actors.Get(ActorIdOf(reader.Id)), title, read, where => $"Bring the copper to {reader.Name} {where}.");
            }
            var asked = (Near(), _world.Time.TotalMinutes, CurrentSettlementKey, quest.Act, quest.InscriptionsFound, DelveDoorOpen);
            if (!asked.Equals(_mainFor)) (_mainFor, _main) = (asked, ToTheNextDelve(title, map)); // the page asks with every picture
            return _main;
        }

        private (System.Collections.Generic.Dictionary<ulong, int>, long, ulong, int, int, bool) _mainFor;
        private QuestGuidanceRow _main;

        private QuestGuidanceRow ToTheNextDelve(string title, string map)
        {
            var quest = _world.MainQuest;
            var goal = StoryWays.Ahead(_world, Near()).FirstOrDefault();
            if (goal == null) return QuestGuidanceRow.None;
            bool pieces = quest.Act == 1;
            string step = pieces ? $"Recover inscription {quest.InscriptionsFound + 1}/{quest.RequiredInscriptions}" : "Face the Warden";
            if (goal.Id.Equals(CurrentSettlementOrStart))
                return new QuestGuidanceRow(true, title, pieces ? "Search the chest in the first room for the copper." : DelveDoorOpen ? "The seal is open. Face the Warden."
                    : "A key from a side room opens the sealed door. The Warden waits behind it.", goal.Name, 0, string.Empty, "tiles", step: step);
            int minutes = MinutesTo(goal.Id.Value);
            string what = pieces ? $"A piece of the copper lies in {goal.Name}" : $"The Warden waits in {goal.Name}";
            return new QuestGuidanceRow(true, title, minutes < 0 ? $"{what}. {PlanJourney(goal.Id.Value).Refusal}" : $"{what}, {DaysAway(RoadNetwork.DaysOf(minutes), DirectionTo(goal.Id.Value))}. {map}",
                goal.Name, minutes < 0 ? -1 : RoadNetwork.DaysOf(minutes), DirectionTo(goal.Id.Value), "tiles", goal.Id.Value, step);
        }

        // What was agreed for pay comes before an errand that nobody has taken, and of two the one that is due first.
        private QuestGuidanceRow WorkGuidance()
        {
            var work = _world.WorldContracts.Where(row => row.State == WorkState.Open).OrderBy(row => row.DeadlineDay).ThenBy(row => row.Id.Value).FirstOrDefault();
            if (work == null || !_world.Actors.TryGet(ActorIdOf(work.GiverNpcId), out var giver)) return QuestGuidanceRow.None;
            string due = $" Day {work.DeadlineDay} at the latest.";
            if (PaidWork.IsReady(_world, work)) return RowOf(SeedOf(giver.Id), giver, work.Title, "collect your pay", where => $"Tell {giver.Name} ({where})." + due);
            switch (work.Template)
            {
                case WorldQuestTemplate.Kill when _world.Actors.TryGet(ActorIdOf(work.TargetNpcId), out var mark):
                    return RowOf(SeedOf(mark.Id), mark, work.Title, "hunt", where => $"Put an end to {mark.Name} ({where})." + due);
                case WorldQuestTemplate.Stores:
                    string way = DirectionTo(work.TargetSettlementId.Value);
                    int minutes = work.TargetSettlementId.Equals(CurrentSettlementOrStart) ? 0 : MinutesTo(work.TargetSettlementId.Value), days = minutes < 0 ? -1 : RoadNetwork.DaysOf(minutes);
                    return new QuestGuidanceRow(true, work.Title, $"The merchants of {work.TargetSettlementName} sell wheat{(days == 0 ? ", and you are there" : days < 0 ? ", but no way leads there now" : ", " + DaysAway(days, way))}." + due,
                        work.TargetSettlementName, days, way, "tiles", days == 0 ? 0UL : work.TargetSettlementId.Value, "buy wheat");
                case WorldQuestTemplate.Stray: // nobody can say more, and to look for it is the work
                    return new QuestGuidanceRow(true, work.Title, $"Somebody saw the goat {work.Hint}. Lead it back to the pasture." + due, "the goat", 0, work.Hint, step: "find");
                default:
                    return RowOf(SeedOf(giver.Id), giver, work.Title, "see to the wound", where => $"See to the wound of {giver.Name} ({where})." + due);
            }
        }

        private (ulong Town, long Hour, bool Taken) _smithFor;
        private ActorId _smith;

        // A smith who has work: the one who gave it, or else the nearest, first of all in this town.
        private QuestGuidanceRow ErrandGuidance()
        {
            var state = _world.Quests.TryGet(QuestCatalog.ForgeIronIngotId, out var forge) ? forge : null;
            if (state is { IsComplete: true }) return _world.MainQuest.FinalDelveId == 0UL ? NearestDungeonRow() : QuestGuidanceRow.None;
            var asked = (CurrentSettlementKey, _world.Time.TotalMinutes / 60L, state != null);
            if (!asked.Equals(_smithFor) || !_world.Actors.TryGet(_smith, out var body) || !body.IsAlive) (_smithFor, _smith) = (asked, FindSmith());
            if (!_world.Actors.TryGet(_smith, out var smith)) return _world.MainQuest.FinalDelveId == 0UL ? NearestDungeonRow() : QuestGuidanceRow.None;
            return RowOf(ResolveNpcForActor(smith), smith, state == null ? "Quest Lead" : "Quest Marker", null, where =>
                state == null ? $"{smith.Name} keeps the forge and has work for willing hands ({where}). Stand close and press {Inputs.EmberKeys.Name("interact")} to speak."
                : state.IsTaskTriggered(0) ? $"Return the iron ingot to {smith.Name} ({where})."
                : $"Craft one iron ingot, then return to {smith.Name} ({where}).");
        }

        private ActorId FindSmith()
        {
            var giver = QuestInteractionService.GiverOf(_world);
            if (!giver.IsEmpty) return giver;
            var near = Near();
            ActorId best = default;
            var least = (int.MaxValue, 0, 0UL);
            foreach (var smith in _world.Actors.Records)
            {
                if (smith == null || smith.Role == ActorRole.Player || !smith.IsAlive) continue;
                var npc = ResolveNpcForActor(smith);
                if (!QuestInteractionService.IsForgeQuestGiver(_world, smith.Id, npc)) continue;
                int minutes = 0;
                if (!LivesHere(npc) && !near.TryGetValue(npc.Home.Value, out minutes)) continue; // across the water, and no ship goes there
                var far = (minutes, LivesHere(npc) ? DistanceFromPlayer(smith) : 0, smith.Id.Value);
                if (far.CompareTo(least) < 0) (best, least) = (smith.Id, far);
            }
            return best;
        }

        // An authored person without a home, and everybody in a world without a map, is simply here.
        private bool LivesHere(NpcSeedRecord npc) => npc == null || npc.Home.Equals(CurrentSettlementOrStart)
            || _world.Overland == null || !_world.Overland.TryGetSettlement(npc.Home, out _);

        // Metres in this town, days by road to another. The words say in which one.
        private QuestGuidanceRow RowOf(NpcSeedRecord npc, ActorRecord body, string title, string step, System.Func<string, string> line)
        {
            if (LivesHere(npc))
            {
                int metres = DistanceFromPlayer(body);
                string way = DirectionFromPlayer(body);
                return new QuestGuidanceRow(true, title, line(metres <= 0 ? "nearby" : $"{metres} m {way}"), body.Name, metres, way, "m", step: step);
            }
            _world.Overland.TryGetSettlement(npc.Home, out var town);
            int minutes = MinutesTo(town.Id.Value);
            string direction = DirectionTo(town.Id.Value);
            return new QuestGuidanceRow(true, title, line(minutes < 0 ? $"in {town.Name}, but no way leads there now" : $"in {town.Name}, {DaysAway(RoadNetwork.DaysOf(minutes), direction)}"),
                $"{body.Name}, {town.Name}", minutes < 0 ? -1 : RoadNetwork.DaysOf(minutes), direction, "tiles", town.Id.Value, step);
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

        // The nearest delve one can come to, whatever quest is open.
        private QuestGuidanceRow NearestDungeonRow()
        {
            if (_world?.Overland == null || _world.OpenLand != null) return QuestGuidanceRow.None;
            var near = Near();
            var delve = _world.Overland.Settlements.Where(place => place.Kind == EmberCrpg.Domain.Overland.SettlementKind.Dungeon && near.ContainsKey(place.Id.Value))
                .OrderBy(place => near[place.Id.Value]).ThenBy(place => place.Id.Value).FirstOrDefault();
            if (delve == null) return QuestGuidanceRow.None;
            bool here = delve.Id.Equals(CurrentSettlementOrStart);
            int days = here ? 0 : RoadNetwork.DaysOf(MinutesTo(delve.Id.Value));
            string direction = DirectionTo(delve.Id.Value);
            return new QuestGuidanceRow(true, "Delve Lead", here
                ? $"You are in {delve.Name}. {(DelveDoorOpen ? "Its sealed door is open." : "A key from a side room opens its sealed door.")} The ladder in the first room leads out."
                : $"Nearest delve: {delve.Name}, {DaysAway(days, direction)}. Travel with the map ({Inputs.EmberKeys.Name("worldmap")}).", delve.Name, days, direction, "tiles", here ? 0UL : delve.Id.Value);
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

        private int DistanceFromPlayer(ActorRecord target) => DistanceFromPlayer(target.Position);

        private int DistanceFromPlayer(GridPosition target)
        {
            return TryGetGuidancePlayerPosition(out var playerPosition)
                ? playerPosition.ChebyshevDistanceTo(target)
                : 0;
        }

        private string DirectionFromPlayer(ActorRecord target) => DirectionFromPlayer(target.Position);

        private string DirectionFromPlayer(GridPosition target)
        {
            if (!TryGetGuidancePlayerPosition(out var playerPosition))
                return "nearby";

            int dx = target.X - playerPosition.X;
            int dy = target.Y - playerPosition.Y;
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
    }
}
