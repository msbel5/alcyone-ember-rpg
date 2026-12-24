using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Magic;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Magic;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Magic
{
    /// <summary>FRP-18: the rules a spell meets in the walked world, where the player's record stays in town.</summary>
    public sealed class LiveSpellRulesTests
    {
        private static readonly GridPosition Parked = new GridPosition(500, 500);
        private static readonly GridPosition Body = new GridPosition(10, 10);

        private static ActorRecord Someone(ulong id, GridPosition at, int health = 20) => new ActorRecord(
            new ActorId(id), "Someone " + id, ActorRole.Talker, new EmberStatBlock(40, 40, 40, 40, 40, 40),
            new ActorVitals(new VitalStat(health, 20), new VitalStat(20, 20), new VitalStat(40, 40)), at,
            accuracy: 10, dodge: 5, armor: 0, baseDamage: 2);

        private static SpellTargetValidationError Aim(SpellDefinition spell, ActorRecord target, IWorldNavigability nav = null, ActorRecord caster = null)
            => new SpellTargetValidator().Validate(spell, caster ?? Someone(1, Parked), target, Body, nav).Error;

        [Test]
        public void Reach_IsMeasuredInMetres_FromTheLiveBody_AndNotThroughAWall()
        {
            var bolt = WorldSpellCatalog.CreateFlameBolt();
            Assert.That(Aim(bolt, Someone(2, Body.Translate(5, 5))), Is.EqualTo(SpellTargetValidationError.None), "seven metres aslant are within eight");
            Assert.That(Aim(bolt, Someone(2, Body.Translate(0, 10))), Is.EqualTo(SpellTargetValidationError.TargetOutOfRange));
            Assert.That(Aim(bolt, Someone(2, Parked.Translate(1, 0))), Is.EqualTo(SpellTargetValidationError.TargetOutOfRange), "beside the parked record is far from the body");
            Assert.That(Aim(bolt, null), Is.EqualTo(SpellTargetValidationError.InvalidTarget));
            Assert.That(Aim(bolt, Someone(2, Body.Translate(1, 0), health: 0)), Is.EqualTo(SpellTargetValidationError.InvalidTarget));

            var wall = new WorldState();
            for (int y = -30; y <= 30; y++) wall.Blocked.Add(Body.Translate(3, y));
            Assert.That(Aim(bolt, Someone(2, Body.Translate(6, 0)), wall), Is.EqualTo(SpellTargetValidationError.NoClearView));
            Assert.That(Aim(bolt, Someone(2, Body.Translate(-6, 0)), wall), Is.EqualTo(SpellTargetValidationError.None));
        }

        [Test]
        public void ATouch_ReachesAFriendBesideTheCaster_OrTheCaster()
        {
            var mend = WorldSpellCatalog.CreateMendingTouch();
            var caster = Someone(1, Parked);
            Assert.That(Aim(mend, caster, null, caster), Is.EqualTo(SpellTargetValidationError.None));
            Assert.That(Aim(mend, Someone(2, Body.Translate(1, 1))), Is.EqualTo(SpellTargetValidationError.None));
            Assert.That(Aim(mend, Someone(2, Body.Translate(3, 0))), Is.EqualTo(SpellTargetValidationError.TargetNotAdjacent));
            Assert.That(Aim(WorldSpellCatalog.CreateFlameBolt(), caster, null, caster), Is.EqualTo(SpellTargetValidationError.InvalidTarget), "nobody burns themselves");
        }

        [Test]
        public void WhatLasts_IsKeptInOneBag_RunsOutByTheTick_AndStartsAnewInsteadOfAddingUp()
        {
            var bag = new ShieldBuffState();
            var service = new ShieldBuffService();
            Assert.That(service.Record(WorldSpellCatalog.CreateFlameBolt(), bag), Is.Zero);
            Assert.That(service.Record(WorldSpellCatalog.CreateLanternGlow(), bag), Is.EqualTo(60));
            Assert.That(service.Record(WorldSpellCatalog.CreateWindStep(), bag), Is.EqualTo(30));
            Assert.That(service.Record(WorldSpellCatalog.CreateEmberWard(), bag), Is.EqualTo(30));

            Assert.That(service.AbsorbDamage(bag, 3).RemainingDamage, Is.Zero);
            var overflow = service.AbsorbDamage(bag, 6);
            Assert.That((overflow.AbsorbedDamage, overflow.RemainingDamage), Is.EqualTo((1, 5)), "the ward takes what it has left, the rest hurts");
            Assert.That(bag.IsActive(WorldSpellCatalog.LanternGlowTemplateId), Is.True, "light does not wear off on a blow");

            service.AdvanceTicks(bag, 29);
            Assert.That(bag.GetRemainingTicks(WorldSpellCatalog.WindStepTemplateId), Is.EqualTo(1));
            service.Record(WorldSpellCatalog.CreateWindStep(), bag);
            Assert.That(bag.GetRemainingTicks(WorldSpellCatalog.WindStepTemplateId), Is.EqualTo(30));
            service.AdvanceTicks(bag, 480);
            Assert.That(WorldSpellCatalog.All.Any(spell => bag.IsActive(spell.TemplateId)), Is.False, "a night's rest ends everything");
        }

        [Test]
        public void TheBar_ShowsWhatTheCastWillCheck()
        {
            var world = new WorldFactory().Create(roomSeed: 7);
            var player = world.Actors.FirstByRole(ActorRole.Player);
            string id = WorldSpellCatalog.FlameBoltTemplateId;
            Assert.That(SpellBar.Status(world, id).CanCast, Is.True);

            world.PlayerSpellCooldowns.SetRemainingTicks(id, 4);
            Assert.That(SpellBar.Status(world, id).ReadyIn, Is.EqualTo(4));
            Assert.That(SpellBar.Status(world, id).CanCast, Is.False);
            world.PlayerSpellCooldowns.SetRemainingTicks(id, 0);

            player.ApplyVitals(player.Vitals.WithMana(new VitalStat(11, player.Vitals.Mana.Max)));
            Assert.That(SpellBar.Status(world, id).Affordable, Is.False);
            Assert.That(SpellBar.Status(world, "no_such_spell").CanCast, Is.False);

            var harming = WorldSpellCatalog.All.Where(SpellBar.Harms).Select(spell => spell.TemplateId).ToList();
            Assert.That(harming, Is.EquivalentTo(new List<string>
                { WorldSpellCatalog.FlameBoltTemplateId, WorldSpellCatalog.FrostLanceTemplateId, WorldSpellCatalog.SparkArcTemplateId }));
        }
    }
}
