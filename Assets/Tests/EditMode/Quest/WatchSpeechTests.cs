using EmberCrpg.Domain.Core;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>FRP-40: what a sentence about the watch, the lantern or waiting means, before anybody asks whether it is possible.</summary>
    public sealed class WatchSpeechTests
    {
        [TestCase("pay for 3 night watch", WatchWish.Pay, 3)]
        [TestCase("Pay for two nights of watch.", WatchWish.Pay, 2)]
        [TestCase("I want to pay my debt", WatchWish.Pay, 0)]
        [TestCase("I pay for all of the nights", WatchWish.Pay, 0)]
        [TestCase("Here is 30 gold for a night of watch", WatchWish.Pay, 1)]
        [TestCase("how do I pay my debt?", WatchWish.AskPrice, -1)]
        [TestCase("How much is a night of watch", WatchWish.AskPrice, -1)]
        [TestCase("I will not pay", WatchWish.RefuseToPay, -1)]
        [TestCase("I won't pay for the watch!", WatchWish.RefuseToPay, -1)]
        [TestCase("Did I pay?", WatchWish.AskPaid, -1)]
        [TestCase("Is my debt paid?", WatchWish.AskPaid, -1)]
        [TestCase("How do I keep my night watch?", WatchWish.AskHow, -1)]
        [TestCase("Who has the watch tonight?", WatchWish.AskHow, -1)]
        [TestCase("I am here for my night watch", WatchWish.Here, -1)]
        [TestCase("I'm ready for the watch.", WatchWish.Here, -1)]
        [TestCase("I walk the round", WatchWish.Walk, -1)]
        [TestCase("I will stand the watch until dawn", WatchWish.Stand, -1)]
        [TestCase("My round is done", WatchWish.Back, -1)]
        [TestCase("I give the watch back", WatchWish.Back, -1)]
        [TestCase("Give me the lantern", WatchWish.AskLantern, -1)]
        [TestCase("May I have my lantern?", WatchWish.AskLantern, -1)]
        [TestCase("Where is the lantern?", WatchWish.WhereLantern, -1)]
        [TestCase("I take the lantern", WatchWish.TakeLantern, -1)]
        [TestCase("I light the lantern", WatchWish.Light, -1)]
        [TestCase("light the lantern", WatchWish.Light, -1)]
        [TestCase("lighting the lantern", WatchWish.Light, -1)]
        [TestCase("Turn the lantern on", WatchWish.Light, -1)]
        [TestCase("I put the lantern out", WatchWish.PutOut, -1)]
        [TestCase("turn off the lantern", WatchWish.PutOut, -1)]
        [TestCase("I put the lantern away", WatchWish.PutAway, -1)]
        [TestCase("I put the lantern down", WatchWish.None, -1)] // a deed like any other
        [TestCase("Should I light the lantern?", WatchWish.Lantern, -1)]
        [TestCase("I will not light the lantern", WatchWish.Lantern, -1)]
        [TestCase("the lantern", WatchWish.Lantern, -1)]
        [TestCase("Do you sell a lantern?", WatchWish.None, -1)]
        [TestCase("I saw a broken lantern by the north gate.", WatchWish.None, -1)]
        [TestCase("What do you know about a lantern?", WatchWish.None, -1)]
        [TestCase("I use the lantern", WatchWish.Lantern, -1)]
        [TestCase("How can I get past the watch?", WatchWish.None, -1)]
        [TestCase("I bluff the watch", WatchWish.None, -1)]
        [TestCase("How do I pay my fine?", WatchWish.None, -1)]
        [TestCase("I will take the night watch. Teach me the oath.", WatchWish.None, -1)]
        [TestCase("What is the time?", WatchWish.None, -1)]
        [TestCase("It is a cold night", WatchWish.None, -1)]
        [TestCase("I pay 5 gold for the bread", WatchWish.None, -1)]
        [TestCase("", WatchWish.None, -1)]
        public void ASentence_MeansOneThing(string words, WatchWish wish, int nights)
        {
            Assert.That((WatchSpeech.Read(words, out int named), named), Is.EqualTo((wish, nights)));
        }

        [TestCase("Wait three days", 4320, "three days")]
        [TestCase("I wait three days", 4320, "three days")]
        [TestCase("I'll wait for 3 days.", 4320, "three days")]
        [TestCase("wait until dusk", 220, "until dusk")]
        [TestCase("I will wait till the watch begins", 220, "until dusk")]
        [TestCase("wait until dawn", 940, "until dawn")]
        [TestCase("Let us wait until 16:30", 130, "until 16:30")]
        [TestCase("wait until 4 pm", 100, "until 16:00")]
        [TestCase("wait until noon", 1300, "until noon")]
        [TestCase("wait until tomorrow", 940, "until tomorrow morning")]
        [TestCase("wait", 60, "an hour")]
        [TestCase("wait here for a while", 60, "an hour")]
        [TestCase("wait an hour", 60, "an hour")]
        [TestCase("I wait 90 minutes", 90, "90 minutes")]
        [TestCase("wait two weeks", 20160, "two weeks")]
        public void AWait_IsSoManyMinutes(string words, int minutes, string said)
        {
            Assert.That(WaitWords.TryRead(words, new GameTime(3 * 1440 + 14 * 60 + 20), out int read, out string back), Is.True);
            Assert.That((read, back), Is.EqualTo((minutes, said)));
        }

        [TestCase("Do not wait")]
        [TestCase("I won't wait three days")]
        [TestCase("Can I wait until dusk?")]
        [TestCase("Wait for me")]
        [TestCase("Wait, who are you")]
        [TestCase("wait until 25:00")]
        [TestCase("wait zero days")]
        [TestCase("I was told to wait three days")]
        [TestCase("three days")]
        public void AnythingElse_IsNoWait(string words) => Assert.That(WaitWords.TryRead(words, new GameTime(500), out _, out _), Is.False);
    }
}
