using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>Nobody walks through anybody (the owner's findings of the evening of 27 December): figures that are sent at each
    /// other through the real town, and its own people at the hours when they all are about.</summary>
    public sealed class PersonalSpaceRoutes : SceneDriver
    {
        private const float Inside = 0.4f; // so near one body stands in the other

        private static ActorViewState At(Vector3 spot) => new ActorViewState(spot, Quaternion.identity, true);

        private static ActorView Figure(string name, Vector3 at)
        {
            var body = new GameObject(name).AddComponent<CapsuleCollider>();
            (body.center, body.radius, body.height) = (Vector3.up * 0.95f, 0.35f, 1.8f);
            var view = body.gameObject.AddComponent<ActorView>();
            view.SetGroundSpeed(1.4f);
            view.SetTarget(At(at), Game);
            return view;
        }

        // Walks them until they are there and gives the nearest any two of them came.
        private IEnumerator Watch(ActorView[] who, float from, float seconds, System.Action<float> nearest)
        {
            float least = 9f, since = Time.time;
            while (Time.time < since + seconds && (Time.time < since + from + 1f || who.Any(view => !view.HasArrived)))
            {
                yield return null;
                if (Time.time < since + from) continue;
                for (int a = 0; a < who.Length; a++)
                    for (int b = a + 1; b < who.Length; b++) least = Mathf.Min(least, Apart(who[a].transform.position, who[b].transform.position));
            }
            nearest(least);
        }

        [UnityTest]
        public IEnumerator SentAtEachOther_TheyPass_AndOnOneSpot_TheyStandBesideEachOther()
        {
            yield return NewAdventure();
            Vector3 inn = Spot(Plan.Doorstep(Plan.Tavern)), shop = Spot(Plan.Doorstep(Plan.Shop));
            var two = new[] { Figure("one", inn), Figure("other", shop) };
            yield return Frames(5);
            two[0].SetTarget(At(shop), Game);
            two[1].SetTarget(At(inn), Game);
            float met = 0f, stood = 0f, walked = 0f, three = 0f;
            yield return Watch(two, 0f, 60f, near => met = near);
            Assert.That(two.All(view => view.HasArrived), Is.True, "and both get there");

            two[0].SetTarget(At(inn), Game); // where the other one is
            yield return Watch(two, 0f, 60f, _ => { });
            yield return Watch(two, 2f, 4f, near => stood = near);
            var room = Plan.Room(Plan.Tavern).Select(Spot).First(spot => Touching(spot + Vector3.up * 0.1f) == "nothing");
            foreach (var view in two) view.SetTarget(At(shop), Game); // side by side through the town, and in at a door
            yield return Watch(two, 1f, 60f, near => walked = near);
            foreach (var view in two) view.SetTarget(At(room), Game);
            yield return Watch(two, 1f, 60f, near => walked = Mathf.Min(walked, near));
            var all = two.Append(Figure("third", room)).ToArray();
            yield return Watch(all, 3f, 6f, near => three = near);
            Note($"nearest: head on {met:0.00} m, on one spot {stood:0.00} m, side by side and through a door {walked:0.00} m, three on one spot {three:0.00} m");
            foreach (var view in all) Object.Destroy(view.gameObject);
            Assert.That(met, Is.GreaterThan(0.5f), "head on");
            Assert.That(stood, Is.GreaterThan(0.6f), "on one spot");
            Assert.That(walked, Is.GreaterThan(Inside), "side by side");
            Assert.That(three, Is.GreaterThan(Inside), "three on one spot");
        }

        [UnityTest]
        public IEnumerator WhenTheyAllAreAbout_NobodyStandsInAnybody([Values(6, 12, 19)] int hour)
        {
            yield return NewAdventure();
            Game.WaitHours((hour - World.Time.Hour + 24) % 24);
            yield return Frames(60);
            var since = new Dictionary<(ActorView, ActorView), float>();
            var longest = new Dictionary<string, float>();
            float all = 0f, met = 0f;
            for (float until = Time.time + 25f; Time.time < until;)
            {
                yield return null;
                var people = ActorView.Shown.Where(view => view.Bed == null && !view.HasFallen).ToList();
                all += Time.deltaTime * people.Count;
                for (int a = 0; a < people.Count; a++)
                    for (int b = a + 1; b < people.Count; b++)
                    {
                        var pair = (people[a], people[b]);
                        if (Mathf.Abs(people[a].transform.position.y - people[b].transform.position.y) > 1f || Apart(people[a].transform.position, people[b].transform.position) > Inside) { since.Remove(pair); continue; }
                        met += Time.deltaTime;
                        if (!since.ContainsKey(pair)) since[pair] = Time.time;
                        string who = people[a].name + " in " + people[b].name;
                        longest[who] = Mathf.Max(longest.TryGetValue(who, out float known) ? known : 0f, Time.time - since[pair]);
                    }
            }
            Note($"{hour}:00: {all:0} seconds of people looked at, {met:0.0} of them one in another: {string.Join(", ", longest.OrderByDescending(row => row.Value).Take(4).Select(row => $"{row.Key} {row.Value:0.0} s"))}");
            Assert.That(longest.Where(row => row.Value > 1f).Select(row => row.Key), Is.Empty);
        }
    }
}
