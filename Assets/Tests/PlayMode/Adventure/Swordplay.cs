using System;
using System.Collections;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Presentation.Ember.Combat;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// A careful player with a keyboard and a mouse. They aim with the mouse, wait for the foe to draw back, need a third
    /// of a second to see it, step away or stand it behind the guard, and strike twice while it recovers. They know only
    /// what is drawn, and nobody's health is ever written.
    /// </summary>
    public abstract class Swordplay : SceneDriver
    {
        protected const float MendingHeals = 6f;
        private const float Reaction = 0.35f;
        private const float SwingSeconds = 0.85f; // the arm is free again after 0.72, and a click before that is lost

        protected sealed class Tally
        {
            public float Seconds;
            public int Swings, Hits, Misses, Dealt, Taken, Guarded, Dodged, Mended, Mana, Nights, Fallen;

            public override string ToString() => $"{Seconds:0} s of fighting, {Swings} swings, {Hits} hits for {Dealt}, {Misses} misses; {Taken} health lost, "
                + $"{Dodged} blows dodged, {Guarded} caught; {Mended} times mended for {Mana} mana, {Nights} nights slept, {Fallen} foes down";
        }

        protected static Transform Eye => Rig.Find("EyeCamera");

        // One dweller comes to the first room, the others are out of the story.
        protected static ActorRecord OneFoe(Vector3 at)
        {
            var foes = World.Actors.Records.Where(a => a.Role == ActorRole.Enemy && ActorView.Shown.Any(v => v.HasDomainActorId && v.DomainActorId.Equals(a.Id))).ToList();
            Assert.That(foes, Is.Not.Empty);
            foreach (var other in foes.Skip(1)) other.ApplyVitals(other.Vitals.WithHealth(new VitalStat(0, other.Vitals.Health.Max)));
            Put(foes[0], at);
            return foes[0];
        }

        protected static void Put(ActorRecord who, Vector3 at)
            => who.MoveTo(Game.BillboardOriginCell().Translate(Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.z)));

        protected static ActorView ViewOf(ActorRecord who) => ActorView.Shown.First(v => v.HasDomainActorId && v.DomainActorId.Equals(who.Id));

        // Metres from the middle of the first room, in the scene.
        protected static Vector3 InRoom(float x, float z)
        {
            var town = DelveGround.For(Plan.Seed).ToTown((x, z));
            return new Vector3(town.X, 0f, town.Z);
        }

        // The two corners without a chest or a ladder.
        protected static Vector3 Corner(int side)
        {
            var room = DelveGround.For(Plan.Seed).First;
            return InRoom(-side * (room.Width / 2f - 1.2f), side * (room.Height / 2f - 1.2f));
        }

        // Two spots a blade's length apart with a wall between them.
        protected static (Vector3 Inside, Vector3 Outside) AtAWall()
        {
            var room = DelveGround.For(Plan.Seed).First;
            var origin = Game.BillboardOriginCell();
            GridPosition Cell(Vector3 at) => origin.Translate(Mathf.RoundToInt(at.x), Mathf.RoundToInt(at.z));
            foreach (var (x, z) in new[] { (1f, 0f), (-1f, 0f), (0f, 1f), (0f, -1f) })
            {
                float half = (x != 0f ? room.Width : room.Height) / 2f;
                var inside = InRoom(x * (half - 0.9f), z * (half - 0.9f));
                var outside = InRoom(x * (half + 1.2f), z * (half + 1.2f));
                if (!Sight.Clear(World, Cell(inside), Cell(outside))) return (inside, outside);
            }
            Assert.Fail("a room of doors");
            return default;
        }

        private static bool Hostile(ActorView view, out ActorRecord foe)
        {
            foe = null;
            return view.HasDomainActorId && World.Actors.TryGet(view.DomainActorId, out foe) && foe.IsAlive && foe.Role == ActorRole.Enemy;
        }

        private static bool InSight(ActorView view)
            => !Physics.Linecast(Eye.position, view.transform.position + Vector3.up, out var hit, ~(1 << 2), QueryTriggerInteraction.Ignore)
                || hit.collider.GetComponentInParent<ActorView>() != null;

        /// <summary>The nearest foe the player can see.</summary>
        protected static ActorView Threat(float within = 9f) => ActorView.Shown
            .Where(v => Hostile(v, out _) && Apart(v.transform.position, Rig.position) < within && InSight(v))
            .OrderBy(v => Apart(v.transform.position, Rig.position)).FirstOrDefault();

        /// <summary>Whom the crosshair rests on within the blade's reach.</summary>
        protected static ActorView UnderTheCrosshair(float reach = 2.6f)
            => Physics.Raycast(Eye.position, Eye.forward, out var hit, reach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.collider.GetComponentInParent<ActorView>() : null;

        protected void Aim(ActorView at)
        {
            var to = at.transform.position + Vector3.up - Eye.position;
            float turn = Mathf.DeltaAngle(Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            float pitch = Mathf.DeltaAngle(0f, Eye.localEulerAngles.x);
            float wanted = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            Nudge(Mathf.Clamp(turn * Eagerness * 5f, -300f, 300f), Mathf.Clamp((pitch - wanted) * Eagerness * 5f, -150f, 150f));
        }

        /// <summary>Where no button is, because a click there is also a click on the screen.</summary>
        protected void RestTheCursor() => PointAt(new Vector2(Screen.width * 0.5f, Screen.height * 0.38f));

        /// <summary>Until nobody hostile is in sight any more.</summary>
        protected IEnumerator Fight(Tally tally)
        {
            LetGo();
            RestTheCursor();
            yield return null;
            float began = Time.time, seenAt = -1f, ready = 0f, calm = 0f;
            KeyControl[] away = null;
            KeyControl round = null;
            int left = 2, blows = WorldCombatFeedbackFeed.MyBlowStamp, foes = WorldCombatFeedbackFeed.FoeBlowStamp, felled = WorldCombatFeedbackFeed.FelledStamp;
            float nextReading = 15f;
            while (Hero.IsAlive && calm < 1f)
            {
                if (Time.time - began > nextReading)
                {
                    nextReading += 30f;
                    var closest = Threat();
                    Note($"Fight {Time.time - began:F0}s. Free {Free}, player {Rig.position}, target {closest?.transform.position}, " +
                        $"aim {UnderTheCrosshair()?.DomainActorId.Value}, windup {WorldCombatFeedbackFeed.WindupId}, swings {tally.Swings}");
                }
                if (Time.time - began > 400f) Assert.Fail($"a fight without an end: {tally}. {Game.CombatHud.LastEventLine}");
                if (InGameUiController.ActiveOpeningDismiss != null) break; // the last page of the story lies over it
                if (!Free)
                {
                    LetGo();
                    yield return SpendTheLevel();
                    RestTheCursor();
                    continue;
                }
                var foe = Threat();
                calm = foe != null ? 0f : calm + Time.deltaTime;
                bool drawn = foe != null && WorldCombatFeedbackFeed.WindupId != 0UL;
                if (!drawn && seenAt >= 0f) left = 2; // its blow is spent, now it recovers
                seenAt = !drawn ? -1f : seenAt < 0f ? Time.time : seenAt;
                bool warned = drawn && Time.time - seenAt >= Reaction;
                float gap = foe == null ? 99f : Apart(foe.transform.position, Rig.position);
                // The Warden is slow enough to step away from. Everybody else strikes before the step is done.
                if (!warned) away = null;
                else if (away == null) away = WorldCombatFeedbackFeed.Crouch.Id != 0UL ? OutOfTheLane() : foe.name.Contains("Warden of") ? WayOut(foe.transform.position) : Array.Empty<KeyControl>();
                bool steps = away?.Length > 0;
                // Nobody waits in a corner for the next blow: between two of them one walks round the Warden to where there is room.
                if (foe == null || drawn || !foe.name.Contains("Warden of") || WayOut(foe.transform.position).Length > 0) round = null;
                else if (round == null || SideRoom(round) < 0.15f) round = SideRoom(Keys.aKey) > SideRoom(Keys.dKey) ? Keys.aKey : Keys.dKey;
                if (foe != null && !steps) Aim(foe); // one looks where one was while stepping away
                foreach (var key in new[] { Keys.sKey, Keys.aKey, Keys.dKey }) Hold(key, steps && (WorldCombatFeedbackFeed.Crouch.Id != 0UL ? InTheLane(0.25f) : gap < 3.4f) && away.Contains(key) || key == round);
                Hold(Pointer.rightButton, warned && !steps);
                Hold(Keys.wKey, foe != null && !drawn && gap > 1.8f);

                if (Pointer.leftButton.isPressed) Release(Pointer.leftButton);
                else if (foe != null && !warned && left > 0 && Time.time >= ready && UnderTheCrosshair() == foe)
                {
                    Press(Pointer.leftButton);
                    left--;
                    tally.Swings++;
                    ready = Time.time + SwingSeconds;
                }
                yield return null;

                if (WorldCombatFeedbackFeed.MyBlowStamp != blows)
                {
                    Assert.That(WorldCombatFeedbackFeed.MyBlowStamp, Is.EqualTo(blows + 1), "one swing, one blow");
                    blows++;
                    if (WorldCombatFeedbackFeed.MyBlow == Blow.Hit) { tally.Hits++; tally.Dealt += WorldCombatFeedbackFeed.MyBlowDamage; }
                    else tally.Misses++;
                }
                if (WorldCombatFeedbackFeed.FoeBlowStamp != foes)
                {
                    foes = WorldCombatFeedbackFeed.FoeBlowStamp;
                    if (WorldCombatFeedbackFeed.FoeBlow == Blow.Hit) tally.Taken += WorldCombatFeedbackFeed.FoeBlowDamage;
                    else if (WorldCombatFeedbackFeed.FoeBlow == Blow.OutOfReach) tally.Dodged++;
                    else tally.Guarded++;
                }
            }
            LetGo();
            tally.Seconds += Time.time - began;
            tally.Fallen += WorldCombatFeedbackFeed.FelledStamp - felled;
            yield return Frames(3);
        }

        // The strip on the floor says where it will come. One goes to the nearer side of it, or to the one that has room.
        private KeyControl[] OutOfTheLane()
        {
            var (_, from, to, _) = WorldCombatFeedbackFeed.Crouch;
            var way = new Vector3(to.X - from.X, 0f, to.Z - from.Z);
            bool onItsRight = Vector3.Cross(way, Rig.position - new Vector3(from.X, 0f, from.Z)).y > 0f; // seen along the rush
            KeyControl Towards(bool right) => Vector3.Dot(Quaternion.Euler(0f, Yaw + 90f, 0f) * Vector3.forward, Vector3.Cross(Vector3.up, way) * (right ? 1f : -1f)) > 0f ? Keys.dKey : Keys.aKey;
            var near = Towards(onItsRight);
            return new[] { SideRoom(near) > 1.2f ? near : Towards(!onItsRight) };
        }

        private static bool InTheLane(float spare)
        {
            var (_, from, to, _) = WorldCombatFeedbackFeed.Crouch;
            var side = Vector3.Cross(Vector3.up, new Vector3(to.X - from.X, 0f, to.Z - from.Z).normalized) * spare;
            var at = Rig.position;
            return EmberCrpg.Simulation.Combat.FoeLeap.Catches(from, to, (at.x + side.x, at.z + side.z)) || EmberCrpg.Simulation.Combat.FoeLeap.Catches(from, to, (at.x - side.x, at.z - side.z));
        }

        // Back, slantwise or along the wall: of the ways that lead out of reach in time, the one with the most room, so as not
        // to end in a corner.
        private KeyControl[] WayOut(Vector3 foe)
        {
            const float made = 2.4f; // metres in the time there is
            return new[] { (Keys: new[] { Keys.sKey }, Side: 180f), (Keys: new[] { Keys.sKey, Keys.aKey }, Side: -135f), (Keys: new[] { Keys.sKey, Keys.dKey }, Side: 135f),
                    (Keys: new[] { Keys.aKey }, Side: -90f), (Keys: new[] { Keys.dKey }, Side: 90f) }
                .Select(w => (w.Keys, Way: Quaternion.Euler(0f, Yaw + w.Side, 0f) * Vector3.forward))
                .Select(w => (w.Keys, w.Way, Room: RoomAlong(w.Way)))
                .Where(w => w.Room >= made && Apart(Rig.position + w.Way * made, foe) > 2.8f)
                .OrderByDescending(w => w.Room).Select(w => w.Keys).FirstOrDefault() ?? Array.Empty<KeyControl>();
        }

        private float SideRoom(KeyControl key) => RoomAlong(Quaternion.Euler(0f, Yaw + (key == Keys.aKey ? -90f : 90f), 0f) * Vector3.forward);

        private static float RoomAlong(Vector3 way)
            => Physics.CapsuleCast(Rig.position + Vector3.up * 0.4f, Rig.position + Vector3.up * 1.5f, 0.33f, way, out var wall, 6f, ~(1 << 2), QueryTriggerInteraction.Ignore)
                ? wall.distance : 6f;

        /// <summary>The level-up page came up by itself: five points, a spell, and the button.</summary>
        protected IEnumerator SpendTheLevel()
        {
            Assert.That(Shows("LEVEL UP!"), Is.True, Everything);
            foreach (int row in new[] { 0, 0, 0, 2, 2 }) // might and endurance
                yield return Click(Screen2D.Query<Button>().ToList().Where(b => b.text == "+").ElementAt(row));
            if (!World.PlayerKnownSpellIds.Contains("ember_ward")) yield return Click("Ember Ward");
            yield return Click("CONFIRM");
            yield return Until(() => Free, "the level to be spent");
        }

        /// <summary>Mending Touch while the mana lasts, then a night's sleep.</summary>
        protected IEnumerator Recover(Tally tally)
        {
            for (int i = 0; i < 12 && Threat() == null && Free && Hero.Vitals.Mana.Current >= 10 && Hero.Vitals.Health.Current + MendingHeals <= Hero.Vitals.Health.Max; i++)
            {
                yield return Until(() => Game.ReadSpells()[1].ReadyIn == 0, "the spell to be ready");
                int mana = Hero.Vitals.Mana.Current;
                yield return Tap(Keys.digit2Key);
                yield return Frames(45);
                if (Hero.Vitals.Mana.Current >= mana) continue; // it fizzled
                tally.Mended++;
                tally.Mana += mana - Hero.Vitals.Mana.Current;
            }
            if (Threat() != null || !Free || Hero.Vitals.Health.Current * 3 > Hero.Vitals.Health.Max * 2) yield break;
            yield return Sleep();
            tally.Nights++;
        }

        protected IEnumerator Sleep()
        {
            long before = World.Time.TotalMinutes;
            yield return Tap(Keys.hKey);
            yield return Until(() => Shows("SLEEP UNTIL DAWN"), "the page to rest");
            yield return Tap(Keys.hKey);
            yield return Until(() => World.Time.TotalMinutes > before + 30, "the night to begin");
            yield return Until(() => !Shows("You sleep") && !Shows("Day breaks"), "the night to end", 3000);
        }

        /// <summary>Walks there and fights whoever shows up on the way.</summary>
        protected IEnumerator Brave(Vector3 goal, float near, Tally tally)
        {
            for (int leg = 0; leg < 60; leg++)
            {
                if (InGameUiController.ActiveOpeningDismiss != null) yield break;
                yield return WalkTo(goal, near, () => !Free || Threat() != null);
                if (Free && Threat() == null)
                {
                    if (Apart(Rig.position, goal) < near + 0.3f) yield break;
                    continue; // somebody only passed behind a doorway
                }
                yield return Fight(tally);
                Assert.That(Hero.IsAlive, Is.True, $"fell on the way: {tally}. {Game.CombatHud.LastEventLine}");
                yield return Recover(tally);
            }
            Assert.Fail($"the way never ended: {tally}");
        }

        /// <summary>Behind the last seal of the large world, where a pillar hides one from the other: round it and round it, until one of them is down.</summary>
        protected IEnumerator FaceTheLast(Tally tally)
        {
            var ground = DelveGround.For(Plan.Seed);
            var middle = ground.Middle(ground.Last);
            float wide = ground.Last.Width / 2f - 1.6f, deep = ground.Last.Height / 2f - 1.6f;
            var corners = new[] { (wide, deep), (wide, -deep), (-wide, -deep), (-wide, deep) }.Select(at => ground.ToTown((middle.X + at.Item1, middle.Z + at.Item2))).ToList();
            yield return WalkTo(RuntimeDungeonLayoutInfo.BossDoorWorld, 0.8f, () => Threat() != null);
            for (int corner = 0; World.MainQuest.Act == 3 && Hero.IsAlive; corner++)
            {
                Assert.That(corner, Is.LessThan(40), $"no end in sight: {tally}");
                if (Threat() == null) yield return WalkTo(new Vector3(corners[corner % 4].X, 0f, corners[corner % 4].Z), 0.8f, () => !Free || Threat() != null);
                if (Threat() != null || !Free) yield return Fight(tally);
            }
        }

        /// <summary>People work from six to eight.</summary>
        protected IEnumerator WaitForDaylight()
        {
            while (World.Time.Hour < 8 || World.Time.Hour > 17)
            {
                long before = World.Time.TotalMinutes;
                yield return Tap(Keys.tKey);
                yield return Until(() => Shows("WAIT 1 HOUR"), "the page to wait");
                yield return Tap(Keys.enterKey);
                yield return Until(() => World.Time.TotalMinutes >= before + 60 && !Shows("An hour passes"), "the hour to pass");
            }
            yield return Frames(90); // for everybody to walk where the hour has them
        }

        /// <summary>Goes up to somebody, clicks the topic, reads the answer and leaves.</summary>
        protected IEnumerator Ask(ActorId who, string topic)
        {
            yield return TalkTo(who);
            yield return Click(topic);
            yield return Frames(5);
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the talk to end");
        }
    }
}
