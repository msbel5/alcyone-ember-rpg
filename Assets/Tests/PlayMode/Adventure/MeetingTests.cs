using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-36, MEET-01 to MEET-03 with the player's own hands: the page of the road, the stop, the steps up to whoever
    /// waits, the talk, the trade, a blow, and the same after a cold load.</summary>
    public sealed class MeetingTests : JourneyHands
    {
        // On the road, at the page of what waits there.
        private IEnumerator OnTheRoadWith(string kind)
        {
            yield return NewAdventure(7u, "crossroads", "warrior", shortAdventure: false);
            World.PlayerGold = 300;
            ulong goal;
            if (kind == RoadEvents.Trader)
            {
                var net = RoadNetwork.Of(World.Overland);
                var (wagon, from, to) = World.Caravans.Where(row => row.State.Equals(CaravanState.EnRoute)).Select(row =>
                {
                    var line = World.FindTradeRoute(row.RouteId);
                    return (row, Residents.TryTownOf(line.OriginSiteId, out var a) ? a : default, Residents.TryTownOf(line.DestinationSiteId, out var b) ? b : default);
                }).First(way => World.Overland.TryGetSettlement(way.Item2, out var start) && !way.Item3.IsEmpty
                    && net.Plan(new WorldSpot(start.TilePosition.X, start.TilePosition.Y), way.Item3, 0L, byLand: true) is { Found: true } plan && plan.Legs.Count > 2);
                World.Caravans[World.Caravans.IndexOf(wagon)] = new CaravanInstance(wagon.Id, wagon.RouteId, default, 0, 0, CaravanState.EnRoute);
                yield return SetDownIn(from);
                goal = to.Value;
            }
            else goal = Game.MinutesToPlaces(byLand: true).Where(way => way.Value > 5 * Day).OrderBy(way => way.Value).First().Key;
            yield return SetOutFor(goal, true);
            var outlaw = World.Actors.RecordsByRole(ActorRole.Enemy).First(a => a.IsAlive && !a.Home.Equals(a.DayAnchor));
            outlaw.MoveTo(Game.Journey.Spot(World.Overland).Moved(5000d, 5000d, World.Overland).Cell);
            (Game.Journey.Coming, Game.Journey.ComingAt, Game.Journey.ComingWho) = (kind, Game.Journey.Minutes + 200, 0UL);
            yield return Until(() => Game.ReadRoad() != null && Shows(Game.ReadRoad().Title), "the page of it", 3000);
        }

        private IEnumerator StopFor(string button)
        {
            var before = Rig;
            yield return Until(() => Shows(button), "the answer " + button);
            yield return Click(button);
            yield return Until(() => Rig != before && Rig != null, "the stop", 3000);
            yield return TheWorldStands();
            yield return Until(() => Free, "the first free step");
            yield return Frames(20);
        }

        private static ActorView TheOnly()
        {
            var seen = ActorView.Shown.Where(view => view.HasDomainActorId && view.isActiveAndEnabled).ToList();
            Assert.That(seen.Select(view => view.DomainActorId).Distinct().Count(), Is.EqualTo(seen.Count), "nobody is there twice");
            Assert.That(seen.Count, Is.EqualTo(1), string.Join(", ", seen.Select(view => view.name)));
            return seen[0];
        }

        [UnityTest]
        public IEnumerator ARider_IsMet_TreatedAndKept()
        {
            yield return OnTheRoadWith(RoadEvents.Rider);
            PlayerRoutes.Picture("rider-page");
            long clock = World.Time.TotalMinutes;
            yield return StopFor("STOP AND MEET THEM");
            var view = TheOnly();
            var who = view.DomainActorId;
            Assert.That(World.Time.TotalMinutes - clock, Is.LessThan(5), "a stop costs no time");
            Assert.That(Apart(view.transform.position, Rig.position), Is.InRange(5f, 20f));
            Assert.That(Vector3.Angle(Vector3.ProjectOnPlane(view.transform.position - Rig.position, Vector3.up), Rig.forward), Is.LessThan(25f), "before the eyes");
            Assert.That(view.transform.position.y, Is.EqualTo(Game.HeightAt(view.transform.position.x, view.transform.position.z)).Within(0.35f), "on the ground");
            PlayerRoutes.Picture("rider-ahead");
            yield return Frames(3);
            yield return TalkTo(who);
            Assert.That(Shows("An arrow, out of the trees."), Is.True, Everything);
            PlayerRoutes.Picture("rider-talk");
            yield return Frames(3);

            // Out of the game and in again, before anything is settled.
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
            yield return Tap(Keys.f5Key);
            yield return NewAdventure(42u);
            yield return QuickLoad();
            yield return Frames(20);
            Assert.That(TheOnly().DomainActorId, Is.EqualTo(who), "the same one still waits");
            yield return TalkTo(who);
            clock = World.Time.TotalMinutes;
            int hurt = World.Actors.Get(who).Vitals.Health.Current;
            yield return Click("I will dress that wound");
            yield return Until(() => Shows("vs"), "the dice");
            Assert.That(World.Time.TotalMinutes - clock, Is.InRange(60, 63), "an hour of work");
            bool held = Shows("The bleeding stops.");
            Assert.That(World.Actors.Get(who).Vitals.Health.Current > hurt, Is.EqualTo(held));
            Assert.That(Game.GetTopics(), Has.None.StartsWith("road_"), "once");
            PlayerRoutes.Picture("rider-dressed");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
            Assert.That(Game.Journey.Events.Count, Is.EqualTo(1));

            yield return Tap(Keys.mKey);
            yield return Until(() => Shows("World Map"), "the map");
            int spent = Game.Journey.Spent;
            yield return Click("CONTINUE ·");
            yield return Until(() => Game.Journey == null || Game.Journey.Spent > spent + 200, "the road", 3000);
            Assert.That(Wayfarers.IsAway(World, who), Is.True, "they are on their way home as well");
        }

        [UnityTest]
        public IEnumerator AWagon_IsStoppedAt_TradedWith_AndRobbed()
        {
            yield return OnTheRoadWith(RoadEvents.Trader);
            PlayerRoutes.Picture("wagon-page");
            yield return StopFor("STOP AND TRADE");
            var view = TheOnly();
            var who = view.DomainActorId;
            Assert.That(GameObject.Find("Wagon"), Is.Not.Null, "the wagon stands there");
            Assert.That(Apart(GameObject.Find("Wagon").transform.position, view.transform.position), Is.InRange(1.5f, 9f));
            PlayerRoutes.Picture("wagon-ahead");
            yield return Frames(3);
            yield return TalkTo(who);
            Assert.That(Shows("that is promised"), Is.True, Everything);
            yield return Click("TRADE");
            yield return Until(() => Shows("gp") || Shows("GOLD"), "the wares");
            yield return Frames(10);
            PlayerRoutes.Picture("wagon-wares");
            var wares = World.Shops.Single(shop => shop.Keeper.Equals(who));
            Assert.That((wares.Town, wares.Stock.Items.Count > 3), Is.EqualTo((WagonDrivers.Road, true)));
            while (InGameUiController.AnyScreenOpen) { yield return Tap(Keys.escapeKey); yield return Frames(5); }

            // A blow needs two swings: the first one only warns.
            var driver = World.Actors.Get(who);
            for (int swing = 0; swing < 40 && driver.IsAlive && Wayfarers.Find(World, who)?.Flees != true; swing++)
            {
                if (Apart(view.transform.position, Rig.position) > 1.8f) yield return WalkTo(view.transform.position, 1.4f);
                Aim(view);
                yield return Tap(Pointer.leftButton);
                yield return Frames(25);
            }
            Assert.That(WagonDrivers.WagonOf(World, who), Is.Null, "the wagon has no driver any more. " + Everything);
            yield return Frames(120);
            if (driver.IsAlive) Assert.That(Apart(ActorView.Of(who.Value).position, Rig.position), Is.GreaterThan(4f), "whoever was struck runs");
            Assert.That(World.PlayerBountyGold, Is.Zero, "nobody out here to hear it");
            PlayerRoutes.Picture("wagon-left");
            int purse = World.PlayerGold, coin = wares.Gold;
            var wagon = GameObject.Find("Wagon").transform;
            yield return WalkTo(Beside(wagon.position, 3f), 0.4f);
            yield return Face(wagon.position);
            yield return Until(() => EmberPlayerInteractRaycaster.Prompt.Contains("Take what is on the wagon"), "the prompt, not " + EmberPlayerInteractRaycaster.Prompt);
            yield return Tap(Keys.eKey);
            yield return Until(() => World.PlayerGold == purse + coin, "the coin");
            Assert.That(coin, Is.GreaterThan(0));
            yield return Tap(Keys.eKey);
            yield return Frames(10);
            Assert.That(World.PlayerGold, Is.EqualTo(purse + coin), "once");
        }

        [UnityTest]
        public IEnumerator ADemandAtAFire_IsTalkedOverFaceToFace()
        {
            yield return OnTheRoadWith(RoadEvents.Fire);
            yield return StopFor("STOP AND STEP UP TO THEM");
            var view = TheOnly();
            var who = view.DomainActorId;
            yield return Until(() => GameObject.Find("RoadsideFire") != null, "the fire");
            yield return Frames(30);
            PlayerRoutes.Picture("fire-ahead");
            yield return Frames(150);
            Assert.That(Game.IsPursued(out _), Is.False, "who waits for an answer does not strike");
            yield return TalkTo(who);
            Assert.That(Shows("This is my road tonight."), Is.True, Everything);
            PlayerRoutes.Picture("fire-talk");
            yield return Click("Here are your 15 gold.");
            yield return Until(() => Shows("steps aside"), "what came of it");
            Assert.That(World.PlayerGold, Is.EqualTo(285));
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
            yield return Frames(150);
            Assert.That((Game.IsPursued(out _), World.PlayerGold), Is.EqualTo((false, 285)), "paid once, and there is peace");
        }

        [UnityTest]
        public IEnumerator AFaceInTheHarbour_WaitsOnTheSquare_AndTheShipIsNotMissed()
        {
            yield return NewAdventure(7u, "crossroads", "warrior", shortAdventure: false);
            World.PlayerGold = 3000;
            var net = RoadNetwork.Of(World.Overland);
            var known = World.NpcSeeds.First(seed => seed.Role == NpcRole.Sage);
            var (from, to) = World.Overland.Settlements.Where(place => place.Kind != SettlementKind.Dungeon && !place.Id.Equals(known.Home)).OrderBy(place => place.Id.Value)
                .SelectMany(place => net.Reach(new WorldSpot(place.TilePosition.X, place.TilePosition.Y), World.Time.TotalMinutes).Keys.OrderBy(id => id).Select(id => (place.Id, id)))
                .First(way => World.Overland.TryGetSettlement(way.Id, out var start) && net.Plan(new WorldSpot(start.TilePosition.X, start.TilePosition.Y), new SettlementId(way.id), World.Time.TotalMinutes) is { Found: true } plan
                    && plan.Legs.Count > 1 && plan.Legs[0].Fare > 0 && plan.Legs[0].Wait > 900);
            yield return SetDownIn(from);
            World.NpcMemory.GetOrCreate(Residents.BodyOf(known.Id)).RecordEvent(new Domain.Memory.InteractionEvent(World.Time, "met_player", Hero.Id, "somebody", string.Empty, 0, default));
            yield return SetOutFor(to, false);
            (Game.Journey.Coming, Game.Journey.ComingAt, Game.Journey.ComingWho) = (RoadEvents.Face, Game.Journey.Minutes + 60, 0UL);
            yield return Until(() => Shows("A face you know"), "the page of it", 3000);
            long sails = Game.Journey.SailsAt;
            yield return StopFor("STOP AND MEET THEM");
            Assert.That(Game.CurrentSettlementKey, Is.EqualTo(from.Value), "one stands in the harbour town");
            var who = Residents.BodyOf(known.Id);
            var view = ActorView.Of(who.Value);
            Assert.That(view, Is.Not.Null, "and so do they");
            Assert.That(Apart(view.position, Rig.position), Is.InRange(1f, 20f));
            Assert.That(Vector3.Angle(Vector3.ProjectOnPlane(view.position - Rig.position, Vector3.up), Rig.forward), Is.LessThan(30f), "before the eyes");
            PlayerRoutes.Picture("harbour-face");
            yield return Frames(3);
            yield return TalkTo(who);
            Assert.That(Shows("You, here!"), Is.True, Everything);
            yield return Click("Sit down with me until the ship is here.");
            yield return Until(() => Shows("You share a crate"), "what came of it");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
            yield return Tap(Keys.mKey);
            yield return Until(() => Shows("World Map"), "the map");
            yield return Click("CONTINUE ·");
            yield return Until(() => Game.Journey == null || Game.Journey.OnBoard, "the ship", 3000);
            // A picture is some hours of the road, so the minute is counted back from where the ship is by now.
            long sailed = World.Time.TotalMinutes - Game.Journey.Minutes + Game.Journey.Now.Wait - Game.Journey.Legs.Take(Game.Journey.Leg).Sum(leg => leg.Minutes);
            Assert.That(sailed, Is.EqualTo(sails), "on its day and in its minute");
        }
    }
}
