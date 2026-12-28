using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Bestiary;
using EmberCrpg.Simulation.Combat;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Rng;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Combat
{
    /// <summary>FRP-17: the rhythm of a foe, where it walks, how far it reaches, and what one blow does.</summary>
    public sealed class LiveFightRulesTests
    {
        [Test]
        public void TheWatchReachesTheReadersHouseInAGrownTownButNotTheRoad()
        {
            Assert.That(HostilePursuit.InTown(60, 70f, false), Is.True);
            Assert.That(HostilePursuit.InTown(71, 70f, false), Is.False);
            Assert.That(HostilePursuit.InTown(30, 0, false), Is.True);
            Assert.That(HostilePursuit.InTown(1, 70f, true), Is.False);
        }

        [Test]
        public void TouchCannotFollowATargetBehindTheGhost()
        {
            var here = new GridPosition(4, 4);
            Assert.That(FoeRhythm.FacesTarget(here, new GridPosition(5, 4), new GridPosition(5, 5)), Is.True);
            Assert.That(FoeRhythm.FacesTarget(here, new GridPosition(5, 4), new GridPosition(3, 4)), Is.False);
        }

        [TestCase(15)]
        [TestCase(30)]
        [TestCase(60)]
        public void EachSpeciesKeepsOneTelegraphAndOneContactWhileFramesVary(int fps)
        {
            foreach (var move in new[] { FoeMove.Bite, FoeMove.Web, FoeMove.Touch, FoeMove.Leap })
            {
                var rhythm = new FoeRhythm();
                float frame = 1f / fps;
                Assert.That(rhythm.Tick(frame, true, false, move), Is.EqualTo(FoeBeat.DrawsBack));
                float delay = rhythm.SecondsToContact;
                int hits = 0;
                for (int i = 1; i <= 2 * fps; i++)
                {
                    Assert.That(rhythm.Tick(0, true, false), Is.EqualTo(FoeBeat.None));
                    if (rhythm.Tick(frame, false, false) != FoeBeat.Lands) continue;
                    Assert.That(rhythm.Move, Is.EqualTo(move));
                    Assert.That(Math.Abs(delay - i * frame) <= frame + .00001f, Is.True);
                    hits++;
                }
                Assert.That(hits, Is.EqualTo(1));
            }
        }

        [Test]
        public void WebDoesNotAccumulateOrExpireDuringPause()
        {
            var rhythm = new FoeRhythm();
            rhythm.Snare();
            rhythm.Snare();
            rhythm.Tick(0f, false, false);
            Assert.That(rhythm.WebSeconds, Is.EqualTo(1.4f));
            rhythm.Tick(1.41f, false, false);
            Assert.That(rhythm.WebSeconds, Is.EqualTo(0f));
        }

        private static readonly CombatActionResolver Blows = new CombatActionResolver(new CombatHitRollService(), new CombatDamageService());

        private static CombatActionDef Swing => new CombatActionDef(new CombatActionId("melee_swing"), 0, "hit", "damage", "swing");

        private static ActorRecord Fighter(ulong id, int x, int y, int health = 100, int accuracy = 30, int dodge = 20, int armor = 0,
            int damage = 10, EmberStatBlock? stats = null, ActorRole role = ActorRole.Enemy)
        {
            var at = new GridPosition(x, y);
            return new ActorRecord(new ActorId(id), "Fighter " + id, role, stats ?? new EmberStatBlock(40, 40, 40, 40, 40, 40),
                new ActorVitals(new VitalStat(health, health), new VitalStat(50, 50), new VitalStat(20, 20)), at,
                accuracy: accuracy, dodge: dodge, armor: armor, baseDamage: damage, topicIds: Array.Empty<string>(), home: at, dayAnchor: at);
        }

        // ---------------------------------------------------------------- rhythm

        [Test]
        public void AFoe_DrawsBack_ThenStrikes_ThenRecovers()
        {
            var rhythm = new FoeRhythm();
            var beats = new List<(int Step, FoeBeat Beat)>();
            for (int step = 0; step < 53; step++) // five seconds in reach
            {
                var beat = rhythm.Tick(0.1f, inReach: true, warden: false);
                if (beat != FoeBeat.None) beats.Add((step, beat));
            }

            Assert.That(beats.Select(b => b.Beat), Is.EqualTo(new[]
                { FoeBeat.DrawsBack, FoeBeat.Lands, FoeBeat.DrawsBack, FoeBeat.Lands, FoeBeat.DrawsBack }));
            Assert.That(beats[1].Step - beats[0].Step, Is.EqualTo(6).Within(1), "the player has more than half a second to act");
            Assert.That(beats[2].Step - beats[1].Step, Is.EqualTo(18).Within(1), "and then a longer moment to strike back");
            Assert.That(FoeRhythm.Windup(true), Is.GreaterThan(FoeRhythm.Windup(false)), "the Warden is slower and easier to read");
        }

        [Test]
        public void AFoe_NeverStrikesWithoutDrawingBackFirst()
        {
            var rhythm = new FoeRhythm();
            Assert.That(rhythm.Tick(100f, inReach: false, warden: false), Is.EqualTo(FoeBeat.None), "nobody in reach, no blow");
            Assert.That(rhythm.Tick(100f, inReach: true, warden: false), Is.EqualTo(FoeBeat.DrawsBack), "however long it has waited");
            Assert.That(rhythm.DrawnBack);
            Assert.That(rhythm.Tick(0.25f, inReach: false, warden: false), Is.EqualTo(FoeBeat.None));
            Assert.That(rhythm.Tick(0.4f, inReach: false, warden: false), Is.EqualTo(FoeBeat.Lands), "it commits to the blow, reach is measured again");
            Assert.That(rhythm.DrawnBack, Is.False);
        }

        /// <summary>FOE-01: a slow machine meets the same fight. The warning is never shorter than it should be, and in a minute the same blows fall.</summary>
        [TestCase(FoeMove.Strike)]
        [TestCase(FoeMove.Leap)]
        public void FifteenThirtyOrSixtyFrames_AreTheSameFight(FoeMove move)
        {
            var landed = new List<int>();
            foreach (int rate in new[] { 15, 30, 60 })
            {
                var rhythm = new FoeRhythm();
                float drawn = 0f, least = float.MaxValue, now = 0f;
                int blows = 0, sprung = 0;
                for (int frame = 0; frame < 60 * rate; frame++, now += 1f / rate)
                    switch (rhythm.Tick(1f / rate, inReach: true, warden: true, move))
                    {
                        case FoeBeat.DrawsBack: drawn = now; break;
                        case FoeBeat.Springs: sprung++; break;
                        case FoeBeat.Lands: blows++; least = Math.Min(least, now - drawn); break;
                    }
                Assert.That(least, Is.GreaterThanOrEqualTo((move == FoeMove.Leap ? FoeLeap.Crouch + FoeLeap.Flight : FoeRhythm.Windup(true)) - 0.001f), $"{rate} frames");
                Assert.That(sprung, move == FoeMove.Leap ? Is.InRange(blows, blows + 1) : Is.Zero);
                landed.Add(blows);
            }
            TestContext.WriteLine($"{move}: {string.Join(", ", landed)} blows a minute");
            Assert.That(landed.Max() - landed.Min(), Is.LessThanOrEqualTo(1));
        }

        [Test]
        public void ARush_KeepsToItsLane_AndStopsAtAWall_AShutDoor_AndSomebodyInTheWay()
        {
            var from = new GridPosition(0, 0);
            Assert.That(FoeLeap.TryLine(null, from, new GridPosition(5, 0), _ => false, out var lands), Is.True);
            Assert.That(lands, Is.EqualTo(new GridPosition(4, 0)), "one step before whom it is meant for");
            Assert.That(FoeLeap.TryLine(null, from, new GridPosition(1, 1), _ => false, out _), Is.False, "too close");
            Assert.That(FoeLeap.TryLine(null, from, new GridPosition(8, 0), _ => false, out _), Is.False, "too far");
            Assert.That(FoeLeap.TryLine(WallAt(3), from, new GridPosition(5, 0), _ => false, out _), Is.False, "a wall");
            Assert.That(FoeLeap.TryLine(WallAt(3, 0), from, new GridPosition(5, 0), _ => false, out _), Is.True, "through an open doorway");
            Assert.That(FoeLeap.TryLine(null, from, new GridPosition(5, 0), cell => cell.X == 2, out _), Is.False, "somebody stands there");

            // What is drawn on the floor: three quarters of a metre to each side, and a body's half.
            foreach (var (x, z, caught) in new[] { (5f, 0f, true), (4f, 1f, true), (4f, 1.2f, false), (2f, 0f, true), (2f, -1.2f, false), (5.6f, 0f, true), (5.8f, 0f, false), (-0.5f, 0f, false) })
                Assert.That(FoeLeap.Catches((0f, 0f), (4f, 0f), (x, z)), Is.EqualTo(caught), $"{x}, {z}");
        }

        [Test]
        public void ItMakesRoom_WhereThereIsAny()
        {
            var foe = new GridPosition(0, 0);
            var player = new GridPosition(1, 0);
            Assert.That(FoeLeap.TryBack(null, foe, player, _ => false, out var back), Is.True);
            Assert.That(back.ChebyshevDistanceTo(player), Is.EqualTo(5), "as far as one bound goes");
            Assert.That(FoeLeap.TryBack(null, foe, player, cell => cell.ChebyshevDistanceTo(foe) > 1, out _), Is.False, "in a corner it stays and strikes");
        }

        // ---------------------------------------------------------------- where it walks and what it reaches

        private static IWorldNavigability WallAt(int x, params int[] doors)
        {
            var world = new WorldState();
            world.EnsureInvariants();
            for (int y = -300; y <= 300; y++) // farther than anybody looks for a way round
                if (!doors.Contains(y)) world.Blocked.Add(new GridPosition(x, y));
            return world.NavView;
        }

        [Test]
        public void AWall_StopsTheEye_TheBlade_AndTheFeet()
        {
            var nav = WallAt(5);
            var foe = Fighter(1, 4, 0);
            var player = new GridPosition(6, 0);

            Assert.That(HostilePursuit.InReach(null, foe.Position, player), Is.True, "two steps apart in the open");
            Assert.That(HostilePursuit.InReach(nav, foe.Position, player), Is.False);
            Assert.That(HostilePursuit.Sees(nav, foe.Position, player), Is.False);
            Assert.That(HostilePursuit.Next(nav, foe, player, hunts: true, HostilePursuit.Roams), Is.EqualTo(foe.Position), "there is no way round");
        }

        [Test]
        public void ADoorInTheWall_IsTheWayRound()
        {
            var nav = WallAt(5, 6);
            var foe = Fighter(1, 4, 0);
            var player = new GridPosition(6, 0);
            for (int step = 0; step < 40 && !HostilePursuit.InReach(nav, foe.Position, player); step++)
            {
                var next = HostilePursuit.Next(nav, foe, player, hunts: true, HostilePursuit.Roams);
                Assert.That(next.ChebyshevDistanceTo(foe.Position), Is.EqualTo(1), "one step at a time");
                Assert.That(nav.IsWalkable(next));
                foe.MoveTo(next);
            }
            Assert.That(HostilePursuit.InReach(nav, foe.Position, player));
        }

        [TestCase(2, 0, true)]
        [TestCase(2, 1, true)]
        [TestCase(2, 2, false)] // 2.8 m and a body's width: the player's blade would not reach back
        [TestCase(3, 0, false)]
        public void Reach_IsWhatTheSwordAnswers(int dx, int dy, bool reaches)
            => Assert.That(HostilePursuit.InReach(null, new GridPosition(0, 0), new GridPosition(dx, dy)), Is.EqualTo(reaches));

        [Test]
        public void ADweller_FollowsToTheEndOfItsLeash_AndGoesHomeAgain()
        {
            var foe = Fighter(1, 0, 0);
            var player = new GridPosition(30, 0);
            for (int i = 0; i < 30; i++) foe.MoveTo(HostilePursuit.Next(null, foe, player, hunts: true, HostilePursuit.VaultCells));
            Assert.That(foe.Position, Is.EqualTo(new GridPosition(HostilePursuit.VaultCells, 0)), "it does not leave its ground");
            for (int i = 0; i < 30; i++) foe.MoveTo(HostilePursuit.Next(null, foe, player, hunts: false, HostilePursuit.VaultCells));
            Assert.That(foe.Position, Is.EqualTo(foe.Home));
        }

        [Test]
        public void SomeoneCarriedOffItsGround_ComesBackEvenWhileItHunts()
        {
            var foe = Fighter(1, 0, 0);
            foe.MoveTo(new GridPosition(20, 0));
            Assert.That(HostilePursuit.Next(null, foe, new GridPosition(5, 0), hunts: true, HostilePursuit.LairCells).X, Is.EqualTo(19));
            Assert.That(HostilePursuit.Next(null, foe, new GridPosition(40, 0), hunts: true, HostilePursuit.LairCells).X, Is.EqualTo(20));
        }

        // ---------------------------------------------------------------- one blow

        [Test]
        public void AGuard_TurnsBlowsThatWouldHaveLanded_WithTheSameDice()
        {
            var hits = new CombatHitRollService();
            int open = 0, guarded = 0, blocked = 0;
            for (uint seed = 1; seed <= 400; seed++)
            {
                bool would = hits.Roll(40, 20, new XorShiftRng(seed));
                bool does = hits.Roll(40, 20, 25, new XorShiftRng(seed), out var caught);
                Assert.That(does || caught, Is.EqualTo(would), "a guard only takes away");
                Assert.That(does && caught, Is.False);
                if (would) open++;
                if (does) guarded++;
                if (caught) blocked++;
            }
            Assert.That(open, Is.EqualTo(guarded + blocked));
            Assert.That(blocked, Is.EqualTo(100).Within(35), "a quarter of all blows");
        }

        [Test]
        public void APartOfTheBody_ScalesTheBlow_AndIsWrittenDown()
        {
            var seen = new Dictionary<BodyPart, int>();
            for (uint seed = 1; seed <= 600; seed++)
            {
                var foe = Fighter(2, 1, 0, health: 1000);
                var log = new WorldEventLog();
                var blow = Blows.Resolve(Swing, Fighter(1, 0, 0, accuracy: 100, damage: 20), foe, 0, new XorShiftRng(seed),
                    new GameTime(480), new SiteId(7), log, bodyParts: new BodyPartHierarchy());
                Assert.That(foe.Vitals.Health.Current, Is.EqualTo(1000 - blow.Damage), "one blow, one wound");
                if (!blow.Hit) { Assert.That(blow.Part, Is.Null); continue; }
                Assert.That(blow.Part, Is.Not.Null);
                Assert.That(log.Events.Single().Reason, Does.Contain("part:" + blow.Part));
                seen[blow.Part.Value] = blow.Damage;
            }
            Assert.That(seen.Count, Is.EqualTo(7), "every part can be hit");
            Assert.That(seen[BodyPart.Head], Is.EqualTo(28));
            Assert.That(seen[BodyPart.Feet], Is.EqualTo(14));
        }

        [Test]
        public void WithoutGuardOrBody_TheDiceAreTheOldOnes()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                var log = new WorldEventLog();
                var rng = new XorShiftRng(seed);
                var blow = Blows.Resolve(Swing, Fighter(1, 0, 0), Fighter(2, 1, 0), 5, rng, new GameTime(480), new SiteId(7), log);
                var again = new XorShiftRng(seed);
                bool hit = again.RollPercent() <= 60;
                int damage = hit ? 10 + again.NextInt(6) : 0;
                Assert.That((blow.Hit, blow.Damage), Is.EqualTo((hit, damage)));
                Assert.That(rng.NextInt(1000), Is.EqualTo(again.NextInt(1000)), "not one roll more");
                Assert.That(log.Events.Single().Reason, Does.Not.Contain("part:"));
            }
        }

        // ---------------------------------------------------------------- the Warden

        private const float Step = 0.05f;

        /// <summary>
        /// A duel by the rules of the game, in seconds. A careful player strikes twice while the Warden recovers,
        /// waits for it to draw back, needs a third of a second to see that and as long again to step out of reach.
        /// Every fourth time they are too slow and stand it behind the guard. A reckless one just keeps swinging.
        /// </summary>
        private static (bool Won, float Seconds, int Lost, int Swings, int Hits) Duel(string classId, BestiaryEntry apex, uint seed, bool careful)
        {
            var s = CharacterCreationCatalog.GetClass(classId).PrimaryStats;
            var player = Fighter(1, 0, 0, 30 + s.End / 2, ClassCombatProfileService.DeriveAccuracy(s), ClassCombatProfileService.DeriveDodge(s),
                ClassCombatProfileService.DeriveArmor(s), ClassCombatProfileService.DeriveBaseDamage(s), s, ActorRole.Player);
            var warden = Fighter(2, 1, 0, DelveSiteRules.WardenHealth, apex.Accuracy + 8, apex.Dodge, apex.Armor + 2, apex.BaseDamage * 3 / 2);
            var sword = WorldItemCatalog.CreateWornIronSword(new ItemId(3002UL)); // it lies in the first room
            var rng = new XorShiftRng(seed);
            var log = new WorldEventLog();
            var body = new BodyPartHierarchy();
            var rhythm = new FoeRhythm();
            var time = new GameTime(480);
            var timing = CombatActionTimingProfile.For(CombatActionKind.MeleeSwing);
            float swingSeconds = (float)(timing.WindupSeconds + timing.ActiveSeconds + timing.RecoverySeconds);
            const float reaction = 0.35f, stride = 0.35f;
            int health = player.Vitals.Health.Current, swings = 0, hits = 0, blows = 0, left = 2;
            float now = 0f, ready = 0f, lands = -1f, drawnAt = 0f;
            for (; now < 600f && player.IsAlive && warden.IsAlive; now += Step)
            {
                if (lands >= 0f && now >= lands)
                {
                    lands = -1f;
                    if (Blows.Resolve(Swing, player, warden, 5, rng, time, new SiteId(7), log, sword.AccuracyBonus, sword.DamageBonus, bodyParts: body).Hit) hits++;
                }
                if (now >= ready && lands < 0f && (left > 0 || !careful))
                {
                    left--;
                    swings++;
                    lands = now + (float)timing.WindupSeconds;
                    ready = now + swingSeconds;
                }
                bool slow = blows % 4 == 3;
                bool away = careful && !slow && rhythm.DrawnBack && now >= Math.Max(drawnAt + reaction, ready) + stride;
                switch (rhythm.Tick(Step, inReach: !away, warden: true))
                {
                    case FoeBeat.DrawsBack:
                        drawnAt = now;
                        break;
                    case FoeBeat.Lands:
                        blows++;
                        left = 2;
                        ready = Math.Max(ready, now + (away ? stride + reaction : 0f));
                        if (away) break;
                        var stance = careful && now >= ready ? CombatDefenseIntent.Blocking : CombatDefenseIntent.None;
                        Blows.Resolve(Swing, warden, player, Math.Max(1, warden.BaseDamage / 2), rng, time, new SiteId(7), log,
                            defenderMitigation: d => Math.Max(0, d - RealtimeDamageService.GetDefenseMitigation(stance, player)),
                            defenderGuard: RealtimeDamageService.GetDefenseArmorClass(stance, player), bodyParts: body);
                        break;
                }
            }
            return (player.IsAlive, now, health - player.Vitals.Health.Current, swings, hits);
        }

        // Sword only: spells, companions, a level gained on the way and a meal come on top.
        [Test]
        public void TheWarden_TakesACarefulPlayer_OneToTwoMinutes_AndPunishesARecklessOne()
        {
            foreach (var key in new[] { WorldBestiaryCatalog.WolfKey, WorldBestiaryCatalog.GhostKey, WorldBestiaryCatalog.BanditKey })
                foreach (var classId in CharacterCreationCatalog.Classes.Select(c => c.Id))
                    foreach (bool careful in new[] { true, false })
                    {
                        var duels = Enumerable.Range(1, 100).Select(seed => Duel(classId, WorldBestiaryCatalog.Find(key), (uint)seed * 7919u, careful)).ToList();
                        var won = duels.Where(d => d.Won).ToList();
                        float mean = won.Count == 0 ? 0f : won.Average(d => d.Seconds);
                        string line = $"{(careful ? "careful " : "reckless")} {key,-8} {classId,-9} won {won.Count,3}%  {mean,5:0} s  " +
                            $"lost {duels.Average(d => d.Lost),4:0} health  {duels.Average(d => d.Swings),4:0} swings  {duels.Average(d => d.Hits),4:0} hits";
                        TestContext.WriteLine(line);
                        if (!careful) { Assert.That(won.Count, Is.LessThan(40), line); continue; }
                        Assert.That(mean, Is.InRange(45f, 120f), line);
                        Assert.That(won.Count, Is.GreaterThanOrEqualTo(classId == "warrior" || classId == "wanderer" ? 90 : 25), line);
                    }
        }
    }
}
