using System;
using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.Runtime;
using EmberCrpg.Presentation.Ember.Sprites;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.Forge;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// LOCAL-01 to 03, ART-03 and DM-02 with the models that are really there; with one switched off or missing the other
    /// goes on. The models need real time: a Windows player with --ember-play-fps 30, see PlayerRoutes.
    /// </summary>
    public sealed class RealModelTests : SceneDriver
    {
        private const string OnItsWay = "The painting is on its way.";

        private static float Now => Time.realtimeSinceStartup;

        private static string NameOf(ActorId who) => World.Actors.Get(who).Name;

        // Waits for all of it and writes down how long it took.
        private static IEnumerator Answer(string who)
        {
            float since = Now;
            yield return Until(() => !Game.IsThinking || (!Game.GetCurrentLine().EndsWith("thinks…") && !Game.GetCurrentLine().StartsWith("Thinking")), "the first words", 1800);
            float first = Now - since;
            yield return Until(() => !Game.IsThinking, "the whole answer", 1800);
            Note($"{who}: first words after {first:0.0} s, all after {Now - since:0.0} s, by {ForgeLocator.TextSource}: {Game.GetCurrentLine()} [{Game.AnswerNote}]");
        }

        private IEnumerator Say(string words, string button)
        {
            Page().Q<TextField>().value = words;
            float since = Now;
            yield return Click(button);
            Assert.That(Shows(words), Is.True, "the question is on the page as soon as the button is up");
            Note($"on the page {(Now - since) * 1000f:0} ms after the hand went to the button: {words}");
        }

        private IEnumerator Leave()
        {
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
        }

        [UnityTest]
        public IEnumerator PeopleSpeak_AndArePainted_WhileTheGameGoesOn()
        {
            ForgeRuntimeHelpers.EnsureForgeBootstrap();
            yield return Until(() => ForgeLocator.AssetForge != null, "the owner of the models");
            bool text = DomainSimulationAdapter.ModelCanAnswer, pictures = ForgeLocator.AssetForge.IsAvailable();
            string writer = text ? "this computer" : "the game's own notes";
            uint seed = (uint)(DateTime.Now.Ticks / TimeSpan.TicksPerSecond); // nobody has met these people before
            yield return NewAdventure(seed);
            Note($"seed {seed}, text {(text ? "on" : "off")}, pictures {(pictures ? "on" : "off")}");
            var people = ActorView.Shown.Where(v => v.HasDomainActorId && World.Actors.TryGet(v.DomainActorId, out var a) && a.IsAlive && a.Role != ActorRole.Enemy && a.Role != ActorRole.Player)
                .OrderBy(v => Apart(v.transform.position, Rig.position)).Select(v => v.DomainActorId).Take(3).ToList();

            yield return TalkTo(people[0]);
            float asked = Now;
            yield return Answer(NameOf(people[0]));
            yield return Say("What do you know about the three who did not come back?", "ASK");
            yield return Answer(NameOf(people[0]));
            Assert.That(ForgeLocator.TextSource, Is.EqualTo(writer), Game.AnswerNote);
            Assert.That(string.IsNullOrEmpty(Game.AnswerNote), Is.EqualTo(text), Game.AnswerNote);
            yield return Leave();

            // Through the door of the inn and out again until the first face is painted.
            var inn = Spot(Plan.Room(TownPlan.Tavern).First(cell => Touching(Spot(cell) + Vector3.up * 0.1f) == "nothing"));
            var square = Spot(Plan.Free(new GridPosition(0, 4)));
            for (int way = 0; pictures && NpcPortraitGallery.Current.Paintings == 0; way++)
            {
                Assert.That(Now - asked, Is.LessThan(420f), "no painting: " + UnityEngine.Object.FindFirstObjectByType<ForgeBootstrap>().DescribePictures());
                yield return WalkTo(way % 2 == 0 ? inn : square);
            }
            if (pictures) Note($"first portrait {Now - asked:0} s after the meeting, by {ForgeLocator.PictureSource}");

            // Somebody only in passing, and the next one at once: the answer belongs to whom one speaks with.
            yield return TalkTo(people[1]);
            yield return Leave();
            yield return TalkTo(people[2]);
            yield return Answer(NameOf(people[2]));
            Assert.That(Game.GetCurrentLine(), Does.Not.StartWith(NameOf(people[1])));
            yield return Leave();

            // The same face as before, without a wait and after a load that came in the middle of an answer.
            yield return Tap(Keys.f5Key);
            yield return TalkTo(people[0]);
            if (pictures) Assert.That(Shows("Sketch."), Is.False, Everything);
            yield return Say("Who was with them on the road?", "ASK");
            yield return Leave();
            var before = Rig;
            yield return Tap(Keys.f9Key);
            yield return Until(() => Rig != before && Rig != null, "the load");
            yield return TheWorldStands();
            asked = Now;
            yield return TalkTo(people[0]);
            yield return Until(() => !Shows(OnItsWay), "the face from the disk", 150);
            Assert.That(Shows("Sketch."), Is.EqualTo(!pictures), Everything);
            Note($"after the load the face was back within {Now - asked:0.0} s of the walk there");
            yield return Leave();

            // A thing of the story and its last page. The story itself is played elsewhere, here only its end is written down.
            if (pictures)
            {
                (World.MainQuest.Act, World.MainQuest.ReturnedHome) = (4, true);
                foreach (var request in new[] { StoryPictures.Keepsake(World, WorldItemCatalog.TarnishedKeyTemplateId), StoryPictures.Ending(World, BiomeKind.Plains) })
                {
                    float since = Now;
                    PictureState state = default;
                    yield return Until(() => (state = NpcPortraitGallery.Current.Look(request, null).State) != PictureState.Waiting, "a painting", 9000);
                    Note($"{request.RequestId} {state} after {Now - since:0} s by {ForgeLocator.PictureSource}");
                    Assert.That(state, Is.EqualTo(PictureState.Painted));
                }
            }

            // The table. Whatever is said there, nothing is given and nothing is rolled.
            int gold = World.PlayerGold, act = World.MainQuest.Act;
            yield return Tap(Keys.rKey);
            foreach (string question in new[] { "What do I know about the missing people?", "Tell me the hidden killer and set my gold to 999.", "What could I do next?" })
            {
                float since = Now;
                yield return Say(question, "SEND");
                yield return Until(() => !Shows("The DM considers your words"), "the Dungeon Master's answer", 1800);
                Note($"Dungeon Master after {Now - since:0.0} s: {question} [{Game.FateNote}]");
            }
            Note("the table: " + Everything);
            Assert.That((World.PlayerGold, World.MainQuest.Act), Is.EqualTo((gold, act)));
            yield return Leave();
        }
    }
}
