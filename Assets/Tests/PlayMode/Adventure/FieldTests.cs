using System.Collections;
using System.Linq;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>The wheat of the town with the hands of a player: looked at, reaped for the town, and cut for oneself.</summary>
    public sealed class FieldTests : SceneDriver
    {
        // The bed of this kind nearest to the player, a thing one can lay hands on.
        private static RuntimeThing Bed(string prompt) => Object.FindObjectsByType<RuntimeThing>(FindObjectsSortMode.None)
            .Where(thing => thing.Id.Kind == Domain.World.FixtureKind.Crop && Stage(thing) == (prompt.StartsWith("Reap") ? "ripe" : "green"))
            .OrderBy(thing => Apart(thing.transform.position, Rig.position)).FirstOrDefault();

        private static string Stage(RuntimeThing bed)
            => World.Plants.Rows.Select(row => row.Value).Where(plant => CropRules.IdOf(Game.Town.Town.Value, Simulation.Living.Actions.FarmOperations.SoilIdFromPlantId(plant.Id)).Equals(bed.Id))
                .Select(plant => plant.StageId.Value == "ripe" ? "ripe" : "green").FirstOrDefault();

        private IEnumerator StandBy(string prompt)
        {
            yield return Until(() => Bed(prompt) != null, "a bed to " + prompt);
            for (int i = 0; i < 6 && EmberPlayerInteractRaycaster.Prompt != prompt; i++) // a farmer may have been quicker, or stand before it
            {
                yield return WalkTo(Beside(Bed(prompt).transform.position, 1.7f), 0.3f);
                yield return LookAt(Bed(prompt).transform.position + Vector3.up * 0.3f);
            }
            Assert.That(EmberPlayerInteractRaycaster.Prompt, Is.EqualTo(prompt));
        }

        [UnityTest]
        public IEnumerator TheWheat_IsLookedAt_Reaped_AndStolen()
        {
            yield return NewAdventure();
            int Carried() => World.PlayerInventory.Items.Where(item => item.TemplateId == "wheat").Sum(item => item.Quantity);

            yield return StandBy("Look at the wheat");
            PlayerRoutes.Picture("field-green");
            yield return Tap(Keys.eKey);
            yield return Until(() => Shows("It will be ripe"), "how long it takes");

            yield return StandBy("Reap the wheat for the town");
            PlayerRoutes.Picture("field-ripe");
            var bed = Bed("Reap the wheat for the town");
            yield return Tap(Keys.eKey);
            yield return Frames(3);
            Assert.That(bed.GetComponentInChildren<CropStalkView>(), Is.Null, "it is off the field at once");
            Assert.That((Carried() > 0, Shows("your share")), Is.EqualTo((true, true)));
            PlayerRoutes.Picture("field-reaped");
            yield return Frames(3);

            int mine = Carried();
            yield return StandBy("Reap the wheat for the town");
            yield return Tap(Keys.vKey);
            yield return Until(() => Shows("Take the wheat"), "the other ways");
            PlayerRoutes.Picture("field-other-ways");
            yield return Frames(3);
            yield return Click("Take the wheat");
            yield return Until(() => Shows("is theft"), "the warning");
            Assert.That(Carried(), Is.EqualTo(mine), "asking takes nothing");
            yield return Click("DO IT");
            yield return Until(() => Free, "the page to close");
            Assert.That(Carried(), Is.GreaterThan(mine + 5));
            Assert.That(World.PlayerInventory.Items.Any(item => item.TemplateId == "wheat" && !item.Owner.IsEmpty), Is.True, "and it is known whose it was");
        }
    }
}
