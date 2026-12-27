#if UNITY_EDITOR
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.AiDm
{
    /// <summary>What the owner typed on 26 December 2026 and nobody understood: to travel, to rest, to be healed, and what to do next.</summary>
    public sealed class PlainWishesTests
    {
        [SetUp]
        public void NoPageIsAskedFor() => ScreenRequestSignal.Consume();

        [TestCase("i travel back to town", "town", true)]
        [TestCase("I travel", "", true)]
        [TestCase("Let's go home.", "home", false)]
        [TestCase("I want to return to Tharouvastead", "tharouvastead", false)]
        [TestCase("I set out for the ruin", "ruin", true)]
        [TestCase("we leave this place", "place", false)]
        [TestCase("I go to the bench", "bench", false)]
        public void Travelling_IsRead(string said, string where, bool surely)
        {
            Assert.That(TravelWords.TryRead(said, out string place, out bool sure), Is.True);
            Assert.That((place, sure), Is.EqualTo((where, surely)));
        }

        [TestCase("Will you travel with me?")]
        [TestCase("I do not travel")]
        [TestCase("I travel with you")]
        [TestCase("the caravan travels to town")]
        public void OtherTalkOfTravelling_IsNoWish(string said) => Assert.That(TravelWords.TryRead(said, out _, out _), Is.False);

        [TestCase("i rest", true)]
        [TestCase("I want to sleep until dawn.", true)]
        [TestCase("let's make camp here", true)]
        [TestCase("I take a nap", true)]
        [TestCase("I go to sleep", true)]
        [TestCase("I rest on the bench", false)]
        [TestCase("I sleep in the bed", false)]
        [TestCase("Can I rest?", false)]
        [TestCase("the rest of the gold", false)]
        public void Resting_IsRead(string said, bool rest) => Assert.That(WaitWords.IsRest(said), Is.EqualTo(rest));

        [TestCase("i heal my self", true)]
        [TestCase("i tend my wounds", true)]
        [TestCase("I heal myself", true)]
        [TestCase("I patch my wounds up", true)]
        [TestCase("I bandage my wounds", true)]
        [TestCase("I heal your wounds", false)]
        public void Healing_IsRead(string said, bool oneself)
            => Assert.That((PlayerActionRules.Parse(said), PlayerActionRules.TreatSelf(said)), Is.EqualTo((PlayerAttempt.FirstAid, oneself)));

        [Test]
        public void TheDm_OpensTheMapAndThePageToRest_AndSaysWhatComesNext()
        {
            var adapter = Begin(out var world);
            ulong home = adapter.CurrentSettlementKey, delve = world.MainQuest.FinalDelveId;
            Assert.That(adapter.ConsultFate("i travel back to town"), Is.EqualTo($"You are in {NameOf(world, home)} already."));
            Assert.That(ScreenRequestSignal.Consume(), Is.Null);
            adapter.ConsultFate("I travel to the tomb");
            Assert.That((ScreenRequestSignal.Consume(), adapter.TakeMapPoint()), Is.EqualTo(("worldmap", delve)));

            Travel(adapter, world, delve);
            Assert.That(adapter.ConsultFate("i travel back to town"), Does.Contain(NameOf(world, home)));
            Assert.That((ScreenRequestSignal.Consume(), adapter.TakeMapPoint(), adapter.TakeMapPoint()), Is.EqualTo(("worldmap", home, 0UL)));
            adapter.ConsultFate("i rest");
            Assert.That(ScreenRequestSignal.Consume(), Is.EqualTo("rest"));

            var hurt = Player(world);
            hurt.ApplyVitals(hurt.Vitals.WithHealth(new VitalStat(hurt.Vitals.Health.Max / 2, hurt.Vitals.Health.Max)));
            Assert.That(adapter.ConsultFate("i tend my wounds"), Does.Contain("medicine"));
            string next = adapter.ReadQuestGuidance().Line;
            Assert.That(adapter.ConsultFate("what should I do now?"), Does.StartWith(next.TrimEnd('.')));
            Assert.That(adapter.ConsultFate("what about my quest?"), Does.StartWith(next.TrimEnd('.')));
            Assert.That(adapter.ReadTable().Questions, Does.Contain("What should I do now?").And.Not.Contain("How can I get past the watch?").And.Not.Contain("Can I recruit a companion?"), "nobody is down here");
        }

        [Test]
        public void ThePageToRest_SaysTheDayAndTheHour_AndWhatANightIsGoodFor()
        {
            var adapter = Begin(out var world);
            var hurt = Player(world);
            hurt.ApplyVitals(hurt.Vitals.WithHealth(new VitalStat(5, hurt.Vitals.Health.Max)));
            long before = world.Time.TotalMinutes;
            var page = adapter.ReadWaiting();
            Assert.That((page.Now, page.Place, page.Refusal, page.MostHours), Is.EqualTo((world.Time, NameOf(world, adapter.CurrentSettlementKey), (string)null, 24)));
            Assert.That(page.Sleep, Does.StartWith("Health 5 → "));
            Assert.That(page.SleepMinutes, Is.EqualTo(adapter.RestHoursUntilDawn() * 60));
            Assert.That(world.Time.TotalMinutes, Is.EqualTo(before), "reading it lets no time pass");
        }

        /// <summary>"What is this oak you speak of?", right after the sage had spoken of an oath.</summary>
        [Test]
        public void AWordThatIsNearlyRight_IsAskedBack()
        {
            var topics = new[] { new AskAboutTopic("swear", "What does the oath ask of me?", "-"), new AskAboutTopic("watch", "the watch", "-"), new AskAboutTopic("lore", "old lore", "-") };
            Assert.That(NpcLocalVoice.Meant(topics, "what is this oak you speak of")?.Id, Is.EqualTo("swear"));
            Assert.That(NpcLocalVoice.Meant(topics, "tell me of the wacth")?.Id, Is.EqualTo("watch"));
            foreach (string other in new[] { "what should I do now", "where can I buy bread", "do you like the weather" }) Assert.That(NpcLocalVoice.Meant(topics, other), Is.Null, other);
        }

        [TestCase("I should remember the last thing you said and perhaps plan a response or action based on that.")]
        [TestCase("Right now, I'm just waiting for you to ask something.")]
        [TestCase("I apologize, but there are no details I am able to recall.")]
        [TestCase("That lies outside of my current context.")]
        [TestCase("How can I assist you today?")]
        public void TheVoiceOfTheMachine_IsNobodys(string line) => Assert.That(SpokenLineGuard.Holds(line, "You are Skyathai, a scholar.", "what should i do now"), Is.False);

        [TestCase("I read the old letters by candle light.")]
        [TestCase("The roads are bad this winter.")]
        public void AndAPersonsOwn_IsKept(string line) => Assert.That(SpokenLineGuard.Holds(line, "You are Skyathai, a scholar.", "what do you do"), Is.True);
    }
}
#endif
