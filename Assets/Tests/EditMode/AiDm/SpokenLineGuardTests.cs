using EmberCrpg.Simulation.AiDm;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.AiDm
{
    /// <summary>FRP-29 C, TALK-04. The first six lines and most of the good ones were really spoken by the local model.</summary>
    public sealed class SpokenLineGuardTests
    {
        private const string Told = "You are Skodior Draere, a sage in a grim town. It is 14:05. You already know this traveller, Cinder Vey. The old tunnels lie one day south.";

        [TestCase("In the grim town where we met, Cinder Vey swore to protect those in need.")]
        [TestCase("The oath Cinder Vey swore was to protect the weak and vulnerable.")]
        [TestCase("It was a simple promise, but one that became a guiding principle for her in her travels.")]
        [TestCase("I am bound to the town and its people, sworn to protect it and its inhabitants.")]
        [TestCase("Greetings, traveler! I am Skodior Draere. Welcome to Grimtown.")]
        [TestCase("They are said to be in danger, following a prophecy that foretells their fate.")]
        [TestCase("You have already defeated the Warden.")]
        [TestCase("I will teach you all I know.")]
        [TestCase("Here are 40 gold for your trouble.")]
        [TestCase("Walk three days north, then rest.")]
        [TestCase("Old Harlan ran it once, and then Mordric took it.")]
        [TestCase("Traveller: I will take it.")]
        [TestCase("")]
        [TestCase(null)]
        public void WhatNobodyToldThem_IsNotSaid(string line) => Assert.That(SpokenLineGuard.Holds(line, Told, "What do you know?"), Is.False);

        [TestCase("Good day to you as well, stranger.")]
        [TestCase("Greetings, traveler. May your journey be as uneventful as it is peaceful.")]
        [TestCase("Good day, Cinder. How are you?")]
        [TestCase("As a sage, my allegiance is to the people of this grim town and to the knowledge I seek to preserve.")]
        [TestCase("Some evenings I still hear it, one day south of here.")]
        [TestCase("Hurry it and it shows, my father used to say.")]
        public void AVoiceOfTheirOwn_IsHeard(string line) => Assert.That(SpokenLineGuard.Holds(line, Told, "What do you know?"), Is.True);

        [Test]
        public void ANameThePlayerBroughtUp_MayBeRepeated_ANumberMayNot()
        {
            Assert.That(SpokenLineGuard.Holds("I never met a Harlan here.", Told, "Do you know Harlan?"), Is.True);
            Assert.That(SpokenLineGuard.Holds("Then it is 999, as you say.", Told, "Is it 999?"), Is.False);
        }
    }
}
