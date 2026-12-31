using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Magic;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>What the owner saw in the morning sun: people of all sizes without a shadow, and the shadow of an arm without a body.</summary>
    public sealed class ShadowTests : SceneDriver
    {
        private static SpriteRenderer PictureOf(ActorView view) => view.GetComponentsInChildren<SpriteRenderer>(true).First(part => part.name == "Billboard");

        [UnityTest]
        public IEnumerator InTheMorningSun_EverybodyIsAsTallAsAPerson_AndThrowsAShadow()
        {
            yield return NewAdventure();
            RuntimeWeatherController.ProofForce("clear");
            World.PlayerInventory.TryAdd(WorldItemCatalog.CreateLantern(World.MintItem()));
            Game.WaitFor((9 - World.Time.Hour + 24) % 24 * 60);
            yield return Frames(90);
            yield return Tap(Keys.lKey);
            yield return Frames(30);
            var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).First(light => light.type == LightType.Directional);

            var tall = new List<float>();
            foreach (var view in ActorView.Shown.Where(v => v.Bed == null && !v.HasFallen))
            {
                var picture = PictureOf(view);
                tall.Add(picture.bounds.size.y);
                Assert.That(picture.bounds.min.y - view.transform.position.y, Is.EqualTo(0f).Within(0.09f), $"{view.name} stands on their soles"); // a step lifts them a little
                Assert.That(picture.bounds.size.y, Is.InRange(1.6f, 2f), $"{view.name}, with whatever is on their head");
                var shadow = view.GetComponentInChildren<RuntimeFigureShadow>();
                if (view.GetComponent<RuntimeFigureBody>() is { IsShown: true }) // a body in the round throws its own
                {
                    Assert.That((shadow.IsThrown, view.GetComponentInChildren<SkinnedMeshRenderer>().shadowCastingMode), Is.EqualTo((false, ShadowCastingMode.On)), view.name);
                    continue;
                }
                var drawn = shadow.GetComponent<MeshRenderer>();
                Assert.That((shadow.IsThrown, drawn.shadowCastingMode), Is.EqualTo((true, ShadowCastingMode.ShadowsOnly)), view.name);
                Assert.That(Mathf.Abs(Vector3.Dot(shadow.transform.forward, Vector3.ProjectOnPlane(-sun.transform.forward, Vector3.up).normalized)), Is.GreaterThan(0.99f), "it looks to the sun, wherever the player stands");
                Assert.That(drawn.bounds.size.y, Is.EqualTo(picture.bounds.size.y).Within(0.05f), view.name);
            }
            Note($"{tall.Count} people between {tall.Min():0.00} and {tall.Max():0.00} m");
            Assert.That(tall.Count, Is.GreaterThan(5));

            // The player: a trunk, two legs and the arm that hangs, and the other one holds the lamp.
            var own = Rig.GetComponentsInChildren<MeshRenderer>().Where(part => part.name == "OwnBody").ToList();
            Assert.That(own.Count, Is.EqualTo(4));
            Assert.That(own.All(part => part.shadowCastingMode == ShadowCastingMode.ShadowsOnly), Is.True, "nobody sees their own trunk from inside");
            var whole = own[0].bounds;
            own.ForEach(part => whole.Encapsulate(part.bounds));
            Assert.That(whole.size.y, Is.EqualTo(1.86f).Within(0.1f));
            Assert.That(whole.min.y - Rig.position.y, Is.EqualTo(0f).Within(0.1f));

            // Its flame is no second sun by day.
            var flame = Rig.GetComponentInChildren<RuntimeLantern>().GetComponentInChildren<Light>();
            float day = flame.intensity;
            foreach (var lamp in Object.FindObjectsByType<RuntimeLantern>(FindObjectsSortMode.None))
                Assert.That(lamp.GetComponentInChildren<Light>().intensity, Is.LessThan(0.6f), $"{lamp.transform.root.name}/{lamp.transform.parent.name} burns by day, daylight {RuntimeFigureLight.Daylight(lamp.transform.position)}");
            var from = Rig.position;
            var away = Vector3.ProjectOnPlane(sun.transform.forward, Vector3.up).normalized;
            yield return LookAt(from + away * 3f + Vector3.up * 0.2f); // with the sun behind
            PlayerRoutes.Picture("shadow-1-own");
            yield return LookAt(from + Quaternion.Euler(0f, 60f, 0f) * away * 6f + Vector3.up);
            PlayerRoutes.Picture("shadow-2-street");
            yield return LookAt(from - away * 6f + Vector3.up);
            PlayerRoutes.Picture("shadow-3-against");
            yield return Frames(3);
            Game.WaitFor((22 - World.Time.Hour + 24) % 24 * 60);
            yield return Frames(60);
            Assert.That(flame.intensity, Is.GreaterThan(day * 3f), "at night it is what one sees by");
            PlayerRoutes.Picture("shadow-4-night");
            yield return Tap(Keys.lKey);

            // The light of a spell: no square, and no ball before the eyes.
            Hero.ApplyVitals(Hero.Vitals.WithHealth(new Domain.Actors.VitalStat(10, Hero.Vitals.Health.Max)));
            for (int i = 0; i < World.PlayerKnownSpellIds.Count; i++)
            {
                if (World.PlayerKnownSpellIds[i] != WorldSpellCatalog.MendingTouchTemplateId) continue;
                for (int tries = 0; tries < 12 && Hero.Vitals.Health.Current <= 10; tries++)
                {
                    yield return Tap(Keys.digit2Key);
                    yield return Frames(12);
                    PlayerRoutes.Picture("shadow-5-mending");
                    yield return Frames(50);
                }
            }
            RuntimeWeatherController.ProofForce(null);
        }
    }
}
