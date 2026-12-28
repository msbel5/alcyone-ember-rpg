using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Composition;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>Narrow command port for overland fast travel (world map → settlement).</summary>
    public interface IWorldTravelSink
    {
        bool TryTravelToSettlement(string settlementName, out string message);
    }

    public sealed partial class DomainSimulationAdapter : IWorldTravelSink
    {
        // The settlement the player is in follows from the saved player actor, which stands in its middle. Between two
        // places there is none: WorldState.OpenLand then says where the party is.
        private SettlementId _currentSettlement;

        /// <summary>Empty in open land and on board: nobody of a town, no counter and no larder is at hand there.</summary>
        internal SettlementId CurrentSettlementOrStart
        {
            get
            {
                if (_world?.OpenLand != null) return default;
                if (!_currentSettlement.IsEmpty) return _currentSettlement;
                var derived = NearestSettlementToPlayer();
                return derived.IsEmpty ? StartingSettlement : derived;
            }
        }

        public ulong CurrentSettlementKey => CurrentSettlementOrStart.Value;

        /// <summary>Where the player's body is in the world, to the metre. A town counts as its middle.</summary>
        public WorldSpot PlayerSpot
        {
            get
            {
                if (_world?.OpenLand is { } middle && _world.Overland != null)
                {
                    var body = TryGetPlayer(out var player) ? CompanionService.PlayerCell(_world, player) : middle;
                    return WorldSpot.At(middle).Moved(body.X - middle.X, body.Y - middle.Y, _world.Overland);
                }
                var tile = ResolvePlayerOverlandTile();
                return new WorldSpot(tile.X, tile.Y);
            }
        }

        private WorldGround _ground;

        /// <summary>The land of this world. Null for a world without a geography.</summary>
        public WorldGround Ground
        {
            get
            {
                if (_world?.Overland == null) return null;
                if (_ground == null || !ReferenceEquals(_ground.Map, _world.Overland))
                    _ground = WorldGround.Of(_world.Overland, id => NeedConsumptionSystem.TryGetSiteCentre(_world, SettlementSiteId(id), out var middle) ? middle : (GridPosition?)null);
                return _ground;
            }
        }

        public Journey Journey => _world?.Journey;
        private RoadNetwork Roads => RoadNetwork.Of(_world?.Overland);
        private int Travellers => JourneyRules.PartyOf(_world);

        /// <summary>The way the party would take now, with its time and its price. The map shows it and the journey walks it.</summary>
        public RoutePlan PlanJourney(ulong settlementId, bool byLand = false)
            => _world?.Journey is { OnBoard: true } ? new RoutePlan { Refusal = $"You are at sea. The ship comes to {NextHarbour?.Name ?? "the shore"} first." }
                : Roads?.Plan(PlayerSpot, new SettlementId(settlementId), _world.Time.TotalMinutes, Travellers, byLand)
                ?? new RoutePlan { Refusal = "That place is not on your map." };

        /// <summary>Name lookup for proof drivers and tests. The game travels by settlement id.</summary>
        public bool TryBeginTravelToSettlement(string settlementName, out int travelDays, out string message)
        {
            var map = _world?.Overland;
            if (map != null && !string.IsNullOrWhiteSpace(settlementName))
                for (int i = 0; i < map.Settlements.Count; i++)
                    if (string.Equals(map.Settlements[i].Name, settlementName, System.StringComparison.OrdinalIgnoreCase))
                        return TryBeginTravel(map.Settlements[i].Id.Value, out travelDays, out message);
            travelDays = 0;
            message = "That place is not on your map.";
            return false;
        }

        /// <summary>
        /// The journey's one gate. A refusal changes nothing and its message says why. Setting out is an intention: the
        /// party leaves and nothing of the goal is there yet. <see cref="AdvanceTravelStep"/> brings it on.
        /// </summary>
        /// <param name="working">The party pays its passages with work, see <see cref="RoutePlan.ForWork"/>.</param>
        public bool TryBeginTravel(ulong settlementId, out int travelDays, out string message, bool byLand = false, bool working = false)
        {
            travelDays = 0;
            var map = _world?.Overland;
            if (map == null || !map.TryGetSettlement(new SettlementId(settlementId), out var settlement))
            {
                message = "That place is not on your map.";
                return false;
            }
            if (settlement.Id.Equals(CurrentSettlementOrStart))
            {
                message = "You are already in " + settlement.Name + ".";
                return false;
            }
            if (!MaySetOut(out message)) return false;
            var plan = PlanJourney(settlementId, byLand);
            if (working) plan = plan.ForWork();
            if (!plan.Found)
            {
                message = plan.Refusal;
                return false;
            }
            if (plan.Fare > _world.PlayerGold)
            {
                message = $"The passage costs {plan.Fare} gold and you have {_world.PlayerGold}. " + (PlanJourney(settlementId, byLand: true).Found ? "You could go by land, or work for it." : "You could work for it.");
                return false;
            }
            var from = PlayerSpot;
            JourneyRules.Begin(_world, plan, CurrentSettlementKey, settlement.Id, from);
            JourneyRules.Board(_world, Roads);
            StandInOpenLand(from);
            travelDays = System.Math.Max(1, plan.Days);
            message = "Travelling to " + settlement.Name + " — " + travelDays + (travelDays == 1 ? " day" : " days") + " on the road.";
            return true;
        }

        private bool MaySetOut(out string message)
        {
            if (!TryGetPlayer(out var player) || !player.IsAlive)
            {
                message = "You are in no state to travel.";
                return false;
            }
            return !IsPursued(out message);
        }

        // Land or water round a spot: nothing of a settlement, and only those who travel with the player.
        private void StandInOpenLand(WorldSpot spot)
        {
            _world.OpenLand = spot.Cell;
            _world.Camp = null;
            _currentSettlement = default;
            MoveParty(spot.Cell);
            OpenTown();
        }

        // The same people, not copies. The body's own path ends here and begins anew where the scene puts it.
        private void MoveParty(GridPosition cell, bool roundTheTable = false)
        {
            _world.PlayerTrail.Clear();
            _questGuidancePlayerPosition = null;
            _billboardOriginResolved = false; // NPC grid→world re-bases on the new middle
            if (TryGetPlayer(out var player)) player.MoveTo(cell);
            for (int i = 0; i < _world.CompanionIds.Count; i++)
                if (_world.Actors.TryGet(_world.CompanionIds[i], out var friend) && friend.IsAlive)
                    friend.MoveTo(roundTheTable ? CommunalSeat.For(cell, i) : cell);
        }

        // Whoever comes to a settlement, by the road, on foot or because they halted there, is simply in it.
        private void EnterSettlement(SettlementId id)
        {
            _world.OpenLand = null;
            _world.Camp = null;
            _currentSettlement = id;
            _billboardOriginResolved = false;
            OpenTown();
            var middle = CenterOfSite(SettlementSiteId(id));
            // In a town the party stands round the table in the middle of it.
            MoveParty(middle, roundTheTable: !_world.NavView.IsWalkable(middle));
            PayWhatThePlaceOwes();
        }

        /// <summary>The body has walked out of a place. The ground stays where it is, the people stay behind.</summary>
        public void LeaveOnFoot()
        {
            if (_world.OpenLand != null) return;
            _world.OpenLand = BillboardOrigin();
            _currentSettlement = default;
            OpenTown();
        }

        /// <summary>The place whose houses begin at most that far from the body, or none.</summary>
        public SettlementId PlaceNear(double metres)
        {
            var here = PlayerSpot;
            return _world.Overland != null && _world.Overland.TryGetTile(here.X, here.Y, out var tile) && tile.SettlementIds.Count > 0
                && MiddleOf(tile.SettlementIds[0]).MetresTo(here, _world.Overland) <= metres + ReachOf(tile.SettlementIds[0]) ? tile.SettlementIds[0] : default;
        }

        /// <summary>Metres from the middle of a place to its last houses.</summary>
        public float ReachOf(SettlementId place) => _world.Overland?.FactsOf(place) == null ? 70f : EmberCrpg.Simulation.WorldDirector.TownPlan.Of(_world.Overland, place).Layout.GroundRadius;

        public WorldSpot MiddleOf(SettlementId id) => WorldSpot.At(CenterOfSite(SettlementSiteId(id)));

        /// <summary>The body walks into a place. The party is where it is, and nobody is owed anything before they come
        /// between the houses (<see cref="ComeBetweenTheHouses"/>).</summary>
        public void EnterOnFoot(SettlementId id)
        {
            _world.OpenLand = null;
            _world.Camp = null;
            _currentSettlement = id;
            _billboardOriginResolved = false;
            if (TryGetPlayer(out var player)) player.MoveTo(CenterOfSite(SettlementSiteId(id))); // the record says which place it is
            OpenTown();
        }

        /// <summary>Down the ladder of a delve one has come to on foot.</summary>
        public void ClimbDown(SettlementId delve)
        {
            if (_world.Journey is { } journey && journey.To == delve.Value) EndJourney(journey);
            EnterSettlement(delve);
        }

        /// <summary>The bearing of the next stretch of the way, clockwise from north. False without a journey.</summary>
        public bool WayAhead(out float bearing)
        {
            bearing = 0f;
            if (_world.Journey is not { IsAtGoal: false } journey) return false;
            var (east, north) = PlayerSpot.To(new WorldSpot(journey.Now.X, journey.Now.Y), _world.Overland);
            bearing = UnityEngine.Mathf.Atan2((float)east, (float)north) * UnityEngine.Mathf.Rad2Deg;
            return true;
        }

        /// <summary>On foot or by the road, it is the same arrival.</summary>
        public void ComeBetweenTheHouses()
        {
            if (_world.Journey is { } journey && journey.To == CurrentSettlementKey) EndJourney(journey);
            PayWhatThePlaceOwes();
        }

        /// <summary>The middle of the scene follows a body that has walked far. Nobody and nothing moves in the world.</summary>
        public void MoveMiddle(GridPosition cell)
        {
            _world.OpenLand = cell;
            _world.Blocked?.MoveWood(cell);
            if (TryGetPlayer(out var player)) player.MoveTo(cell);
        }

        /// <summary>Neither the road nor a bed is for someone with a foe behind them.</summary>
        public bool IsPursued(out string message)
        {
            var foe = WorldEncounterEnemy();
            bool pursued = foe != null && foe.IsAlive;
            message = pursued ? foe.Name + " is on your heels. End the fight or get clear of it first." : null;
            return pursued;
        }

        /// <summary>The end of the road. Does nothing while a part of it still lies ahead.</summary>
        public void ArriveAtDestination()
        {
            var journey = _world.Journey;
            if (journey == null || !journey.IsAtGoal) return;
            EndJourney(journey);
            EnterSettlement(new SettlementId(journey.To));
        }

        private void EndJourney(Journey journey)
        {
            _world.Journey = null;
            _world.Events?.Append(new Domain.World.WorldEvent(_world.Time, Domain.World.WorldEventKind.ChronicleEvent, default, SettlementSiteId(new SettlementId(journey.To)),
                $"journey_ended minutes:{journey.Spent}"));
        }

        /// <summary>What the place and its people owe a traveller who has come there, on whatever way.</summary>
        private void PayWhatThePlaceOwes()
        {
            if (_world.Overland.TryGetSettlement(CurrentSettlementOrStart, out var here) && here.Kind == SettlementKind.Shrine)
                CompleteWorldQuest(ShrinePilgrimageQuestId, 40, "Pilgrimage complete");
            FinishHomecoming();
        }

        /// <summary>
        /// The journey goes on by one stretch of at most ten minutes: the clock runs, then the party is as far as those
        /// minutes led it. Everything that travels uses this. Returns whether the road goes on.
        /// </summary>
        public bool AdvanceTravelStep(int most = JourneyRules.StretchMinutes)
        {
            var journey = _world.Journey;
            if (most <= 0 || journey?.Status != JourneyStatus.Underway || journey.IsAtGoal) return false;
            int minutes = System.Math.Min(most, JourneyRules.NextStretch(journey));
            // Older saves can have an answered event at the leg end. Cross the boundary without charging time twice.
            if (minutes > 0)
            {
                RunTheClock(minutes);
            }
            string halted = JourneyRules.Walk(_world, Roads, minutes, Ground);
            _world.OpenLand = _world.Journey.Spot(_world.Overland).Cell;
            _world.Blocked?.MoveWood(_world.OpenLand.Value);
            MoveParty(_world.OpenLand.Value);
            if (halted != null)
            {
                StandAtTheHalt();
                EmberCrpg.Presentation.Ember.UI.InGame.HudNotice.Show(halted);
            }
            return _world.Journey.Status == JourneyStatus.Underway && !_world.Journey.IsAtGoal;
        }

        /// <summary>
        /// The party stops where it is. The clock and the way already gone stay as they are, and a second word changes
        /// nothing. In a settlement on the way one stands in that settlement.
        /// </summary>
        public bool HaltJourney()
        {
            var journey = _world.Journey;
            if (journey == null || journey.IsAtGoal || journey.Status == JourneyStatus.Halted) return false;
            JourneyRules.Halt(_world);
            StandAtTheHalt();
            return true;
        }

        private void StandAtTheHalt()
        {
            var spot = _world.Journey.Spot(_world.Overland);
            var town = _world.Journey.OnBoard ? default : SettlementAt(spot);
            if (town.IsEmpty) StandInOpenLand(spot);
            else EnterSettlement(town);
        }

        /// <summary>Gold the next step will cost beyond what was agreed to, because the party has grown.</summary>
        public int MoreForThePassage => JourneyRules.MoreForThePassage(_world);

        /// <summary>On along the way that was agreed to. Whoever has left the spot of the halt needs a new plan first. The message
        /// is why not, or what has become of the passage meanwhile.</summary>
        /// <param name="agreed">The player has seen <see cref="MoreForThePassage"/> and pays it.</param>
        public bool TryResumeJourney(out string message, bool agreed = false)
        {
            var journey = _world.Journey;
            message = "There is no journey to go on with.";
            if (journey == null || !MaySetOut(out message)) return false;
            if (HasLeftTheWay)
            {
                message = "You have left the spot where you halted. Look at the map for the way from here.";
                return false;
            }
            message = JourneyRules.Resume(_world, Roads, agreed, out string word);
            if (message != null) return false;
            message = word;
            StandInOpenLand(journey.Spot(_world.Overland));
            return true;
        }

        /// <summary>The body is farther from the halt than a camp is wide, or in another place than the one it halted in.</summary>
        public bool HasLeftTheWay
        {
            get
            {
                if (_world.Journey is not { } journey || journey.OnBoard) return false;
                var halt = journey.Spot(_world.Overland);
                var town = SettlementAt(halt);
                return town.IsEmpty ? PlayerSpot.MetresTo(halt, _world.Overland) > CampMetres : !town.Equals(CurrentSettlementOrStart);
            }
        }

        private const double CampMetres = 60d, TownMetres = 600d;

        /// <summary>
        /// A fire where the body stands. Says why not, or what the night will be like. On board one sleeps below, without one.
        /// </summary>
        public bool MakeCamp(out string message)
        {
            int hours = RestHoursUntilDawn(), meals = JourneyRules.Meals(_world);
            string supper = $"It is {hours} hours to the dawn. Meals in the pack: {meals}, eaten by then: {System.Math.Min(meals, Travellers)} of {Travellers}.";
            message = supper;
            if (_world.Journey is { OnBoard: true }) return true;
            if (_world.OpenLand != null && RoadEvents.IsDemand(_world) && ReadRoad() is { } demand && _world.Actors.TryGet(demand.Person, out var waits))
            {
                message = waits.Name + " is still waiting for an answer. Nobody sleeps here before that.";
                return false;
            }
            var here = PlayerSpot;
            if (Ground != null)
            {
                double lowest = double.MaxValue, highest = double.MinValue;
                foreach (var (east, north) in new[] { (0, 0), (3, 0), (-3, 0), (0, 3), (0, -3) })
                {
                    var under = Ground.At(here.Moved(east, north, _world.Overland));
                    if (under.IsWater)
                    {
                        message = "The ground is under water here. Find a dry spot for the camp.";
                        return false;
                    }
                    lowest = System.Math.Min(lowest, under.Height);
                    highest = System.Math.Max(highest, under.Height);
                }
                if (highest - lowest > SteepMetres)
                {
                    message = "The ground is too steep here. Find a level spot for the camp.";
                    return false;
                }
            }
            _world.Camp = here.Cell;
            message = "You make camp. " + supper;
            return true;
        }

        private const double SteepMetres = 2.5d; // over the six metres that a camp takes

        /// <summary>The night by the fire, or below deck, is over.</summary>
        public string BreakCamp()
        {
            string place = PlaceInWords.Replace("open land, ", string.Empty);
            string weather = EmberCrpg.Presentation.Ember.WorldDirector.RuntimeWeatherMirror.Kind;
            StudyTheCopper();
            JourneyRules.CampNight(_world, place, weather == "clear" ? "Nothing came but the stars" : "Nothing came but the " + weather);
            int meals = JourneyRules.Meals(_world);
            return "Day breaks. " + (meals == 0 ? "The last of the food is gone." : meals == 1 ? "One meal is left." : meals + " meals are left.");
        }

        /// <summary>At sea, the place where one can leave the ship. Null on land.</summary>
        public OverlandSettlement NextHarbour
        {
            get
            {
                if (_world?.Journey is not { OnBoard: true } journey) return null;
                var quay = journey.Legs[LastAtSea(journey)];
                return _world.Overland.TryGetTile(quay.X, quay.Y, out var tile) && tile.SettlementIds.Count > 0
                    && _world.Overland.TryGetSettlement(tile.SettlementIds[0], out var harbour) ? harbour : null;
            }
        }

        // The leg on which this ship makes fast. Another ship begins with another fare.
        private static int LastAtSea(Journey journey)
        {
            int leg = journey.Leg;
            while (leg + 1 < journey.Legs.Count && journey.Legs[leg + 1] is { Kind: WayKind.Ship, Fare: 0 }) leg++;
            return leg;
        }

        /// <summary>The way is given up. The party stays where it is, and a paid passage is not paid back. Nobody gets off at
        /// sea: there the journey ends in the next harbour instead.</summary>
        public void AbandonJourney()
        {
            if (_world.Journey == null) return;
            if (_world.Journey.OnBoard && NextHarbour == null) return; // nothing but a bare shore ahead: the boat goes there
            RoadEvents.Leave(_world);
            if (NextHarbour is { } harbour)
            {
                int last = LastAtSea(_world.Journey);
                _world.Journey.Legs.RemoveRange(last + 1, _world.Journey.Legs.Count - last - 1);
                _world.Journey.To = harbour.Id.Value;
                JourneyRules.Note(_world, "journey_shortened to:" + harbour.Id.Value);
                return;
            }
            JourneyRules.Note(_world, $"journey_abandoned minutes:{_world.Journey.Spent}");
            _world.Journey = null;
        }

        /// <summary>What the pack holds against what the road will take, or null when that is of no concern.</summary>
        public string ProvisionsFor(int minutes)
        {
            int needed = JourneyRules.DawnsBetween(_world.Time.TotalMinutes, _world.Time.TotalMinutes + minutes) * Travellers, meals = JourneyRules.Meals(_world);
            return needed == 0 ? null : $"Provisions: {meals} meals for {needed}" + (meals < needed ? ". The rest of the way you go hungry and no wound heals." : ".");
        }

        /// <summary>One line for the page of the road.</summary>
        public string RoadInWords
        {
            get
            {
                if (_world.Journey is not { } journey || !_world.Overland.TryGetSettlement(new SettlementId(journey.To), out var goal)) return string.Empty;
                int day = journey.Spent / RoadNetwork.DayMinutes + 1, days = (journey.Spent + journey.MinutesLeft + RoadNetwork.DayMinutes - 1) / RoadNetwork.DayMinutes;
                string how = journey.Now is not { } leg ? string.Empty : journey.Delay > 0 ? ", held up" : leg.Kind == WayKind.Ship ? journey.OnBoard ? ", on board" : ", waiting for the ship" : leg.Kind == WayKind.OpenLand ? ", over open land" : string.Empty;
                return $"Day {System.Math.Min(day, days)} of {days}{how}\nto {goal.Name}";
            }
        }

        /// <summary>Where the player is, in words. Between two places the nearest one only gives the bearing.</summary>
        public string PlaceInWords
        {
            get
            {
                if (_world?.OpenLand == null) return ResolveStartingSettlementName();
                var here = PlayerSpot;
                var nearest = NearestPlace(here, out double least);
                string land = _world.Journey is { OnBoard: true } ? "on board" : "open land";
                if (nearest == null) return land;
                var (east, north) = new WorldSpot(nearest.TilePosition.X, nearest.TilePosition.Y).To(here, _world.Overland);
                int right = (int)System.Math.Round(east / 1000d), up = (int)System.Math.Round(north / 1000d);
                return right == 0 && up == 0 ? $"{land}, near {nearest.Name}"
                    : $"{land}, {System.Math.Max(1, System.Math.Round(least / 1000d)):0} km {OverlandDirection(right, -up)} of {nearest.Name}";
            }
        }

        private OverlandSettlement NearestPlace(WorldSpot spot, out double metres)
        {
            OverlandSettlement nearest = null;
            metres = double.MaxValue;
            foreach (var place in _world.Overland.Settlements)
            {
                double away = new WorldSpot(place.TilePosition.X, place.TilePosition.Y).MetresTo(spot, _world.Overland);
                if (away < metres) (nearest, metres) = (place, away);
            }
            return nearest;
        }

        /// <summary>Where somebody who falls wakes up: here, or between two places in the one the party set out from.</summary>
        private SettlementId LastPlace => _world.OpenLand == null ? CurrentSettlementOrStart
            : _world.Journey is { From: > 0UL } journey ? new SettlementId(journey.From)
            : NearestPlace(PlayerSpot, out _)?.Id ?? StartingSettlement;

        private SettlementId SettlementAt(WorldSpot spot)
        {
            if (_world.Overland != null && _world.Overland.TryGetTile(spot.X, spot.Y, out var tile) && tile.SettlementIds.Count > 0
                && System.Math.Sqrt(spot.East * spot.East + spot.North * spot.North) <= TownMetres) return tile.SettlementIds[0];
            return default;
        }

        /// <summary>PLAYTEST ("wait tusu"): Daggerfall-style wait - hour-stepped via the same
        /// loop the proof harness trusts, so hourly/daily cadences fire (shipcheck-6 rule).</summary>
        public void WaitHours(int hours) => ProofAdvanceHours(hours);

        /// <summary>Hours the H (rest) key will sleep to reach the next dawn.</summary>
        public int RestHoursUntilDawn()
            => EmberCrpg.Simulation.World.PlayerRestService.HoursUntilDawn(_world?.Time.TotalMinutes ?? 0L);

        /// <summary>PLAYTEST ("rest tusu"): apply sleep recovery to the player after N slept hours.</summary>
        public void ApplyRest(int hoursSlept)
        {
            if (_world?.Actors == null
                || !_world.Actors.TryFirstByRole(EmberCrpg.Domain.Actors.ActorRole.Player, out var player)
                || player == null)
                return;
            player.ApplyVitals(EmberCrpg.Simulation.World.PlayerRestService.RestedVitals(player.Vitals, hoursSlept));
            foreach (var id in _world.CompanionIds) // they slept beside you
                if (_world.Actors.TryGet(id, out var friend) && friend.IsAlive)
                {
                    friend.ApplyVitals(EmberCrpg.Simulation.World.PlayerRestService.RestedVitals(friend.Vitals, hoursSlept));
                    friend.ApplyNeeds(friend.Needs.WithFatigue(new NeedValue(friend.Needs.Fatigue.Value * System.Math.Max(0, 8 - hoursSlept) / 8)));
                }
            if (hoursSlept >= 6) StudyTheCopper();
            UnityEngine.Debug.Log($"[Rest] player slept {hoursSlept}h - vitals mended.");
        }

        /// <summary>The whole road at once, for callers without a screen. It is the same road, minute by minute.</summary>
        public bool TryTravelToSettlement(string settlementName, out string message)
        {
            if (!TryBeginTravelToSettlement(settlementName, out _, out message)) return false;
            while (AdvanceTravelStep() || PassBy()) { }
            ArriveAtDestination();
            return _world.Journey == null;
        }

        private ulong _mapPointsTo;

        public bool PointToStart()
        {
            if (_world.Overland == null || !_world.Overland.TryGetSettlement(StartingSettlement, out _)) return false;
            _mapPointsTo = StartingSettlement.Value;
            return true;
        }

        /// <summary>The place the map opens at because it was spoken of. Asked once.</summary>
        public ulong TakeMapPoint()
        {
            ulong place = _mapPointsTo;
            _mapPointsTo = 0UL;
            return place;
        }

        /// <summary>A sentence about travelling opens the map at that place. The way, its price and the yes are the map's.</summary>
        private string HearOfTravel(string text)
        {
            if (!TravelWords.TryRead(text, out string where, out bool surely) || _world.Overland == null) return null;
            var place = PlaceMeant(where);
            if (place == null && !(surely && where.Length == 0)) return surely ? $"You know of no place called that. The map ({KeyOf("worldmap")}) shows every one you know." : null;
            if (place != null && _world.OpenLand == null && place.Id.Value == CurrentSettlementKey) return $"You are in {place.Name} already.";
            _mapPointsTo = place?.Id.Value ?? 0UL;
            WorldDirector.ScreenRequestSignal.Request("worldmap");
            return place == null ? "The map is open. Choose where to go." : $"The map is open at {place.Name}.";
        }

        // By its name, or as one speaks of the only one there is: the town one calls home, the ruin the story leads to.
        private OverlandSettlement PlaceMeant(string where)
        {
            foreach (var place in _world.Overland.Settlements)
                if (where.Length > 0 && place.Name.ToLowerInvariant().Split(' ').Any(word => word.Length > 3 && System.Text.RegularExpressions.Regex.IsMatch(where, @"\b" + System.Text.RegularExpressions.Regex.Escape(word) + @"\b"))) return place;
            bool ruin = System.Text.RegularExpressions.Regex.IsMatch(where, @"\b(?:dungeons?|ruins?|tombs?|crypt|delve|cave|tunnels?|quest)\b");
            if (!ruin && !System.Text.RegularExpressions.Regex.IsMatch(where, @"^(?:back|home|(?:nearest |next )?(?:town|village|city|hamlet)|place|here)\b")) return null;
            var guide = ReadQuestGuidance();
            var wanted = _world.Overland.Settlements.Where(place => place.Kind == SettlementKind.Dungeon == ruin && (ruin || place.Kind != SettlementKind.Shrine)).ToList();
            var minutes = MinutesToPlaces();
            return wanted.FirstOrDefault(place => place.Id.Value == guide.Place && guide.Place != 0UL)
                ?? wanted.Where(place => place.Id.Value != CurrentSettlementKey || _world.OpenLand != null).OrderBy(place => minutes.TryGetValue(place.Id.Value, out int far) && far >= 0 ? far : int.MaxValue).FirstOrDefault()
                ?? wanted.FirstOrDefault();
        }

        private SettlementId NearestSettlementToPlayer()
        {
            var map = _world?.Overland;
            if (map == null || _world.Actors == null) return default;
            if (!_world.Actors.TryFirstByRole(ActorRole.Player, out var player) || player == null) return default;

            SettlementId best = default;
            long bestSq = long.MaxValue;
            for (int i = 0; i < map.Settlements.Count; i++)
            {
                var centre = CenterOfSite(SettlementSiteId(map.Settlements[i].Id));
                long dx = player.Position.X - centre.X, dy = player.Position.Y - centre.Y;
                long sq = (dx * dx) + (dy * dy);
                if (sq < bestSq) { bestSq = sq; best = map.Settlements[i].Id; }
            }
            return best;
        }
    }
}
