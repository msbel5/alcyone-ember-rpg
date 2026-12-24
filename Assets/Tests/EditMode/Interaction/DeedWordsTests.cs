using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Interaction;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Interaction
{
    /// <summary>FRP-33 ACT3-02, the reading half: what a sentence says is done, and what is only talk. Whether the deed then
    /// really happens is asked in <see cref="DeedSentencesTests"/>.</summary>
    public sealed class DeedWordsTests
    {
        [TestCase("I knock twice on the inn door", Deed.Knock, FixtureKind.Door)]
        [TestCase("I force open the locked door", Deed.Force, FixtureKind.Door)]
        [TestCase("I peer through the shutters", Deed.Look, FixtureKind.Window)]
        [TestCase("I open the window", Deed.Open, FixtureKind.Window)]
        [TestCase("I smash the window with a stone", Deed.Break, FixtureKind.Window)]
        [TestCase("I unlock the chest with my key", Deed.Unlock, FixtureKind.Chest)]
        [TestCase("I search the chest", Deed.Open, FixtureKind.Chest)]
        [TestCase("I take one loaf", Deed.Take, FixtureKind.None)]
        [TestCase("I pocket the merchant's salt", Deed.Take, FixtureKind.None)]
        [TestCase("I drop a candle", Deed.Drop, FixtureKind.None)]
        [TestCase("I put my rope in the chest", Deed.Put, FixtureKind.Chest)]
        [TestCase("I sit on the bench", Deed.Sit, FixtureKind.Seat)]
        [TestCase("I sleep in my own bed", Deed.Sleep, FixtureKind.Bed)]
        [TestCase("I drink from the well", Deed.Drink, FixtureKind.Well)]
        [TestCase("I pick the lock of the door", Deed.Pick, FixtureKind.Door)]
        [TestCase("I ask to come in", Deed.AskIn, FixtureKind.Door)]
        [TestCase("I take a seat on the bench", Deed.Sit, FixtureKind.Seat)]
        [TestCase("I pick up the candle", Deed.Take, FixtureKind.None)]
        public void APlainStatement_IsOneDeed(string words, Deed verb, FixtureKind thing)
        {
            Assert.That(DeedWords.TryParse(words, out var wish), Is.True);
            Assert.That((wish.Verb, wish.Thing), Is.EqualTo((verb, thing)));
            Assert.That(PlayerActionRules.Parse(words), Is.EqualTo(PlayerAttempt.None), "one sentence has one reader");
        }

        [TestCase("Can I open the door?")]
        [TestCase("Should I force the door")]
        [TestCase("I do not open the chest")]
        [TestCase("I never steal bread")]
        [TestCase("If I break the window, will they hear it")]
        [TestCase("She told me to open the door")]
        [TestCase("“I open the door” is what he said")]
        [TestCase("I heard her knock on the door")]
        [TestCase("I would take the bread")]
        [TestCase("I knocked on the door yesterday")]
        [TestCase("I force a smile")]
        [TestCase("I break my word")]
        [TestCase("I close my eyes")]
        [TestCase("I knock him down")]
        [TestCase("I put my trust in Mira")]
        [TestCase("I sit and think")]
        [TestCase("I sleep well")]
        [TestCase("I drink the ale")]
        [TestCase("I open the letter")]
        [TestCase("I look at the sky")]
        [TestCase("The door is locked")]
        [TestCase("Mira opens the window")]
        [TestCase("I accept the trade")]
        [TestCase("I confirm the names are wrong")]
        [TestCase("Do you sell copper pans?")]
        [TestCase("I am missing a ring")]
        [TestCase("")]
        [TestCase(null)]
        public void Talk_IsNoDeed(string words)
            => Assert.That(DeedWords.TryParse(words, out _), Is.False);

        [TestCase("I take one loaf", 1)]
        [TestCase("I take three candles", 3)]
        [TestCase("I take 12 candles", 12)]
        [TestCase("I take all the bread", 0)]
        [TestCase("I grab a couple of torches", 2)]
        public void Numbers_AreRead(string words, int quantity)
        {
            Assert.That(DeedWords.TryParse(words, out var wish), Is.True);
            Assert.That(wish.Quantity, Is.EqualTo(quantity));
        }

        [Test]
        public void TwoDeedsInOneSentence_AreNotDone()
        {
            Assert.That(DeedWords.IsCompound("I knock, then force the door", out var first), Is.True);
            Assert.That(first.Verb, Is.EqualTo(Deed.Knock));
            Assert.That(DeedWords.IsCompound("I lie down in the bed and sleep in the bed", out _), Is.False, "the same twice is one");
            Assert.That(DeedWords.IsCompound("I force open the locked door", out _), Is.False);
        }
    }
}
