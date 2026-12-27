using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-47: work for pay as a player does it, with the keys and the mouse.</summary>
    public sealed class WorkTests : SceneDriver
    {
        /// <summary>JOB-03: a goat that did not come home, from the first word of its farmer to the pay and what is told of it the day after.</summary>
        [UnityTest]
        public IEnumerator AGoat_IsMissed_Found_LedHome_AndPaidFor()
        {
            yield return NewAdventure(99u);
            Game.WaitHours(7);
            var goat = World.Critters.First(animal => animal.Kind == "goat");
            if (goat.StrayedAt == 0L) Assert.That(Strays.Leave(goat, World.Time), Is.True);
            Game.WaitHours(17); // missed at dusk, and the next morning the farmer is about
            World.PlayerInventory.TryAdd(new InventoryItem(World.MintItem(), "rye_bread", "Rye bread", 2));
            var farmer = World.Actors.Get(Residents.BodyOf(Strays.OwnerOf(World, goat).Id));
            yield return Frames(30);

            yield return TalkTo(farmer.Id);
            yield return Click("Do you have work for me?");
            yield return Until(() => Shows("did not come home"), "what the farmer lacks");
            Assert.That(World.WorldContracts, Is.Empty, "to ask is not to agree");
            PlayerRoutes.Picture("work-1-asked");
            yield return Click("I will bring your goat home for");
            yield return Until(() => World.WorldContracts.Count == 1, "an agreement");
            var work = World.WorldContracts.Single();
            while (!Free) { yield return Tap(Keys.escapeKey); yield return Frames(4); }
            yield return Until(() => Shows("SIDE · find · the goat · " + work.Hint), "the tracker");
            PlayerRoutes.Picture("work-2-tracker");

            RuntimeAnimal Shown() => Object.FindObjectsByType<RuntimeAnimal>(FindObjectsSortMode.None).First(animal => animal.AnimalId == goat.Id);
            float far = Apart(Shown().transform.position, Rig.position);
            for (int step = 0; step < 8 && !goat.Led; step++)
            {
                yield return WalkTo(Beside(Shown().transform.position, 1.5f), 0.35f);
                yield return LookAt(Shown().transform.position + Vector3.up * 0.6f);
                if (!EmberPlayerInteractRaycaster.Prompt.StartsWith("Lead the goat")) continue;
                PlayerRoutes.Picture("work-3-found");
                var hoof = Shown().GetComponent<RuntimeBeastBody>();
                if (hoof.IsShown && Physics.Raycast(hoof.transform.position + Vector3.up * 3f, Vector3.down, out var land, 9f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    Assert.That(hoof.transform.position.y - land.point.y, Is.EqualTo(0f).Within(0.12f), "it stands on the ground out there");
                yield return Tap(Keys.eKey);
                yield return Until(() => Shows("DO IT"), "the question what it costs", 60);
                Assert.That(Shows("One piece of it, and it follows you"), Is.True, Everything);
                yield return Click("DO IT");
                yield return Frames(6);
            }
            Assert.That(goat.Led, Is.True, $"prompt '{EmberPlayerInteractRaycaster.Prompt}', {Vector3.Distance(Shown().transform.position, Rig.position):0.00} m away, in reach {Shown().InReach(Rig.position)}, "
                + $"offer {Game.OfferOf(EmberCrpg.Simulation.Interaction.AnimalRules.IdOf(Game.Town, goat))}. On screen: {Everything}");

            float behind = 0f, walled = 0f;
            bool photographed = false;
            yield return WalkTo(Spot(new Domain.Actors.GridPosition(goat.Home.X - Game.BillboardOriginCell().X, goat.Home.Y - Game.BillboardOriginCell().Y)), 1f, () =>
            {
                if (!goat.Led) return true;
                var body = Shown().transform.position;
                behind = Mathf.Max(behind, Apart(body, Rig.position));
                if (Physics.CheckSphere(body + Vector3.up * 0.7f, 0.1f, ~(1 << 2), QueryTriggerInteraction.Ignore)) walled += Time.deltaTime;
                if (!photographed && behind > 2f && Apart(body, Rig.position) > 2f) photographed = true;
                return false;
            });
            Note($"the goat was {far:0} m away and never farther than {behind:0.0} m behind, {walled:0.0} s of that inside something");
            Assert.That((goat.StrayedAt, work.Proven), Is.EqualTo((0L, true)), "it is home, and that is the proof");
            Assert.That(behind, Is.LessThan(9f));
            Assert.That(walled, Is.LessThan(1f));
            yield return LookAt(Shown().transform.position + Vector3.up * 0.5f);
            PlayerRoutes.Picture("work-4-home");
            yield return Until(() => Shows("SIDE · collect your pay · " + farmer.Name), "where the pay is");

            int gold = World.PlayerGold;
            yield return TalkTo(farmer.Id);
            yield return Click("Your goat is home again.");
            yield return Until(() => World.PlayerGold > gold, "the pay");
            Assert.That((World.PlayerGold - gold, work.State), Is.EqualTo((work.RewardGold, WorkState.Done)));
            PlayerRoutes.Picture("work-5-paid");
            Assert.That(Texts("Your goat is home again.").Count, Is.EqualTo(1), "it stands in the talk, and no button says it again");
            while (!Free) { yield return Tap(Keys.escapeKey); yield return Frames(4); }
            Game.WaitHours(24);
            Assert.That(NpcLocalVoice.Recall(World, farmer.Id), Does.Contain("you brought my goat home"));
        }
    }
}
