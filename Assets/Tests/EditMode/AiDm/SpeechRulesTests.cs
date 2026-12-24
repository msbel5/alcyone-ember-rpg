using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Simulation.AiDm;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.AiDm
{
    /// <summary>FRP-24 AUDIO-01 and AUDIO-02: who speaks with which voice, and what of an answer is read out.</summary>
    public sealed class SpeechRulesTests
    {
        [Test]
        public void EverySentence_IsReadOnce_WhileTheAnswerGrows()
        {
            const string whole = "Well... I saw him 3.5 miles out. He said \"Go!\" and left. Ask the smith";
            var answer = new SpokenAnswer();
            var read = new List<string>();
            for (int length = 1; length <= whole.Length; length++)
                for (int frame = 0; frame < 3; frame++)
                {
                    read.AddRange(answer.Next(whole.Substring(0, length), false, out bool cut));
                    Assert.That(cut, Is.False);
                }
            Assert.That(read, Is.EqualTo(new[] { "Well...", "I saw him 3.5 miles out.", "He said \"Go!\"", "and left." }), "the last one is not finished yet");
            for (int frame = 0; frame < 3; frame++) read.AddRange(answer.Next(whole, true, out _));
            Assert.That(read.Skip(4), Is.EqualTo(new[] { "Ask the smith" }));
        }

        [Test]
        public void AnAnswerThatWasCleanedUp_IsNotReadTwice_AndAnotherAnswerCutsTheOldOne()
        {
            var answer = new SpokenAnswer();
            Assert.That(answer.Next("The mill burned. Nobody slept. The mil", false, out _), Is.EqualTo(new[] { "The mill burned.", "Nobody slept." }));
            Assert.That(answer.Next("The mill burned. Nobody slept.", true, out bool cut), Is.Empty, "the half word was taken away");
            Assert.That(cut, Is.False);
            Assert.That(answer.Next("The mill burned. Nobody slept.\nYou smell the smoke.", true, out cut), Is.EqualTo(new[] { "You smell the smoke." }), "the narrator adds a line");
            Assert.That(cut, Is.False);
            Assert.That(answer.Next("I do not know.", true, out cut), Is.EqualTo(new[] { "I do not know." }));
            Assert.That(cut, Is.True, "what was read before does not count any more");

            answer.Begin();
            Assert.That(answer.Next("I do not know.", true, out cut), Is.EqualTo(new[] { "I do not know." }), "asked again, said again");
            Assert.That(cut, Is.False);
        }

        [TestCase("...")]
        [TestCase("  * * *  ")]
        [TestCase("")]
        [TestCase(null)]
        public void WhatNobodyCanSay_IsNotRead(string text)
        {
            Assert.That(new SpokenAnswer().Next(text, true, out bool cut), Is.Empty);
            Assert.That(cut, Is.False);
        }

        [Test]
        public void EveryVoiceOfThePack_IsAMansOrAWomans_OrLeftOut()
        {
            var men = VoiceCast.Of(false, VoiceCast.PackVoices);
            var women = VoiceCast.Of(true, VoiceCast.PackVoices);
            Assert.That(men.Count, Is.GreaterThan(300));
            Assert.That(women.Count, Is.GreaterThan(300));
            Assert.That(men.Intersect(women), Is.Empty);
            Assert.That(men.Concat(women), Has.All.InRange(0, VoiceCast.PackVoices - 1));
            Assert.That(VoiceCast.Of(null, VoiceCast.PackVoices), Is.EqualTo(Enumerable.Range(0, VoiceCast.PackVoices)));
            Assert.That(VoiceCast.Of(true, 5), Is.EqualTo(Enumerable.Range(0, 5)), "another pack was not measured");
        }

        [Test]
        public void ThePeopleOfOneTown_AllSoundDifferent_AndAlwaysTheSame()
        {
            foreach (bool woman in new[] { false, true })
            {
                var cast = VoiceCast.Of(woman, VoiceCast.PackVoices);
                (int Voice, int Pitch) Heard(uint world, ulong person)
                {
                    var signature = NpcVoiceSignatureService.SignatureFor(NpcVoiceSignatureService.VoiceKeyFor(world, person), cast.Count);
                    return (cast[signature.VoiceIndex], signature.PitchOffset);
                }
                foreach (uint world in new[] { 0u, 7u, 42u, uint.MaxValue })
                {
                    var town = Enumerable.Range(10001, 40).Select(id => Heard(world, (ulong)id)).ToList();
                    Assert.That(town.Select(p => p.Voice).Distinct().Count(), Is.EqualTo(40), "forty neighbours, forty voices, world " + world);
                    Assert.That(Enumerable.Range(10001, 40).Select(id => Heard(world, (ulong)id)), Is.EqualTo(town));
                }
                Assert.That(Heard(7, 10001), Is.Not.EqualTo(Heard(8, 10001)), "the same number in another world is somebody else");
            }
        }
    }
}
