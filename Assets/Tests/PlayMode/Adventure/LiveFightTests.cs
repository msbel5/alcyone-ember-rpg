using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-17 FIGHT-01 and FIGHT-03, FRP-18 MAGIC-02: one press is one blow, one death costs once.</summary>
    public sealed class LiveFightTests : Swordplay
    {
        [UnityTest]
        public IEnumerator OnePress_IsOneBlow_AndAWallStopsIt()
        {
            yield return NewAdventure();
            yield return TravelTo(World.MainQuest.FinalDelveId);
            RestTheCursor();
            var (inside, outside) = AtAWall();

            // Nobody there. The button stays down for three seconds.
            var foe = OneFoe(outside);
            yield return WalkTo(Corner(1), 0.4f);
            int blows = WorldCombatFeedbackFeed.MyBlowStamp;
            Press(Pointer.leftButton);
            yield return Frames(90);
            Release(Pointer.leftButton);
            yield return Frames(30);
            Assert.That(WorldCombatFeedbackFeed.MyBlowStamp, Is.EqualTo(blows + 1), "a held button is one swing");
            Assert.That(WorldCombatFeedbackFeed.MyBlow, Is.EqualTo(Blow.Miss).Or.EqualTo(Blow.OutOfReach));

            // Somebody a step away on the other side of the wall: neither reaches the other.
            yield return WalkTo(inside, 0.4f);
            yield return Face(ViewOf(foe).transform.position);
            Assert.That(Apart(ViewOf(foe).transform.position, Rig.position), Is.LessThan(3f));
            int health = foe.Vitals.Health.Current, mine = Hero.Vitals.Health.Current;
            for (int i = 0; i < 4; i++)
            {
                yield return Tap(Pointer.leftButton);
                yield return Frames(30);
            }
            Assert.That((foe.Vitals.Health.Current, Hero.Vitals.Health.Current), Is.EqualTo((health, mine)), Game.CombatHud.LastEventLine);

            // The same one in the open, struck as it comes across the room: what a hit says is what is lost, once a click.
            yield return WalkTo(Corner(1), 0.4f);
            int clicks = 0, hits = 0, onTheMove = 0;
            for (int round = 0; round < 30 && foe.IsAlive && Hero.IsAlive; round++)
            {
                if (onTheMove == 0) foe.ApplyVitals(foe.Vitals.WithHealth(new VitalStat(foe.Vitals.Health.Max, foe.Vitals.Health.Max))); // it stands until it was struck walking
                Put(foe, Corner(-1));
                yield return Frames(15);
                blows = WorldCombatFeedbackFeed.MyBlowStamp;
                health = foe.Vitals.Health.Current;
                var stood = ViewOf(foe).transform.position;
                bool walks = false, swung = false;
                for (int frame = 0; frame < 300 && WorldCombatFeedbackFeed.MyBlowStamp == blows; frame++)
                {
                    Aim(ViewOf(foe));
                    if (!swung && UnderTheCrosshair(2.8f + round % 4 * 0.1f) != null) { Press(Pointer.leftButton); clicks++; swung = true; } // the arm needs its time, so a little early
                    else Release(Pointer.leftButton);
                    yield return null;
                    walks = Apart(ViewOf(foe).transform.position, stood) > 0.01f;
                    stood = ViewOf(foe).transform.position;
                }
                Assert.That(WorldCombatFeedbackFeed.MyBlowStamp, Is.EqualTo(blows + 1));
                bool hit = WorldCombatFeedbackFeed.MyBlow == Blow.Hit;
                if (hit) hits++;
                if (hit && walks) onTheMove++;
                Assert.That(health - foe.Vitals.Health.Current, Is.EqualTo(hit ? Mathf.Min(health, WorldCombatFeedbackFeed.MyBlowDamage) : 0));
                Release(Pointer.leftButton);
            }
            LetGo();
            Note($"{clicks} clicks, {hits} hits, {onTheMove} of them while it walked, {foe.Name} {foe.Vitals.Health.Current}/{foe.Vitals.Health.Max}, player {Hero.Vitals.Health.Current}/{Hero.Vitals.Health.Max}");
            Assert.That(foe.IsAlive, Is.False);
            Assert.That(hits, Is.LessThanOrEqualTo(clicks));
            Assert.That(onTheMove, Is.GreaterThan(0), "none was struck while it walked");
        }

        [UnityTest]
        public IEnumerator TwoSpellKeysInOneFrame_PayForOne_AndStrikeOnce()
        {
            yield return NewAdventure();
            yield return TravelTo(World.MainQuest.FinalDelveId);
            RestTheCursor();
            var spot = Vector3.MoveTowards(Corner(1), Corner(-1), 5f); // the bolt carries eight metres
            var foe = OneFoe(AtAWall().Outside);
            yield return WalkTo(Corner(1), 0.4f);
            bool paidOnce = false;
            for (int i = 0; i < 24 && !paidOnce && Hero.IsAlive; i++) // a fizzle costs nothing
            {
                for (int frame = 0; frame < 20; frame++)
                {
                    Put(foe, spot); // and never gets to strike
                    Aim(ViewOf(foe));
                    yield return null;
                }
                int mana = Hero.Vitals.Mana.Current, mine = Hero.Vitals.Health.Current, struck = WorldCombatFeedbackFeed.HitStamp;
                var said = new List<string>();
                Press(Keys.digit1Key); // Flame Bolt
                Press(Keys.digit2Key); // and Mending Touch, in the same frame
                for (int frame = 0; frame < (mana == Hero.Vitals.Mana.Current ? 45 : 220); frame++) // once paid, both stay down through the cooldown
                {
                    Put(foe, spot);
                    Aim(ViewOf(foe));
                    yield return null;
                    if (said.LastOrDefault() != Game.CombatHud.LastEventLine) said.Add(Game.CombatHud.LastEventLine);
                }
                LetGo();
                yield return Frames(3);
                int paid = mana - Hero.Vitals.Mana.Current;
                Note($"mana {mana} -> {Hero.Vitals.Mana.Current}, {foe.Name} {foe.Vitals.Health.Current}/{foe.Vitals.Health.Max}: {string.Join(" / ", said)}");
                Assert.That(paid, Is.EqualTo(0).Or.EqualTo(12), "one of the two, or a fizzle");
                Assert.That(WorldCombatFeedbackFeed.HitStamp - struck, Is.EqualTo(paid > 0 ? 1 : 0));
                Assert.That(Hero.Vitals.Health.Current, Is.LessThanOrEqualTo(mine), "the second spell did nothing");
                paidOnce = paid == 12;
            }
            Assert.That(paidOnce, Is.True, "no cast ever succeeded");
        }

        [UnityTest]
        public IEnumerator ADeathCostsOnce_ALevelIsSpentOnce_AndASaveKeepsBoth()
        {
            yield return NewAdventure(20260u);
            yield return TravelTo(World.MainQuest.FinalDelveId);
            var foe = OneFoe(InRoom(0f, 0f));
            int gold = World.PlayerGold;

            // Standing still until it is over.
            yield return Until(() => !Hero.IsAlive, "the end", 9000);
            yield return Until(() => Shows("YOU HAVE FALLEN."), "the page that says so");
            int toll = gold / 5;
            Assert.That(Shows($"It costs {toll} of your {gold} gold and 8 hours"), Is.True, Everything);
            Assert.That(World.PlayerGold, Is.EqualTo(gold), "nothing is taken before the player has read it");
            var at = Rig.position;
            Press(Keys.wKey);
            yield return Frames(30);
            Release(Keys.wKey);
            Assert.That(Apart(at, Rig.position), Is.LessThan(0.02f), "the dead do not walk");
            long minutes = World.Time.TotalMinutes;
            yield return Click("AWAKEN AT THE LAST SETTLEMENT");
            yield return Until(() => Free, "to wake");
            Assert.That(World.PlayerGold, Is.EqualTo(gold - toll));
            Assert.That(World.Time.TotalMinutes - minutes, Is.InRange(480, 482));
            Assert.That(Hero.Vitals.Health.Current, Is.EqualTo(Hero.Vitals.Health.Max));
            Assert.That(foe.IsAlive && foe.Position.Equals(foe.Home), Is.True, "whoever struck the player down is back at its post");
            yield return Frames(150);
            Assert.That((World.PlayerGold, Hero.Vitals.Health.Current), Is.EqualTo((gold - toll, Hero.Vitals.Health.Max)), "nothing strikes a sleeper awake");

            // The first outlaw felled also settles the bounty on them, and both together are a level.
            int purse = World.PlayerGold, might = Hero.Stats.Mig;
            yield return WalkTo(Corner(1), 0.6f);
            Put(foe, Corner(-1));
            yield return Frames(10);
            var tally = new Tally();
            yield return Fight(tally);
            Assert.That(foe.IsAlive, Is.False, tally.ToString());
            Assert.That((World.PlayerLevel, World.PlayerXp, Hero.Stats.Mig), Is.EqualTo((2, 0, might + 3)), tally.ToString());
            Assert.That(World.PlayerGold, Is.EqualTo(purse + 25 + 50));
            var kept = (World.PlayerLevel, World.PlayerXp, World.PlayerGold, Hero.Stats.Mig, Hero.Vitals.Health.Max, World.PlayerKnownSpellIds.Count);

            yield return Tap(Keys.f5Key);
            Assert.That(Shows("Saved."), Is.True, Everything);
            var before = Rig;
            yield return Tap(Keys.f9Key);
            yield return Until(() => Rig != before && Rig != null, "the load");
            yield return TheWorldStands();
            yield return Frames(90);
            Assert.That((World.PlayerLevel, World.PlayerXp, World.PlayerGold, Hero.Stats.Mig, Hero.Vitals.Health.Max, World.PlayerKnownSpellIds.Count), Is.EqualTo(kept));
            Assert.That(World.Actors.Get(foe.Id).IsAlive, Is.False, "the dead stay dead");
            Assert.That(Free, Is.True, "and no level is offered again: " + Everything);
            Note($"toll {toll} of {gold} gold once, 8 hours; {tally}; level 2, {kept.PlayerXp} XP, {kept.PlayerGold} gold before and after the load");
        }
    }
}
