using System.Collections.Generic;
using EmberCrpg.Domain.Core;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>What the page for waiting and resting says.</summary>
    /// <param name="Refusal">Why neither can be had now, or null.</param>
    /// <param name="Sleep">What a night here is good for.</param>
    public sealed record WaitPage(GameTime Now, string Place, string Refusal, int MostHours, int SleepMinutes, string Sleep);

    /// <summary>Waiting, on its page or in words. Both let the same minutes pass, one hour at a time, and both break off when
    /// somebody comes for the player.</summary>
    public sealed partial class DomainSimulationAdapter
    {
        /// <summary>The page on which one chooses, and the hours that pass then.</summary>
        internal const string RestPage = "rest", WaitScreen = "wait";
        private (int Minutes, string Words)? _offeredWait; // told what it means and not yet agreed to
        private int _waitMinutes, _waitLeft, _waitHealth, _waitBounty;

        /// <summary>Reading it changes nothing.</summary>
        public WaitPage ReadWaiting()
        {
            int hours = RestHoursUntilDawn();
            string sleep = null;
            if (_world.OpenLand != null) sleep = $"You make camp here. Meals in the pack: {EmberCrpg.Simulation.Overland.JourneyRules.Meals(_world)}, for {Travellers}.";
            else if (TryGetPlayer(out var player))
            {
                var health = PlayerRestService.RestedVitals(player.Vitals, hours).Health;
                sleep = health.Current > player.Vitals.Health.Current ? $"Health {player.Vitals.Health.Current} → {health.Current} of {health.Max}, and all your mana." : "You are not hurt. It brings back all your mana.";
            }
            return new WaitPage(_world.Time, ResolveStartingSettlementName() ?? "Open land", IsPursued(out var pursuit) ? pursuit : null, _world.OpenLand != null ? 1 : 24, hours * 60, sleep);
        }

        /// <summary>The screen lets the time pass, so that the player sees it and the world lives through it.</summary>
        public void BeginToWait(int minutes)
        {
            _waitMinutes = minutes;
            ScreenRequestSignal.Request(WaitScreen);
        }

        /// <summary>How long the player agreed to wait. With the key alone it is an hour.</summary>
        public int TakeWait()
        {
            int minutes = _waitMinutes > 0 ? _waitMinutes : 60;
            _waitMinutes = _waitLeft = 0;
            Settle();
            return minutes;
        }

        // What the player has now is what somebody would have to take from them.
        internal void Settle() => (_waitHealth, _waitBounty) = (TryGetPlayer(out var player) ? player.Vitals.Health.Current : 0, _world.PlayerBountyGold);

        /// <summary>So many minutes, in steps of an hour at the most.</summary>
        public void WaitFor(int minutes)
        {
            long target = _world.Time.TotalMinutes + minutes;
            for (int guard = 0; _world.Time.TotalMinutes < target && guard <= minutes / 15 + 8; guard++)
                AdvanceTick(_tick + (int)System.Math.Min(60L, target - _world.Time.TotalMinutes));
        }

        /// <summary>Why nobody could go on standing here, or null.</summary>
        /// <param name="left">Minutes that were still to pass. They can be waited for afterwards.</param>
        public string WhatStopsTheWait(int left)
        {
            if (!TryGetPlayer(out var player)) return null;
            string why = IsPursued(out var pursuit) ? pursuit : player.Vitals.Health.Current < _waitHealth ? "Somebody has hurt you."
                : _world.PlayerBountyGold > _waitBounty ? $"The watch has heard of you and wants {_world.PlayerBountyGold} gold." : null;
            if (why == null || left <= 0) return why;
            _waitLeft = left;
            return why + $" {Capital(Lasting(left))} were left.";
        }

        /// <summary>A sentence about waiting. It says what that means first, and only a yes to that starts it.</summary>
        private string HearOfWaiting(string text)
        {
            var offered = _offeredWait;
            _offeredWait = null;
            string said = (text ?? string.Empty).Trim().TrimEnd('.', '!').ToLowerInvariant();
            if (WaitWords.IsRest(said))
            {
                ScreenRequestSignal.Request(RestPage);
                return "Say how long, on the page that opens.";
            }
            if (offered is { } agreed && (said == "yes" || said == Yes(agreed.Words).TrimEnd('.').ToLowerInvariant()))
            {
                if (WhyNotWait(agreed.Minutes) is { } changed) return changed;
                BeginToWait(agreed.Minutes);
                return $"You wait {For(agreed.Words)}.";
            }
            int minutes;
            string words;
            if (_waitLeft > 0 && (said == "go on waiting" || said == "i go on waiting" || said == "keep waiting" || said == "i keep waiting")) (minutes, words) = (_waitLeft, Lasting(_waitLeft));
            else if (!WaitWords.TryRead(text, _world.Time, out minutes, out words)) return null;
            if (WhyNotWait(minutes) is { } refusal) return refusal;
            _offeredWait = (minutes, words);
            var then = _world.Time.AddMinutes(minutes);
            _pendingFateFollowups = new List<string> { Yes(words) };
            return $"{Capital(words)}: that is {minutes} minutes, until {then.Hour:00}:{then.Minute:00} on day {then.DayOfYear}. "
                + (EmberCrpg.Simulation.Quest.NightWatch.IsOwed(_world) ? "It pays no night of watch. " : string.Empty)
                + $"If somebody comes for you, it breaks off. Say “{Yes(words)}” to do it.";
        }

        private static string For(string words) => words.StartsWith("until") ? words : "for " + words;
        private static string Yes(string words) => $"Yes, I wait {words}.";

        private string WhyNotWait(int minutes)
        {
            if (IsPursued(out var pursuit)) return pursuit;
            if (minutes > WaitWords.MostMinutes) return "Nobody stands still for longer than seven days. Say it again with less.";
            return _world.OpenLand != null && minutes > 60 ? $"Out here you make camp for the night ({KeyOf("rest")}) or wait an hour ({KeyOf("wait")})." : null;
        }
    }
}
