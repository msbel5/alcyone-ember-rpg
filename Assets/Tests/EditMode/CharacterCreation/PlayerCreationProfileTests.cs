#if UNITY_EDITOR
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.CharacterCreation
{
    public sealed class PlayerCreationProfileTests
    {
        private static EmberWorldGenIntent Diplomat(string winter = "b") =>
            new EmberWorldGenIntent("mythic", "intrigue", "tavern", "Cinder Vey", "diplomat", "the_kiln",
                "neutral_good", "court", new[] { "athletics", "deception", "history" },
                new[] { "MIG=15", "AGI=11", "END=13", "MND=6", "INS=16", "PRE=8" }, 77, 82,
                new[] { "a", "b", "c", "a", "a", winter, "b", "b", "a", "b" }, "{}")
            { PortraitPng = new byte[] { 20, 22, 24 } };

        [TearDown]
        public void ResetPortrait() => PlayerPortraitHandoff.Restore(null);

        [Test]
        public void DossierAndLiveSheet_KeepExactlyOneSignAndOneRollBonus_AcrossJsonRestore()
        {
            var world = new WorldFactory().Create(61);
            world.IsShortAdventure = true;
            var adapter = new DomainSimulationAdapter(world);
            var intent = Diplomat();
            adapter.ApplyCharacterCreation(intent);
            var player = world.Actors.FirstByRole(ActorRole.Player);
            Assert.That(player.Stats, Is.EqualTo(new EmberStatBlock(41, 43, 52, 43, 68, 67)));
            Assert.That(player.Stats, Is.EqualTo(PlayerCreationProfile.StartingStats(
                CharacterCreationCatalog.GetClass("diplomat"), CharacterCreationCatalog.GetBirthsign("the_kiln"),
                intent.AttributeRolls)));
            Assert.That(player.Accuracy, Is.EqualTo(ClassCombatProfileService.DeriveAccuracy(player.Stats)));
            player.ApplyVitals(player.Vitals.WithHealth(player.Vitals.Health.Damage(3)));

            var loaded = new WorldFactory().Create(63);
            var restored = new DomainSimulationAdapter(loaded);
            restored.RestoreStateJson(adapter.ExportStateJson());
            var sheet = restored.PlayerSheet;
            Assert.That(loaded.IsShortAdventure, Is.True);
            Assert.That(loaded.Actors.FirstByRole(ActorRole.Player).Stats, Is.EqualTo(player.Stats));
            Assert.That(loaded.Actors.FirstByRole(ActorRole.Player).Vitals.Health.Current, Is.EqualTo(53));
            Assert.That(sheet.Name, Is.EqualTo("Cinder Vey"));
            Assert.That(sheet.ClassName, Is.EqualTo("Diplomat"));
            Assert.That(sheet.End, Is.EqualTo(52));
            Assert.That(sheet.Profile.BirthsignId, Is.EqualTo("the_kiln"));
            Assert.That(sheet.Profile.AlignmentId, Is.EqualTo(intent.AlignmentId));
            Assert.That(sheet.Profile.BackgroundId, Is.EqualTo(intent.BackgroundId));
            Assert.That(sheet.Profile.AttributeRolls, Is.EqualTo(intent.AttributeRolls));
            Assert.That(sheet.Profile.SkillIds, Is.EqualTo(intent.SkillIds));
            Assert.That(sheet.Profile.AnswerChoiceIds, Is.EqualTo(intent.AnswerChoiceIds));
            Assert.That(sheet.Profile.MissingRelation, Is.EqualTo("sibling"));
            Assert.That(sheet.Profile.PersonalHistory, Is.EqualTo(world.PlayerProfile.PersonalHistory));
            Assert.That(sheet.Profile.PortraitPng, Is.EqualTo(intent.PortraitPng));
            Assert.That(EmberWorldGenIntent.PlayerPortraitPng, Is.EqualTo(intent.PortraitPng));
            Assert.That(sheet.Profile.PortraitSeed, Is.EqualTo(intent.PortraitSeed));
        }

        [Test]
        public void SameSeedAndClass_DifferentWinterChoicesChangePersonalTies()
        {
            var world = new WorldFactory().Create(61);
            var adapter = new DomainSimulationAdapter(world);
            adapter.ApplyCharacterCreation(Diplomat("a"));
            var first = world.PlayerProfile;
            adapter.ApplyCharacterCreation(Diplomat("b"));
            Assert.That(world.PlayerProfile.PersonalitySeed, Is.Not.EqualTo(first.PersonalitySeed));
            Assert.That(world.PlayerProfile.PersonalHistory, Is.Not.EqualTo(first.PersonalHistory));
            Assert.That(world.PlayerProfile.MissingRelation, Is.Not.EqualTo(first.MissingRelation));
        }

        [Test]
        public void NoProfile_DoesNotOverwriteLegacyStatsOrInheritPortrait()
        {
            var world = new WorldFactory().Create(61);
            var adapter = new DomainSimulationAdapter(world);
            var stats = world.Actors.FirstByRole(ActorRole.Player).Stats;
            var json = adapter.ExportStateJson();
            adapter.ApplyCharacterCreation(Diplomat());
            adapter.RestoreStateJson(json);
            Assert.That(world.PlayerProfile, Is.Null);
            Assert.That(world.Actors.FirstByRole(ActorRole.Player).Stats, Is.EqualTo(stats));
            Assert.That(EmberWorldGenIntent.PlayerPortraitPng, Is.Null.Or.Empty);
        }
    }
}
#endif
