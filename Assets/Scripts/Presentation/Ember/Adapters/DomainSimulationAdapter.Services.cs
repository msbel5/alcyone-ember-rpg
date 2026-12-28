using EmberCrpg.Domain.Actors;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>A bed for the night, dressed wounds and the counter: what a town sells to somebody who has come in.
    /// Who serves is decided by <see cref="HouseServices"/>.</summary>
    public sealed partial class DomainSimulationAdapter
    {
        private const int BedPrice = HouseServices.BedPrice, HealPrice = 8;

        /// <summary>The one who would serve the player in this house now, or null and why nobody does.</summary>
        public ActorRecord HostOf(int house, out string refusal) => HostOf(house, false, out refusal);

        private ActorRecord HostOf(int house, bool forABed, out string refusal)
        {
            if (_bodyMetres is { } body)
                return HouseServices.HostOf(_world, _town, CurrentSettlementOrStart, BillboardOrigin(), house, body.X, body.Z, out refusal, _bodyFloor, forABed);
            refusal = "Step inside first.";
            return null;
        }

        /// <summary>The houses round the player with a light in them, by their number in the plan.</summary>
        public System.Collections.Generic.HashSet<int> LitHouses() => HouseLights.Lit(_world, _town, BillboardOrigin(), CurrentSettlementOrStart);

        // A room quote belongs to this visit and this world. Never serialize a pending purchase.
        private System.Func<string> _bedOffer;

        public string OfferBed(out System.Func<string> confirm)
        {
            var source = _world.Chronicle;
            var start = _world.Time;
            var purse = _world.PlayerGold;
            var room = _town?.Tavern ?? -1;
            var town = CurrentSettlementKey;
            var wake = new Domain.Core.GameTime(start.TotalMinutes + 480);
            System.Func<string> once = null;
            once = () =>
            {
                if (once != _bedOffer) return "That offer has ended.";
                _bedOffer = null;
                if (source != _world.Chronicle || start.TotalMinutes != _world.Time.TotalMinutes ||
                    _world.PlayerGold != purse || town != CurrentSettlementKey || room != (_town?.Tavern ?? -1))
                    return "The terms have changed. Ask again.";
                return TrySleepAtTavern();
            };
            confirm = _bedOffer = once;
            return $"Inn room {room + 1} · Day {start.TotalMinutes / 1440 + 1} · One night (8 hours) · {BedPrice} gold. "
                + (purse < BedPrice ? "Your purse is too light." : $"You keep {purse - BedPrice} gold. ")
                + $"Wake on day {wake.TotalMinutes / 1440 + 1} at {wake.Hour:00}:{wake.Minute:00}.";
        }

        public void DeclineBed() => _bedOffer = null;

        /// <summary>F26 TAVERN: eight hours of sleep for five gold. Everything mends, the clock goes on.</summary>
        public string TrySleepAtTavern()
        {
            if (!TryGetPlayer(out var player) || !player.IsAlive) return "No one to put to bed.";
            if (IsPursued(out var pursuit)) return pursuit;
            var host = HostOf(_town?.Tavern ?? -1, true, out var refusal);
            if (host == null) return _lastCombatLine = refusal;
            if (_world.PlayerGold < BedPrice) return _lastCombatLine = "A bed costs 5 gold — your purse is too light.";
            bool late = host.ActionState.CurrentAction == ActorActionType.Sleep;
            _world.PlayerGold -= BedPrice;
            player.ApplyVitals(new ActorVitals(player.Vitals.Health.Refill(), player.Vitals.Fatigue.Refill(), player.Vitals.Mana.Refill()));
            ProofAdvanceHours(8);
            _lastCombatLine = (late ? $"{host.Name} gets up to let you in. " : string.Empty)
                + $"You sleep 8 hours at the tavern — vitals restored (-5g, purse {_world.PlayerGold}).";
            UnityEngine.Debug.Log("[Tavern] " + _lastCombatLine);
            return _lastCombatLine;
        }

        /// <summary>F26 TEMPLE: the clergy mend wounds for 8 gold — health only; rest is the tavern's trade.</summary>
        public string TryTempleHeal()
        {
            if (!TryGetPlayer(out var player) || !player.IsAlive) return "No one to heal.";
            var host = HostOf(_town?.Temple ?? -1, out var refusal);
            if (host == null) return _lastCombatLine = refusal;
            if (player.Vitals.Health.Current >= player.Vitals.Health.Max) return _lastCombatLine = "You are already whole.";
            if (_world.PlayerGold < HealPrice) return _lastCombatLine = "The temple asks 8 gold for its blessing.";
            _world.PlayerGold -= HealPrice;
            player.ApplyVitals(player.Vitals.WithHealth(player.Vitals.Health.Refill()));
            _lastCombatLine = $"{host.Name} mends your wounds (-8g, purse {_world.PlayerGold}).";
            UnityEngine.Debug.Log("[Temple] " + _lastCombatLine);
            return _lastCombatLine;
        }

        /// <summary>The counter is served by whoever stands behind it, not by the first merchant of the town.</summary>
        public bool TryStepUpToTheCounter(out string refusal, int house = -1)
        {
            var host = HostOf(house >= 0 ? house : _town?.Shop ?? -1, out refusal);
            if (host != null) ChooseTrader(host.Id.Value);
            return host != null;
        }
    }
}
