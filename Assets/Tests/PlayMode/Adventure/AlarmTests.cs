using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>REACT-05: a window breaks in the night, with keys and mouse, before two people who take that differently. Nobody is moved by the
    /// test, there is no model and no sound device, and the morning after is another day.</summary>
    public sealed class AlarmTests : SceneDriver
    {
        [UnityTest]
        public IEnumerator AWindowBreaks_SomebodyWakes_AndTheMorningAfterItIsFound([Values("bold", "timid")] string temper)
        {
            yield return NewAdventure();
            var town = Game.Town;
            // Somebody who sleeps in a front room, takes strangers like that and has a window at the side.
            var (house, sleeper) = town.Plan.Homes().SelectMany(i => Household.Of(World, town, i).Select(who => (i, who)))
                .First(row => Temper.StandsUp(World, row.who) == (temper == "bold") && row.who.Role != ActorRole.Guard && Household.KeeperOf(World, town, row.i) == row.who && Windows(town, row.i).Any());
            Game.WaitHours(17); // one in the morning
            Assert.That(sleeper.ActionState.CurrentAction, Is.EqualTo(ActorActionType.Sleep));
            var wall = Windows(town, house).First();
            var place = town.Plan.Buildings[house];
            var glass = new Vector3(place.OriginX + wall.X, 1.55f, place.OriginZ + wall.Z);
            var street = town.Plan.Free(new GridPosition(Mathf.RoundToInt(glass.x + wall.OutX * 1.6f), Mathf.RoundToInt(glass.z + wall.OutZ * 1.6f)));
            yield return WalkTo(Spot(street), 0.4f);
            yield return LookAt(glass);
            Assert.That(EmberPlayerInteractRaycaster.HasMore, Is.True, $"prompt '{EmberPlayerInteractRaycaster.Prompt}' at {Rig.position} before {glass}");
            yield return Tap(Keys.vKey);
            yield return Until(() => Shows("Break a stranger's window"), "the other ways");
            yield return Click("Break a stranger's window");
            yield return Until(() => Shows("DO IT"), "the warning");
            int cries = World.Events.Events.Count(evt => FirstReaction.Cried(evt, out _) != null);
            yield return Click("DO IT");
            yield return Frames(2);
            Assert.That(World.Alarms.Exists(alarm => alarm.Person.Equals(sleeper.Id)), Is.True, "it is settled with the same step");
            var alarm = World.Alarms.Find(known => known.Person.Equals(sleeper.Id));
            Note($"{temper}: {sleeper.Name}, {sleeper.Role}: {alarm.Reaction} because {alarm.Because}");
            Assert.That(alarm.Reaction, Is.EqualTo(temper == "bold" ? Reaction.Looks : Reaction.Hides));
            while (!Free) { yield return Tap(Keys.escapeKey); yield return Frames(4); }
            yield return Until(() => Shows("Who's there?"), "somebody calling in the dark", 300);
            PlayerRoutes.Picture("alarm-" + temper + "-cry");
            Assert.That(Shows("A voice from the ") || Shows("Somebody: "), Is.True, "whose voice it is, a stranger does not know: " + Everything);
            Assert.That(Shows(sleeper.Name), Is.False);
            Assert.That(World.Events.Events.Count(evt => FirstReaction.Cried(evt, out _) != null), Is.GreaterThan(cries));
            yield return Until(() => sleeper.ActionState.CurrentAction != ActorActionType.Sleep, "the sleeper to get up", 600);
            var view = ActorView.Shown.FirstOrDefault(v => v.HasDomainActorId && v.DomainActorId.Equals(sleeper.Id));
            Assert.That(view == null || view.Bed == null, Is.True, "nobody lies there any more");
            yield return Until(() => sleeper.ActionState.CurrentAction == (temper == "bold" ? ActorActionType.Confront : ActorActionType.Flee) || World.Alarms.Count == 0, "what they do about it", 600);
            yield return Frames(120);
            PlayerRoutes.Picture("alarm-" + temper + "-up");

            // Gone before anybody has a good look. The window stays as it is, and so does what they know.
            yield return WalkTo(Spot(town.Plan.Free(new GridPosition(-6, 18))), 1f);
            Game.WaitHours(9);
            Note($"hour {World.Time.Hour}, bounty {World.PlayerBountyGold}, seen by owner {World.NpcMemory.GetOrCreate(sleeper.Id).Remembers(PlayerCrimeRules.Seen)}");
            var knows = World.NpcMemory.GetOrCreate(sleeper.Id);
            bool saw = knows.Events.Any(known => known.EventType == PlayerCrimeRules.Seen && !known.ActorSeen.IsEmpty);
            Assert.That(knows.Remembers(PropertyCrimeRules.Found) || saw, Is.True, "in the morning it is found");
            Note($"{temper}: in the morning {(saw ? "they had seen who it was" : NpcLocalVoice(sleeper))}");
            Assert.That(Game.ConsultFate("Who broke that window?"), Does.Not.Contain("you broke").IgnoreCase.And.Not.Contain(sleeper.Name));
            World.PlayerGold = 100;
            yield return Frames(30);
            yield return TalkTo(sleeper.Id);
            PlayerRoutes.Picture("alarm-" + temper + "-morning");
            yield return Click("I broke your window.");
            yield return Until(() => World.PlayerGold == 100 - PropertyCrimeRules.DamageFine, "the joiner to be paid");
            var pane = TownThings.OfHouse(town, house).First(thing => thing.Id.Kind == FixtureKind.Window && thing.Id.Number == wall.Number);
            Assert.That(World.Fixtures.Find(pane.Id)?.Damage ?? FixtureDamage.None, Is.EqualTo(FixtureDamage.None));
            Assert.That(Shows("We are even."), Is.True, Everything);
        }

        private static string NpcLocalVoice(ActorRecord who) => EmberCrpg.Simulation.AiDm.NpcLocalVoice.Recall(World, who.Id);

        private static System.Collections.Generic.IEnumerable<HouseWall> Windows(TownScene town, int house)
            => HouseShape.Walls(town.Plan.Buildings[house]).Where(w => w.Gap == WallGap.Window && (w.Number == HouseShape.Left || w.Number == HouseShape.Right));
    }
}
