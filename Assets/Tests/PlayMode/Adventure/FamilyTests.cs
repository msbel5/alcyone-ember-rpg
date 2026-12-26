using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-41, LIFE4-01 in the scene: the bread runs out, the page of the town says so, and a family nails up its door
    /// before the eyes of the player.</summary>
    public sealed class FamilyTests : SceneDriver
    {
        [UnityTest]
        public IEnumerator AHungryFamily_LeavesItsHouse_WhileThePlayerIsInTown()
        {
            yield return NewAdventure(703503887u, shortAdventure: false);
            ulong town = Game.CurrentSettlementKey;
            var site = Residents.SiteOf(new SettlementId(town));
            var plan = Game.Town.Plan;
            Game.WaitFor(24 * 60);
            yield return Frames(5);
            yield return Tap(Keys.kKey);
            yield return Until(() => Shows("bread for"), "what the families have at home");
            PlayerRoutes.Picture("families-fed");
            yield return Tap(Keys.escapeKey);

            // A bad year: nothing at home, no wagon on the road and nothing to spare in the middle of the town.
            var lines = World.TradeRoutes.Where(line => line.OriginSiteId.Equals(site)).Select(line => line.Id.Value & ~1UL).ToHashSet();
            World.Caravans.RemoveAll(wagon => lines.Contains(wagon.RouteId.Value & ~1UL));
            FamilyStores.Of(World, town).Food = 0;
            var use = Enumerable.Range(0, plan.Buildings.Count).Select(plan.UseOf).ToArray();
            for (int day = 0; day < 20 && World.FamilyMoves.Count == 0; day++)
            {
                var pile = World.FindStockpile(site);
                if (pile.Get("wheat") > 40) pile.Remove("wheat", pile.Get("wheat") - 40);
                Game.WaitFor(24 * 60);
                yield return Frames(3);
            }
            var move = World.FamilyMoves.Single();
            Assert.That(move.From, Is.EqualTo(town));
            int house = Enumerable.Range(0, plan.Buildings.Count).First(i => plan.Buildings[i].Address == move.FromHouse);
            Assert.That((use[house], plan.UseOf(house)), Is.EqualTo((HouseUse.Home, HouseUse.Empty)));
            yield return Tap(Keys.kKey);
            yield return Until(() => Shows("no bread left at home"), "the page to say so");
            Note(Everything.Length > 600 ? Everything.Substring(0, 600) : Everything);
            PlayerRoutes.Picture("families-hungry");
            yield return Tap(Keys.escapeKey);
            yield return new WaitForSeconds(2.5f);

            var place = plan.Buildings[house];
            var from = new Vector3(place.OriginX + place.DoorX * (place.SizeX / 2f + 4.5f), 0f, place.OriginZ + place.DoorZ * (place.SizeZ / 2f + 4.5f));
            Game.StandAt(from.x, from.z);
            Rig.GetComponent<CharacterController>().enabled = false;
            Rig.position = new Vector3(from.x, Game.HeightAt(from.x, from.z) + 0.1f, from.z);
            Rig.GetComponent<CharacterController>().enabled = true;
            yield return Until(() => Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Any(part => part.name == "Building" && Apart(part.position, new Vector3(place.OriginX, 0f, place.OriginZ)) < 0.1f), "the house");
            yield return LookAt(new Vector3(place.OriginX, 1.6f, place.OriginZ));
            yield return Frames(10);
            PlayerRoutes.Picture("families-gone");
        }
    }
}
