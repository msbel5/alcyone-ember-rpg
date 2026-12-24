#if UNITY_EDITOR
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Magic;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Presentation
{
    /// <summary>FRP-18 MAGIC-01..03 through the live adapter. The numbers of every step are written to the report.</summary>
    public sealed class SpellCastTests
    {
        private static int Mana(WorldState world) => Player(world).Vitals.Mana.Current;
        private static int Health(ActorRecord actor) => actor.Vitals.Health.Current;

        private static void SetMana(WorldState world, int mana)
        {
            var player = Player(world);
            player.ApplyVitals(player.Vitals.WithMana(new VitalStat(mana, player.Vitals.Mana.Max)));
        }

        // A fizzle is free, so trying again is what a player does too.
        private static int CastUntilItWorks(DomainSimulationAdapter adapter, WorldState world, int slot, ActorId aimed)
        {
            int fizzles = 0;
            int mana = Mana(world);
            while (!adapter.TryCastSpell(slot, aimed))
            {
                Assert.That(WorldCombatFeedbackFeed.MyBlow, Is.EqualTo(Blow.Fizzled), "nothing else may refuse this cast");
                Assert.That(Mana(world), Is.EqualTo(mana), "a failed cast costs nothing");
                Assert.That(world.PlayerSpellCooldowns.GetRemainingTicks(world.PlayerKnownSpellIds[slot]), Is.Zero);
                Assert.That(++fizzles, Is.LessThan(100));
            }
            return fizzles;
        }

        [Test]
        public void Harm_Healing_AndEveryRefusal_WithTheNumbersBeforeAndAfter()
        {
            var adapter = Begin(out var world, classId: "mage");
            EnterTheDelve(adapter, world);
            var player = Player(world);
            var foe = Dweller(adapter, world);
            var at = Body(adapter, world);
            foe.MoveTo(at.Translate(3, 0));
            int full = Mana(world), whole = Health(foe), events = world.Events.TotalAppended > int.MaxValue ? 0 : (int)world.Events.TotalAppended;

            void Refused(ActorId aimed, string why)
            {
                int mana = Mana(world), life = Health(foe);
                Assert.That(adapter.TryCastSpell(0, aimed), Is.False, why);
                Assert.That((Mana(world), Health(foe)), Is.EqualTo((mana, life)), why);
                TestContext.WriteLine($"{why}: mana {mana}->{Mana(world)}, foe {life}->{Health(foe)}, '{adapter.CombatHud.LastEventLine}'");
            }

            SetMana(world, 11);
            Refused(foe.Id, "too little mana");
            SetMana(world, full);
            Refused(default, "nobody under the crosshair");
            foe.MoveTo(at.Translate(0, 12));
            Refused(foe.Id, "too far");
            foe.MoveTo(at.Translate(3, 0));
            for (int y = -4; y <= 4; y++) world.Blocked.Add(at.Translate(2, y));
            Refused(foe.Id, "behind a wall");
            foe.MoveTo(at.Translate(-3, 0));
            Assert.That(world.Events.TotalAppended, Is.EqualTo(events), "a refusal leaves no trace in the world");

            int fizzles = CastUntilItWorks(adapter, world, 0, foe.Id);
            Assert.That(Mana(world), Is.EqualTo(full - 12));
            Assert.That(Health(foe), Is.EqualTo(whole - 8));
            TestContext.WriteLine($"flame bolt: {fizzles} fizzles, mana {full}->{Mana(world)}, foe {whole}->{Health(foe)}, '{adapter.CombatHud.LastEventLine}'");

            Assert.That(adapter.TryCastSpell(1, default), Is.False, "nothing to mend yet");
            Hurt(player, 10);
            int before = Mana(world);
            CastUntilItWorks(adapter, world, 1, foe.Id);
            Assert.That(Health(player), Is.EqualTo(16), "healing never goes to the enemy in front of the player");
            Assert.That(Mana(world), Is.EqualTo(before - 10));
            TestContext.WriteLine($"mending touch: health 10->{Health(player)}, mana {before}->{Mana(world)}, '{adapter.CombatHud.LastEventLine}'");
        }

        [Test]
        public void ANeighbour_IsSparedOnce_BySpellAsByBlade()
        {
            var adapter = Begin(out var world, classId: "mage");
            var victim = Resident(adapter, world, NpcRole.Merchant);
            Walk(adapter, (0f, 0f));
            victim.MoveTo(Body(adapter, world).Translate(2, 0));
            int health = Health(victim), mana = Mana(world);
            Assert.That(adapter.TryCastSpell(0, victim.Id), Is.False);
            Assert.That((Health(victim), Mana(world), world.PlayerBountyGold), Is.EqualTo((health, mana, 0)));
            CastUntilItWorks(adapter, world, 0, victim.Id);
            Assert.That(world.PlayerBountyGold, Is.GreaterThan(0));
        }

        [Test]
        public void TwoCastsAtOnce_ArePaidAndFeltOnce()
        {
            var adapter = Begin(out var world, classId: "mage");
            EnterTheDelve(adapter, world);
            var foe = Dweller(adapter, world);
            foe.MoveTo(Body(adapter, world).Translate(3, 0));
            int mana = Mana(world), health = Health(foe);
            CastUntilItWorks(adapter, world, 0, foe.Id);
            for (int i = 0; i < 20; i++) Assert.That(adapter.TryCastSpell(0, foe.Id), Is.False, "the key is held while the spell cools down");
            Assert.That((Mana(world), Health(foe)), Is.EqualTo((mana - 12, health - 8)));
            Assert.That(adapter.CombatHud.LastEventLine, Does.Contain("ready again in 6 minutes"));

            adapter.AdvanceTick(adapter.TickIndex + 6);
            CastUntilItWorks(adapter, world, 0, foe.Id);
        }

        [Test]
        public void AWard_IsSaved_TakesTheFirstDamage_AndANightEndsItForGood()
        {
            var adapter = Begin(out var world, classId: "mage");
            world.PlayerKnownSpellIds.Add(WorldSpellCatalog.EmberWardTemplateId);
            CastUntilItWorks(adapter, world, world.PlayerKnownSpellIds.Count - 1, default);
            adapter.AdvanceTick(adapter.TickIndex + 5);

            adapter = Reload(adapter, out world);
            var player = Player(world);
            Assert.That(world.PlayerShieldBuffs.GetRemainingTicks(WorldSpellCatalog.EmberWardTemplateId), Is.EqualTo(25));
            int health = Health(player);
            adapter.TakePlayerDamage(3);
            Assert.That(Health(player), Is.EqualTo(health), "the ward takes what it can");
            adapter.TakePlayerDamage(6);
            Assert.That(Health(player), Is.EqualTo(health - 5), "one more point, and the other five hurt");
            TestContext.WriteLine($"ward 4: blow 3 -> 0, blow 6 -> 5, health {health}->{Health(player)}");

            world.PlayerKnownSpellIds.Add(WorldSpellCatalog.LanternGlowTemplateId);
            CastUntilItWorks(adapter, world, world.PlayerKnownSpellIds.Count - 1, default);
            Assert.That(adapter.SpellWorks(WorldSpellCatalog.LanternGlowTemplateId), Is.True);
            adapter.WaitHours(8);
            Assert.That(adapter.SpellWorks(WorldSpellCatalog.LanternGlowTemplateId), Is.False);
            adapter = Reload(adapter, out world);
            Assert.That(adapter.SpellWorks(WorldSpellCatalog.LanternGlowTemplateId), Is.False, "what ran out does not start again");
        }
    }
}
#endif
