#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Bestiary;
using EmberCrpg.Simulation.Combat;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>
    /// END-02: the last fight of the large world by the rules of the game, in its own room, with feet that need time. Three characters
    /// as they are after three delves: three levels, one of the swords from the chests, nothing bought.
    /// </summary>
    public sealed class WardenDuelTests
    {
        private const float Step = 0.05f, Pace = 4.5f, Reaction = 0.35f;
        private static float _clock = 100f; // one for all fights, as in the game

        internal sealed class Duel
        {
            public string Kind;
            public bool Won;
            public float Seconds, Warned = float.MaxValue;
            public int Lost, Of, Warnings, Leaps, Struck, Swings, Hits, Spells;
        }

        /// <summary>Before the last seal, with the copper read. The key is in the pack.</summary>
        internal static DomainSimulationAdapter AtTheLastSeal(out WorldState world, out DelveGround ground, uint seed = EmberStoryTests.OwnersWorld, string classId = "warrior")
        {
            var adapter = EmberStoryTests.Large(out world, seed, classId);
            while (world.MainQuest.Act == 1) world.MainQuest.TryFindInscription((ulong)(1000 + world.MainQuest.InscriptionsFound), out _);
            adapter.ProofConsultSage();
            ground = EnterTheDelve(adapter, world);
            Assert.That(adapter.TryPickUpDelveKey(out var line), Is.True, line);
            return adapter;
        }

        private static void ThreeDelvesLater(DomainSimulationAdapter adapter, WorldState world, string classId)
        {
            int[] grows = classId == "mage" ? new[] { 0, 1, 1, 3, 0, 0 } : classId == "rogue" ? new[] { 2, 2, 1, 0, 0, 0 } : new[] { 3, 1, 1, 0, 0, 0 };
            for (int level = 0; level < 3; level++)
            {
                world.PlayerXp = PlayerLevelUpService.XpForNextLevel(world.PlayerLevel);
                Assert.That(((ILevelUpCommandSink)adapter).ApplyLevelUp(new LevelUpSelection(grows[0], grows[1], grows[2], grows[3], grows[4], grows[5], string.Empty)).Success, Is.True);
            }
            var sword = WorldItemCatalog.CreateWornIronSword(world.MintItem());
            Assert.That(world.PlayerInventory.TryAdd(sword), Is.True);
            world.PlayerEquipment.Equip(EquipmentSlot.Weapon, sword.Id);
        }

        /// <summary>One who sees a blow coming needs a third of a second for that, and then walks as fast as everybody walks. Every
        /// fourth time they are too slow and stand it behind the guard.</summary>
        internal static Duel Fight(DomainSimulationAdapter adapter, WorldState world, DelveGround ground, bool careful, bool casts, float most = 300f)
        {
            var player = Player(world);
            var middle = adapter.BillboardOriginCell();
            var warden = world.Actors.Get(Residents.BodyOf(DelveDwellers.At(adapter.CurrentSettlementKey, DelveDwellers.WardenSlot)));
            var timing = CombatActionTimingProfile.For(CombatActionKind.MeleeSwing);
            float swing = (float)(timing.WindupSeconds + timing.ActiveSeconds + timing.RecoverySeconds);
            var door = ground.Passages.First(passage => passage.Sealed);
            var (x, z) = ground.ToTown((door.X, door.Z));
            var duel = new Duel { Kind = WorldBestiaryCatalog.ApexKeyFor(RuntimeDungeonArchetype.For(unchecked((int)ground.Seed)).Name), Of = player.Vitals.Health.Max };
            float now = _clock, ready = 0f, lands = -1f, seenAt = 0f, home = player.Vitals.Health.Current;
            int windups = WorldCombatFeedbackFeed.WindupStamp, blows = WorldCombatFeedbackFeed.FoeBlowStamp;
            int crouches = WorldCombatFeedbackFeed.CrouchStamp;
            bool slow = false, away = false, aside = false;
            int slot = Enumerable.Range(0, world.PlayerKnownSpellIds.Count).FirstOrDefault(i => world.PlayerKnownSpellIds[i].Contains("flame") || world.PlayerKnownSpellIds[i].Contains("bolt"));
            float began = now, castAt = 0f;
            for (; now - began < most && player.IsAlive && warden.IsAlive; now += Step)
            {
                adapter.StandAt(x, z);
                adapter.TickHostileAi(now);
                adapter.TickWorldEncounter(now);
                float fx = warden.Position.X - middle.X, fz = warden.Position.Y - middle.Y, gx = x - fx, gz = z - fz, gap = (float)Math.Sqrt(gx * gx + gz * gz);
                if (WorldCombatFeedbackFeed.WindupStamp != windups)
                {
                    windups = WorldCombatFeedbackFeed.WindupStamp;
                    seenAt = now;
                    duel.Warnings++;
                    slow = duel.Warnings % 4 == 0;
                    away = careful && !slow;
                    aside = WorldCombatFeedbackFeed.CrouchStamp != crouches;
                    crouches = WorldCombatFeedbackFeed.CrouchStamp;
                    if (aside) duel.Leaps++;
                }
                if (WorldCombatFeedbackFeed.FoeBlowStamp != blows)
                {
                    blows = WorldCombatFeedbackFeed.FoeBlowStamp;
                    duel.Warned = Math.Min(duel.Warned, now - seenAt);
                    if (WorldCombatFeedbackFeed.FoeBlow == Blow.Hit) duel.Struck++;
                    away = false;
                }
                bool threatened = WorldCombatFeedbackFeed.WindupId == warden.Id.Value;
                adapter.PlayerGuards = careful && threatened && slow && now > seenAt + Reaction && lands < 0f;
                if (lands >= 0f && now >= lands)
                {
                    lands = -1f;
                    duel.Swings++;
                    if (gap < 2.6f && adapter.StrikeAimed(warden.Id, 10)) duel.Hits++;
                    continue;
                }
                float wx = 0f, wz = 0f;
                if (threatened && away && now > seenAt + Reaction) (wx, wz) = aside ? Aside(world, middle, x, z) : Out(world, middle, x, z, gx, gz, gap);
                else if (!threatened && casts && now >= castAt && gap > 2.2f && Sight.Clear(world.NavView, middle.Translate((int)Math.Round(x), (int)Math.Round(z)), warden.Position) && adapter.TryCastSpell(slot, warden.Id)) { castAt = now + 1.8f; duel.Spells++; }
                else if (gap > 1.9f && !(threatened && careful)) (wx, wz) = Toward(world, middle, x, z, warden.Position);
                else if (now >= ready && lands < 0f && gap <= 2.4f && !(threatened && careful && now > seenAt + Reaction))
                {
                    lands = now + (float)timing.WindupSeconds;
                    ready = now + swing;
                }
                float far = (float)Math.Sqrt(wx * wx + wz * wz);
                if (far > 0.001f && Free(world, middle, x + wx / far * Pace * Step, z + wz / far * Pace * Step)) (x, z) = (x + wx / far * Pace * Step, z + wz / far * Pace * Step);
            }
            _clock = now;
            duel.Won = player.IsAlive && !warden.IsAlive;
            duel.Seconds = now - began;
            duel.Lost = (int)home - player.Vitals.Health.Current;
            adapter.PlayerGuards = false;
            return duel;
        }

        private static bool Free(WorldState world, GridPosition middle, float x, float z)
            => ((IWorldNavigability)world).IsWalkable(middle.Translate((int)Math.Round(x), (int)Math.Round(z)));

        // Straight back, or where a wall is behind, past it.
        private static (float, float) Out(WorldState world, GridPosition middle, float x, float z, float gx, float gz, float gap)
        {
            if (gap > 3.2f || gap < 0.01f) return (0f, 0f);
            foreach (float turn in new[] { 0f, 45f, -45f, 80f, -80f })
            {
                double a = turn * Math.PI / 180.0;
                float wx = (float)(gx * Math.Cos(a) - gz * Math.Sin(a)), wz = (float)(gx * Math.Sin(a) + gz * Math.Cos(a));
                if (Free(world, middle, x + wx / gap * 0.9f, z + wz / gap * 0.9f)) return (wx, wz);
            }
            return (0f, 0f);
        }

        // Across the line on the ground, to the side that has room, until the spot where it comes down is far enough away.
        private static (float, float) Aside(WorldState world, GridPosition middle, float x, float z)
        {
            var (_, from, to, _) = WorldCombatFeedbackFeed.Crouch;
            if (!FoeLeap.Catches(from, to, (x, z))) return (0f, 0f);
            float lx = to.X - from.X, lz = to.Z - from.Z, length = Math.Max(0.01f, (float)Math.Sqrt(lx * lx + lz * lz));
            float side = (x - from.X) * -lz + (z - from.Z) * lx >= 0f ? 1f : -1f;
            foreach (float way in new[] { side, -side })
                if (Free(world, middle, x - lz / length * way, z + lx / length * way) && Free(world, middle, x - lz / length * way * 2f, z + lx / length * way * 2f)) return (-lz * way, lx * way);
            return Free(world, middle, x + lx / length, z + lz / length) ? (lx, lz) : (0f, 0f); // else straight on, out of its reach
        }

        private static (float, float) Toward(WorldState world, GridPosition middle, float x, float z, GridPosition goal)
        {
            var next = MovementService.RouteToward(middle.Translate((int)Math.Round(x), (int)Math.Round(z)), goal, world.NavView, 1).Position;
            return (next.X - middle.X - x, next.Y - middle.Y - z);
        }

        [Test]
        public void ThreeCharacters_FiveFightsInThreeWorlds([Values("warrior", "rogue", "mage")] string classId)
        {
            var careful = new List<Duel>();
            var reckless = new List<Duel>();
            foreach (uint seed in new[] { EmberStoryTests.OwnersWorld, 7u, 99u })
            {
                var adapter = AtTheLastSeal(out var world, out var ground, seed, classId);
                ThreeDelvesLater(adapter, world, classId);
                Assert.That(adapter.TryOpenDelveDoor(), Is.True);
                for (int again = 0; again < 10; again++)
                {
                    adapter.AdvanceTick(adapter.TickIndex + 1); // other dice
                    var duel = Fight(adapter, world, ground, careful: again % 2 == 0, casts: classId == "mage");
                    (again % 2 == 0 ? careful : reckless).Add(duel);
                    TestContext.WriteLine($"{seed} {duel.Kind} {(again % 2 == 0 ? "careful" : "reckless")}: {(duel.Won ? "won" : "lost")} after {duel.Seconds:0} s, {duel.Lost} of {duel.Of} health, {duel.Warnings} warnings and {duel.Leaps} of them leaps, the shortest {duel.Warned:0.00} s, struck {duel.Struck} times, {duel.Hits} of {duel.Swings} blows, {duel.Spells} spells");
                    PutEverythingBack(adapter, world);
                }
            }
            string Sum(List<Duel> duels) => $"won {duels.Count(duel => duel.Won)} of {duels.Count}, {duels.Average(duel => duel.Seconds):0} s ({duels.Min(duel => duel.Seconds):0} to {duels.Max(duel => duel.Seconds):0}), "
                + $"{duels.Average(duel => 100.0 * duel.Lost / duel.Of):0} of 100 health, {duels.Average(duel => duel.Leaps):0.0} leaps";
            TestContext.WriteLine($"{classId} careful: {Sum(careful)}");
            TestContext.WriteLine($"{classId} reckless: {Sum(reckless)}");
            Assert.That(careful.Average(duel => duel.Seconds), Is.InRange(45f, 120f));
            Assert.That(careful.Count(duel => duel.Won), Is.GreaterThanOrEqualTo(8), "with the sword alone, unhealed and without a friend");
            Assert.That(reckless.Count(duel => duel.Won), Is.LessThanOrEqualTo(5), "nobody just swings away at it");
            Assert.That(careful.Average(duel => duel.Leaps), Is.GreaterThan(2f), "the second half is another fight");
            Assert.That(careful.Concat(reckless).Min(duel => duel.Warned), Is.GreaterThan(1.09f), "nothing comes without its warning");
        }

        // The same room as before the fight: nobody is hurt, everybody stands where they stood, and the story is not over.
        private static void PutEverythingBack(DomainSimulationAdapter adapter, WorldState world)
        {
            var player = Player(world);
            var warden = world.Actors.Get(Residents.BodyOf(DelveDwellers.At(adapter.CurrentSettlementKey, DelveDwellers.WardenSlot)));
            player.ApplyVitals(new ActorVitals(player.Vitals.Health.Refill(), player.Vitals.Fatigue.Refill(), player.Vitals.Mana.Refill()));
            Hurt(warden, warden.Vitals.Health.Max);
            warden.MoveTo(warden.Home);
            world.MainQuest.Act = 3;
            adapter.StandAt(400f, 400f);
            for (int i = 0; i < 80; i++) adapter.TickWorldEncounter(_clock += 0.25f); // it loses sight of them
        }
    }
}
#endif
