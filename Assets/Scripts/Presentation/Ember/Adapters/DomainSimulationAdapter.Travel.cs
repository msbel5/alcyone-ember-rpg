using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>Narrow command port for overland fast travel (world map → settlement).</summary>
    public interface IWorldTravelSink
    {
        bool TryTravelToSettlement(string settlementName, out string message);
    }

    public sealed partial class DomainSimulationAdapter : IWorldTravelSink
    {
        // Travel state. Deliberately NOT a new save field: when empty (fresh adapter, or after load) the
        // current settlement is DERIVED from the saved player actor's position (nearest settlement site),
        // so the domain actor position stays the single source of truth for "where the player is".
        private SettlementId _currentSettlement;

        internal SettlementId CurrentSettlementOrStart
        {
            get
            {
                if (!_currentSettlement.IsEmpty) return _currentSettlement;
                var derived = NearestSettlementToPlayer();
                return derived.IsEmpty ? StartingSettlement : derived;
            }
        }

        public ulong CurrentSettlementKey => CurrentSettlementOrStart.Value;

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
        /// The journey's one gate. A refusal changes nothing and its message says why. The clock does not
        /// advance here: the caller ticks the road with <see cref="AdvanceTravelStep"/>, then arrives with
        /// <see cref="ArriveAtDestination"/>.
        /// </summary>
        public bool TryBeginTravel(ulong settlementId, out int travelDays, out string message)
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
            var player = _world.Actors?.FirstByRole(ActorRole.Player);
            if (player == null || !player.IsAlive)
            {
                message = "You are in no state to travel.";
                return false;
            }
            if (IsPursued(out message)) return false;

            // One overland tile edge is 40 km, a day's journey. Read the origin tile BEFORE the move.
            travelDays = System.Math.Max(1, EmberCrpg.Domain.Overland.OverlandMap.ChebyshevDistance(
                ResolvePlayerOverlandTile(), settlement.TilePosition));

            // The player actor relocates to the destination site, so schedules, quests and saves see the new
            // position. Overland tile, billboard origin and HUD town name derive from it.
            player.MoveTo(CenterOfSite(SettlementSiteId(settlement.Id)));
            _currentSettlement = settlement.Id;
            _world.PlayerTrail.Clear();
            _questGuidancePlayerPosition = null;
            _billboardOriginResolved = false; // NPC grid→world re-bases on the new settlement centre
            OpenTown();
            // The party travels together: the same people, not copies, stand where the player arrives, in a town
            // round the table in the middle of it.
            for (int i = 0; i < _world.CompanionIds.Count; i++)
                if (_world.Actors.TryGet(_world.CompanionIds[i], out var friend) && friend.IsAlive)
                    friend.MoveTo(_world.NavView.IsWalkable(player.Position) ? player.Position : CommunalSeat.For(player.Position, i));
            message = "Travelling to " + settlement.Name + " — " + travelDays + (travelDays == 1 ? " day" : " days") + " on the road.";
            return true;
        }

        /// <summary>Neither the road nor a bed is for someone with a foe behind them.</summary>
        public bool IsPursued(out string message)
        {
            var foe = WorldEncounterEnemy();
            bool pursued = foe != null && foe.IsAlive;
            message = pursued ? foe.Name + " is on your heels. End the fight or get clear of it first." : null;
            return pursued;
        }

        /// <summary>What the place and its people owe a traveller once the road is behind them.</summary>
        public void ArriveAtDestination()
        {
            if (_world.Overland.TryGetSettlement(CurrentSettlementOrStart, out var here)
                && here.Kind == EmberCrpg.Domain.Overland.SettlementKind.Shrine)
                CompleteWorldQuest(ShrinePilgrimageQuestId, 40, "Pilgrimage complete");
            FinishHomecoming();
        }

        public const int TravelStepsPerDay = 144;

        /// <summary>Ten minutes of the journey. In the large world an hour takes longer than a frame may last.</summary>
        public void AdvanceTravelStep()
            => AdvanceTick(_tick + EmberCrpg.Simulation.Composition.WorldTickComposer.TicksPerGameDay / TravelStepsPerDay);

        public void AdvanceTravelDay()
            => AdvanceTick(_tick + EmberCrpg.Simulation.Composition.WorldTickComposer.TicksPerGameDay);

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
            UnityEngine.Debug.Log($"[Rest] player slept {hoursSlept}h - vitals mended.");
        }

        /// <summary>
        /// Legacy SYNC travel (proof drivers + non-coroutine callers): begin + tick the days inline, capped
        /// at 14 so a headless caller can't stall for minutes. The game UI uses the chunked path above.
        /// </summary>
        public bool TryTravelToSettlement(string settlementName, out string message)
        {
            if (!TryBeginTravelToSettlement(settlementName, out int days, out message))
                return false;
            int capped = System.Math.Min(14, days);
            for (int d = 0; d < capped; d++)
                AdvanceTravelDay();
            ArriveAtDestination();
            return true;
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
