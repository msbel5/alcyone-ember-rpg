using System.Linq;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.AiDm;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.AiDm
{
    /// <summary>FRP-33E: everyday questions have an answer of one's own, the same at every meeting.</summary>
    public sealed class LikingsTests
    {
        private static NpcSeedRecord Person(ulong id, NpcRole role) => new NpcSeedRecord(new NpcId(id), new SettlementId(1), new FactionId(1), "Nera", 40, role);

        [Test]
        public void ThreeTrades_AnswerForThemselves_TwiceTheSame()
        {
            string[] questions = { "Do you like stew?", "What do you eat?", "Do you read books?", "Is there a mill?", "What do you do in the evenings?" };
            foreach (var role in new[] { NpcRole.Sage, NpcRole.Blacksmith, NpcRole.Innkeeper })
                foreach (string question in questions)
                {
                    string first = Likings.About(Person(12, role), question);
                    Assert.That(first, Is.Not.Null.And.Not.Contains("I do not know"), question);
                    Assert.That(Likings.About(Person(12, role), question), Is.EqualTo(first));
                    Assert.That(SpokenLineGuard.Binds(first), Is.False, "small talk promises nothing");
                }
            Assert.That(Likings.About(Person(12, NpcRole.Sage), "Do you read?"), Is.Not.EqualTo(Likings.About(Person(12, NpcRole.Blacksmith), "Do you read?")));
            Assert.That(Enumerable.Range(1, 40).Select(id => Likings.About(Person((ulong)id, NpcRole.Farmer), "What do you eat?")).Distinct().Count(), Is.GreaterThan(6), "not everybody likes the same");
        }

        [TestCase("Who went missing with the last caravan?")]
        [TestCase("What will I owe?")]
        [TestCase("Where is the temple?")]
        public void WhatIsNoSmallTalk_IsLeftToOthers(string question) => Assert.That(Likings.About(Person(12, NpcRole.Sage), question), Is.Null);

        [TestCase("I keep the fire. I keep the fire. Good day.", "I keep the fire. Good day.")]
        [TestCase("Well met! well met. How are you?", "Well met! How are you?")]
        [TestCase("One. Two. Three.", "One. Two. Three.")]
        [TestCase("", "")]
        [TestCase(null, "")]
        public void ARepeatedSentence_IsSaidOnce(string line, string expected) => Assert.That(SpokenLineGuard.WithoutEcho(line), Is.EqualTo(expected));

        [TestCase("It is quiet here. The tranquility is a stark contrast to", "It is quiet here.")]
        [TestCase("“Go home.” That is what he", "“Go home.”")]
        [TestCase("I keep the fire", "I keep the fire")]
        [TestCase("It weighs 3.5 stone and", "It weighs 3.5 stone and")]
        [TestCase("One. Two!", "One. Two!")]
        [TestCase(null, "")]
        public void ASentenceThatWasCutShort_IsLeftOut(string line, string expected) => Assert.That(SpokenLineGuard.Finished(line), Is.EqualTo(expected));
    }
}
