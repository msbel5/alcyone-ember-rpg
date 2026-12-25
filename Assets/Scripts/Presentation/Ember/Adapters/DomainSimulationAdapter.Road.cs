using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Composition;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>What waits on a road, on its page and in the flesh. The rules are in RoadEvents; here they meet the scene, the
    /// talk and the clock.</summary>
    public sealed partial class DomainSimulationAdapter
    {
        private const int SightInOpenLand = 300;
        private const string RoadTopic = "road_";

        /// <summary>What waits on the road for an answer, or null.</summary>
        public RoadScene ReadRoad() => _world?.Journey == null ? null : RoadEvents.Read(_world);

        /// <summary>
        /// The player's answer, from the page or to somebody's face. What comes of it is settled here and now, and the DM
        /// tells of it whenever it is ready. Where the party has stopped, or steel was drawn, it stands beside the road with
        /// the one it is about a few steps ahead.
        /// </summary>
        public string AnswerRoad(string choice, out bool fight)
        {
            fight = false;
            if (ReadRoad() is not { } scene) return null;
            bool standing = _world.Journey.Status == JourneyStatus.Halted;
            string said = RoadEvents.Answer(_world, choice, out fight, Ground);
            if (said == null || choice == RoadEvents.Look) return said;
            RoadLog.Info($"action={choice} actor={scene.Person.Value} result={(fight ? "fight" : "done")} standing={standing} tick={_world.Time.TotalMinutes}");
            _topicsStale = true;
            if (choice == RoadEvents.Meet)
            {
                StandAtTheHalt();
                return said;
            }
            int dice = said.LastIndexOf(" [", StringComparison.Ordinal);
            NarrateStory(dice > 0 ? said.Substring(0, dice) : said);
            if (standing) HoldUpHere();
            else if (fight) StandAtTheHalt();
            if (fight && standing && _world.Actors.TryGet(scene.Person, out var foe)) TryBeginWorldEncounter(foe, SeedOf(foe.Id));
            return said;
        }

        private static readonly EmberCrpg.Simulation.Diagnostics.EmberLogger RoadLog = EmberCrpg.Simulation.Diagnostics.EmberLog.For("road");

        // On foot an hour goes by here and now. Only a party that is underway loses it on the road.
        private void HoldUpHere()
        {
            int minutes = _world.Journey.Delay;
            _world.Journey.Delay = 0;
            for (int step; minutes > 0; minutes -= step) RunTheClock(step = Math.Min(JourneyRules.StretchMinutes, minutes));
        }

        // Between two places. Every morning that comes meanwhile is one meal for each.
        private void RunTheClock(int minutes)
        {
            long before = _world.Time.TotalMinutes;
            AdvanceTick(_tick + (int)(minutes / WorldTickComposer.MinutesPerTick));
            for (int dawns = JourneyRules.DawnsBetween(before, _world.Time.TotalMinutes); dawns > 0; dawns--) JourneyRules.Dawn(_world);
        }

        /// <summary>For a road that is walked without a screen: whatever waits is passed by. False when nothing does.</summary>
        public bool PassBy() => ReadRoad() is { } scene && AnswerRoad(scene.Choices[scene.Choices.Count - 1].Id, out _) != null;

        /// <summary>Out of the towns one meets whoever really is there: outlaws, the people of the road, and nobody from a town
        /// far away.</summary>
        private bool IsNearInOpenLand(ActorRecord actor) => _world.OpenLand is { } middle && actor.Position.ChebyshevDistanceTo(middle) <= SightInOpenLand
            && (Wayfarers.IsAway(_world, actor.Id) ? Wayfarers.IsMetIn(_world, actor.Id, 0UL) : actor.Role == ActorRole.Enemy);

        // ----- to their face

        // The matter that is open between the player and the one they talk to, once the party has stopped for it.
        private RoadScene OpenMatter => _world?.Journey is { Status: JourneyStatus.Halted } && RoadEvents.IsOpenWith(_world, _activeDialogActorId) ? ReadRoad() : null;

        private void AddRoadTopics(List<AskAboutTopic> topics)
        {
            if (OpenMatter is not { } scene) return;
            foreach (var choice in scene.Choices)
                if (choice.Say != null) topics.Add(new AskAboutTopic(RoadTopic + choice.Id, choice.Say, choice.Label, TopicKind.Deed));
        }

        private bool TryHandleRoadTopic(string topicId)
        {
            if (!topicId.StartsWith(RoadTopic, StringComparison.Ordinal)) return false;
            _currentDialogLine = AnswerRoad(topicId.Substring(RoadTopic.Length), out _) ?? "That moment has passed.";
            return true;
        }

        // Typed or picked, it is the same answer.
        private bool TryHearOnTheRoad(string text)
        {
            var scene = OpenMatter;
            if (scene == null) return false;
            string choice = RoadWords.Read(text, scene);
            if (choice == null && (_world.Actors.TryGet(scene.Person, out var who) && who.Role != ActorRole.Enemy)) return false;
            _currentDialogLine = choice == null ? "Yes or no. I have all night." : AnswerRoad(choice, out _);
            return true;
        }

        // ----- what stands beside the road

        /// <summary>Where the one stands for whom the party has stopped, in metres from the middle of the scene. Null without one.</summary>
        public UnityEngine.Vector3? WaitsAt
        {
            get
            {
                if (_world?.Journey is not { Status: JourneyStatus.Halted } || ReadRoad() is not { } scene || !_world.Actors.TryGet(scene.Person, out var who) || !IsInThisPlace(who)) return null;
                var middle = BillboardOrigin();
                return new UnityEngine.Vector3(who.Position.X - middle.X, 0f, who.Position.Y - middle.Y);
            }
        }

        /// <summary>The fire of whoever stops travellers here, while the party stands at it. Null without one.</summary>
        public GridPosition? RoadsideFire
        {
            get
            {
                if (_world?.OpenLand == null || _world.Journey is not { Status: JourneyStatus.Halted } journey) return null;
                string last = journey.Waiting ?? journey.Events.LastOrDefault(row => row.StartsWith(journey.Spent + "|", StringComparison.Ordinal));
                if (last == null || !last.Contains(RoadEvents.Fire)) return null;
                return RoadEvents.SpotBesideTheRoad(_world, Ground);
            }
        }

        /// <summary>The wagons that stand on the road in sight, with the one who drives each.</summary>
        public IEnumerable<(GridPosition At, ActorId Driver)> RoadsideWagons
            => _world?.OpenLand is { } middle ? _world.Wayfarers.Where(row => row.Wagon != 0UL && row.Town == 0UL && row.Cart.ChebyshevDistanceTo(middle) <= SightInOpenLand).Select(row => (row.Cart, row.Who))
                : Enumerable.Empty<(GridPosition, ActorId)>();

        /// <summary>True when nobody watches over that wagon any more.</summary>
        public bool IsLeftAlone(ActorId driver) => Wayfarers.Find(_world, driver) is { } row && (row.Flees || !_world.Actors.TryGet(driver, out var who) || !who.IsAlive);

        /// <summary>Takes what is on a wagon nobody watches over.</summary>
        public string LootWagon(ActorId driver)
        {
            if (!IsLeftAlone(driver)) return "Somebody is watching that wagon.";
            string said = WagonDrivers.Loot(_world, driver);
            RoadLog.Info($"action=loot actor={driver.Value} purse={_world.PlayerGold} tick={_world.Time.TotalMinutes}");
            return said;
        }

        // The blow has not fallen yet. Whatever peace there was ends with it, and a driver leaves wagon and wares behind.
        private void RaiseAHand(ActorRecord target)
        {
            if (!Wayfarers.IsAway(_world, target.Id)) return;
            if (WagonDrivers.IsDriver(target.Id)) CounterOf(target); // what was for sale is there, whether or not anybody asked
            RoadEvents.Struck(_world, target);
            if (target.Role != ActorRole.Enemy) EnsureWatchOfficers(ResolveNpcForActor(target)?.Home ?? default); // whoever comes home hurt needs somebody to tell
        }

        // Whoever was struck runs from the party as long as it can see them.
        private void RunFrom(GridPosition player)
        {
            foreach (var row in _world.Wayfarers)
            {
                if (!row.Flees || !_world.Actors.TryGet(row.Who, out var who) || !who.IsAlive || !IsNearInOpenLand(who)) continue;
                int dx = who.Position.X - player.X, dy = who.Position.Y - player.Y;
                who.MoveTo(who.Position.Translate(dx == 0 && dy == 0 ? 1 : Math.Sign(dx), Math.Sign(dy)));
            }
        }
    }
}
