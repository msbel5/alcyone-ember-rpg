using EmberCrpg.Simulation.Quest;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>FRP-29 TALK-03: what a typed sentence to the sage means, before any rule acts on it.</summary>
    public sealed class StorySpeechTests
    {
        [TestCase("Tell me about oath.", StoryWish.AskOath)]
        [TestCase("TELL ME ABOUT THE OATH!!!", StoryWish.AskOath)]
        [TestCase("tell me about oath", StoryWish.AskOath)]
        [TestCase("What is the oath?", StoryWish.AskOath)]
        [TestCase("What do I have to do for the oath?", StoryWish.AskOath)]
        [TestCase("What will I owe?", StoryWish.AskPrice)] // FRP-33E: a short question gets the short answer first
        [TestCase("what does it cost", StoryWish.AskPrice)]
        [TestCase("How long is the night watch?", StoryWish.AskPrice)]
        [TestCase("How many nights is the oath?", StoryWish.AskPrice)]
        [TestCase("Where do I say the oath?", StoryWish.AskPlace)]
        [TestCase("Should I swear?", StoryWish.AskOath)]
        [TestCase("Why would I not swear?", StoryWish.AskOath)]
        [TestCase("If I swear, I owe three nights.", StoryWish.AskOath)]
        [TestCase("I was told to swear", StoryWish.AskOath)]
        [TestCase("I was told to swear.", StoryWish.AskOath)]
        [TestCase("oath", StoryWish.AskOath)]
        [TestCase("Teach me the oath.", StoryWish.LearnOath)]
        [TestCase("teach me the OATH", StoryWish.LearnOath)]
        [TestCase("How do I swear it?", StoryWish.LearnOath)]
        [TestCase("how do i swear", StoryWish.LearnOath)]
        [TestCase("Can I swear the oath now?", StoryWish.LearnOath)]
        [TestCase("I want to swear.", StoryWish.LearnOath)]
        [TestCase("I will take the oath.", StoryWish.LearnOath)]
        [TestCase("I will take the night watch. Teach me the oath.", StoryWish.LearnOath)]
        [TestCase("I swear it.", StoryWish.LearnOath)] // no price has been named yet
        [TestCase("I don't want to swear.", StoryWish.Refuse)]
        [TestCase("I don’t want to swear", StoryWish.Refuse)]
        [TestCase("i will NOT swear any oath", StoryWish.Refuse)]
        [TestCase("Back", StoryWish.None)]
        [TestCase("Yes.", StoryWish.None)]
        [TestCase("I accept.", StoryWish.None)]
        [TestCase("Good day to you.", StoryWish.None)]
        [TestCase("I am here for my night watch.", StoryWish.Watch)]
        [TestCase("Will you read this copper inscription?", StoryWish.Copper)]
        [TestCase("Who went missing with the last caravan?", StoryWish.Caravan)]
        [TestCase("Where are the missing?", StoryWish.Caravan)]
        [TestCase("My sister is missing.", StoryWish.Caravan)]
        [TestCase("What happened to the caravan?", StoryWish.Caravan)]
        [TestCase("What does the copper say?", StoryWish.Copper)]
        [TestCase("Do you sell copper pans?", StoryWish.None)]
        [TestCase("I am missing a ring.", StoryWish.None)]
        [TestCase("When does the next trade caravan come?", StoryWish.None)]
        [TestCase("Have you seen the missing ring?", StoryWish.None)]
        [TestCase("", StoryWish.None)]
        [TestCase(null, StoryWish.None)]
        public void BeforeThePriceIsNamed(string words, StoryWish wish)
            => Assert.That(StorySpeech.Read(words, reader: true, offered: false), Is.EqualTo(wish));

        [TestCase("I swear it.", StoryWish.Swear)]
        [TestCase("I accept the oath.", StoryWish.Swear)]
        [TestCase("I swear it. One night of watch for every life that comes back.", StoryWish.Swear)]
        [TestCase("I accept the trade.", StoryWish.None)]
        [TestCase("I confirm the names are wrong.", StoryWish.None)]
        [TestCase("I swear the guard stole my coin.", StoryWish.AskOath)]
        [TestCase("I give you my word about the price.", StoryWish.None)]
        [TestCase("I accept the oath, but only for one night.", StoryWish.AskOath)]
        [TestCase("I SWEAR!", StoryWish.Swear)]
        [TestCase("Yes, I swear to keep the night watch", StoryWish.Swear)]
        [TestCase("Confirm oath", StoryWish.Swear)]
        [TestCase("I confirm", StoryWish.Swear)]
        [TestCase("yes", StoryWish.Swear)]
        [TestCase("I give you my word.", StoryWish.Swear)]
        [TestCase("I swear I saw a wolf", StoryWish.AskOath)]
        [TestCase("I was told to swear", StoryWish.AskOath)]
        [TestCase("Do I swear it?", StoryWish.AskOath)]
        [TestCase("yes?", StoryWish.None)]
        [TestCase("No.", StoryWish.Refuse)]
        [TestCase("Back", StoryWish.Refuse)]
        [TestCase("I don't want to swear.", StoryWish.Refuse)]
        [TestCase("I swear not to", StoryWish.Refuse)]
        [TestCase("What will I owe?", StoryWish.AskPrice)]
        [TestCase("Where is that door?", StoryWish.AskPlace)]
        [TestCase("Teach me the oath.", StoryWish.LearnOath)]
        [TestCase("Do you like stew?", StoryWish.None)]
        public void WhileThePriceIsOnTheTable(string words, StoryWish wish)
            => Assert.That(StorySpeech.Read(words, reader: true, offered: true), Is.EqualTo(wish));

        [Test]
        public void APrice_IsTheOathsOnlyWithTheOneWhoTeachesIt()
            => Assert.That(StorySpeech.Read("What does it cost?", reader: false, offered: false), Is.EqualTo(StoryWish.None));
    }
}
