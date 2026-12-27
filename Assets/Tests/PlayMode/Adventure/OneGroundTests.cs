using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>What is solid is solid for everybody: for the player, a companion, the townspeople and every animal.</summary>
    public sealed class OneGroundTests : SceneDriver
    {
        private readonly HashSet<string> _wrong = new HashSet<string>();
        private int _looked;

        private void Look()
        {
            _looked++;
            foreach (var view in ActorView.Shown.Where(v => v.Bed == null && !v.HasFallen)) Judge(view.name, view.transform, 0.6f, 0.12f);
            foreach (var animal in Object.FindObjectsByType<RuntimeAnimal>(FindObjectsSortMode.None))
            {
                float high = animal.GetComponent<BoxCollider>().size.y;
                Judge("a " + animal.Kind, animal.transform, high * 0.6f, high * 0.2f);
                var at = animal.transform.position; // the square is level
                if (new Vector2(at.x, at.z).magnitude < 9f && at.y > 0.3f) _wrong.Add($"a {animal.Kind} {at.y:0.0} m over the ground at {at.x:0.0}, {at.z:0.0}");
            }
        }

        private void Judge(string who, Transform body, float up, float girth)
        {
            foreach (var solid in Physics.OverlapSphere(body.position + Vector3.up * up, girth, ~(1 << 2), QueryTriggerInteraction.Ignore))
                if (solid.GetComponentInParent<ActorView>() == null && !(solid is TerrainCollider) && !BillboardGroundingView.IsWalkingSurface(solid.name)) _wrong.Add($"{who} in {solid.name} at {body.position.x:0.0}, {body.position.z:0.0}");
        }

        private IEnumerator Looking(float seconds)
        {
            for (float until = Time.time + seconds; Time.time < until;)
            {
                Look();
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator OnTheTable_NobodyFollows_AndNoAnimalClimbsIt()
        {
            yield return NewAdventure();
            Game.WaitHours(1); // rats and cats come with the first full hour
            yield return Frames(40);
            var friend = World.Actors.Records.First(a => a.IsAlive && a.Role != ActorRole.Player && a.Role != ActorRole.Enemy && a.Role != ActorRole.Guard && Residents.SeedOf(World, a.Id)?.Home.Value == Game.CurrentSettlementKey);
            Assert.That(CompanionService.TryRecruit(World, friend.Id, null, out var why, 1000), Is.True, why);
            var table = Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Where(box => box.name.Contains("Table") && new Vector2(box.bounds.center.x, box.bounds.center.z).magnitude < 4f)
                .OrderByDescending(box => box.bounds.size.x * box.bounds.size.z).First().bounds;
            var along = table.size.x > table.size.z ? Vector3.right : Vector3.forward;
            float half = Mathf.Max(table.extents.x, table.extents.z);
            var end = new[] { 1f, -1f }.Select(way => table.center + along * (way * (half + 1.5f))).OrderBy(spot => Apart(spot, Rig.position)).First(spot => Touching(new Vector3(spot.x, 0.1f, spot.z)) == "nothing");
            yield return WalkTo(end, 0.3f);
            yield return Until(() => ActorView.Of(friend.Id.Value) != null && Apart(ActorView.Of(friend.Id.Value).position, Rig.position) < 4f, "the friend at the player's side");
            yield return Looking(1f);

            // Up with a jump, as anybody would try it.
            yield return Face(table.center);
            Press(Keys.wKey);
            yield return Tap(Keys.spaceKey);
            yield return Until(() => Rig.position.y > table.max.y - 0.05f && Rig.GetComponent<CharacterController>().isGrounded, "the player to stand on the table", 120);
            Release(Keys.wKey);
            yield return Looking(4f);
            PlayerRoutes.Picture("one-ground-table");
            Assert.That(Rig.position.y, Is.GreaterThan(table.max.y - 0.05f));

            // Along it, down at the other end, and round it while the rats run.
            yield return Face(table.center * 2f - end);
            Press(Keys.wKey);
            yield return Looking(1.6f);
            Release(Keys.wKey);
            var middle = Game.Town.Centre;
            foreach (var rat in World.Critters.Where(critter => critter.Kind == "rat" && critter.SiteId.Equals(Residents.SiteOf(Game.Town.Town)))) rat.Cell = middle.Translate(2, 2);
            var round = new[] { new Vector3(3f, 0f, 3f), new Vector3(-3f, 0f, 3f), new Vector3(-3f, 0f, -3f), new Vector3(3f, 0f, -3f), new Vector3(3f, 0f, 3f) };
            foreach (var corner in round)
            {
                yield return Follow(new[] { corner }, 1.2f, () => { Look(); return false; });
                yield return Looking(1.5f);
            }
            Note($"looked {_looked} times at {ActorView.Shown.Count} people and {Object.FindObjectsByType<RuntimeAnimal>(FindObjectsSortMode.None).Length} animals, {_wrong.Count} stood in something");
            Assert.That(_wrong, Is.Empty, string.Join("\n", _wrong.Take(14)));
        }
    }
}
