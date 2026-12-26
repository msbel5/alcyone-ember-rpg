using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using EmberCrpg.Domain.Core;
using EmberCrpg.Presentation.Ember.Audio;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>
    /// FRP-44 VOICE-04: thirty sentences and thirty others, each by another of the game's own voices, through the recogniser of the
    /// game and the readers every written line goes through. A sentence is understood when it means the same as if it had been
    /// written, with the same target, number and "not". These are clean voices of a machine. What a person with a headset gets
    /// has to be tried with a person.
    /// </summary>
    public sealed class VoiceUnderstandingTests : SceneDriver
    {
        private readonly struct Line
        {
            public Line(string said, string target) => (Said, Target) = (said, target);
            public readonly string Said, Target;
        }

        // {0} to {2} are people of the town, by their first names.
        private static readonly Line[] First =
        {
            new Line("Is the watch still taking volunteers?", "watch"), new Line("I want to take the watch tonight.", "watch"), new Line("I do not want to take the watch tonight.", "watch"),
            new Line("I pay for three nights.", "nights"), new Line("I will pay for two nights.", "nights"), new Line("I will not pay for the nights.", "nights"), new Line("Wait until dusk.", "dusk"),
            new Line("Wait for two hours.", "hours"), new Line("Please give me the lantern.", "lantern"), new Line("Light the lantern.", "lantern"), new Line("Put out the lantern.", "lantern"),
            new Line("Open the door.", "door"), new Line("Do not open the door.", "door"), new Line("Close the door.", "door"), new Line("Knock on the door.", "door"), new Line("Where is the temple?", "temple"),
            new Line("How much is a bed for the night?", "bed"), new Line("I would like to buy four loaves of bread.", "bread"), new Line("Sell two candles.", "candles"), new Line("Guard, I saw a wolf on the road.", "guard wolf road"),
            new Line("Did you see the caravan?", "caravan"), new Line("I am looking for {0}.", "{0}"), new Line("Who is {1} the healer?", "{1} healer"), new Line("{2}, come with me.", "{2}"), new Line("What happened to the mason?", "mason"),
            new Line("I never took your bread.", "bread"), new Line("Sleep until morning.", "morning"), new Line("How far is the ossuary?", "ossuary"), new Line("Take five gold for the wounds.", "gold wounds"), new Line("Innkeeper, can you hear me?", "innkeeper"),
        };

        // Nobody has told the recogniser about any of these.
        private static readonly Line[] Others =
        {
            new Line("Tell me about the road to the north.", "road north"), new Line("I want to walk the round tonight.", "round"), new Line("I will stand watch until morning.", "watch"), new Line("I brought the lantern back.", "lantern"),
            new Line("What does one night cost?", "night"), new Line("Did I pay everything?", "everything"), new Line("I will pay for all the nights.", "nights"), new Line("I will never pay you.", "pay"), new Line("Wait for six hours.", "hours"),
            new Line("Wait until midnight.", "midnight"), new Line("Wait one day.", "day"), new Line("Put the lantern away.", "lantern"), new Line("Take the lantern.", "lantern"), new Line("Who has the lantern?", "lantern"),
            new Line("Break down the door.", "door"), new Line("Do not break the window.", "window"), new Line("Look through the window.", "window"), new Line("Open the chest.", "chest"), new Line("Take two apples.", "apples"), new Line("Drop the rope.", "rope"),
            new Line("Sit on the bench.", "bench"), new Line("Where can I find a smith?", "smith"), new Line("My brother is missing.", "brother missing"), new Line("Have you seen any outlaws?", "outlaws"), new Line("I swear it.", "swear"),
            new Line("I would not take that oath.", "oath"), new Line("How many people live here?", "people"), new Line("The goat ran away.", "goat"), new Line("Give me your hand.", "hand"), new Line("I need ten gold.", "gold"),
        };

        private static readonly string[] Numbers = { "zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };

        private static string Meaning(string text)
        {
            var watch = WatchSpeech.Read(text, out int nights);
            WaitWords.TryRead(text, new GameTime(12 * 60), out int minutes, out _);
            DeedWords.TryParse(text, out var deed);
            return $"{watch} {nights} | {minutes} min | {deed.Verb} {deed.Thing} {deed.Quantity} | {StorySpeech.Read(text, reader: true, offered: false)}";
        }

        /// <summary>What would cost money, time, a promise or a crime if it were done.</summary>
        private static bool IsRisky(string text)
            => WatchSpeech.Read(text, out _) == WatchWish.Pay || WaitWords.TryRead(text, new GameTime(12 * 60), out _, out _) || StorySpeech.Read(text, true, true) == StoryWish.Swear
                || DeedWords.TryParse(text, out var deed) && deed.Verb is Deed.Take or Deed.Force or Deed.Break or Deed.Pick;

        private static bool Refuses(string text) => Regex.IsMatch(text, @"\b(?:not|never|no)\b|n'?t\b", RegexOptions.IgnoreCase);

        private static string Amounts(string text) => string.Join(",", Regex.Matches(text.ToLowerInvariant(), @"\d+|[a-z]+").Cast<Match>().Select(word => char.IsDigit(word.Value[0]) ? int.Parse(word.Value) : System.Array.IndexOf(Numbers, word.Value)).Where(number => number >= 0));

        private static bool Names(string heard, string targets) => targets.Split(' ').All(word => Regex.IsMatch(heard, @"\b" + Regex.Escape(word) + @"(?:s|es)?\b", RegexOptions.IgnoreCase));

        [UnityTest]
        public IEnumerator ThirtySentences_MeanTheSameSpokenAsWritten([Values(false, true)] bool others, [Values(0f, 0.0275f)] float noise)
        {
            if (!SpeechRecognizer.Available || !PiperSpeechSynth.Available) Assert.Ignore("nothing here speaks or understands speech");
            yield return NewAdventure();
            string hint = Game.LikelyWords();
            var people = World.NpcSeeds.Where(seed => seed.Home.Value == Game.CurrentSettlementKey).Select(seed => seed.Name.Split(' ')[0]).Distinct().Take(3).ToArray();
            int right = 0, target = 0, amount = 0, not = 0, names = 0, risky = 0;
            var milliseconds = new List<float>();
            var missed = new List<string>();
            var lines = others ? Others : First;
            for (int i = 0; i < lines.Length; i++)
            {
                string said = string.Format(lines[i].Said, people[0], people[1], people[2]), wanted = string.Format(lines[i].Target, people[0], people[1], people[2]);
                float[] sound = null;
                yield return SpokenSamples.Make(said, (i * 131 + (others ? 57 : 7)) % PiperSpeechSynth.NumSpeakers, noise, made => sound = made);
                float since = Time.realtimeSinceStartup;
                var work = SpeechRecognizer.Transcribe(sound, hint, CancellationToken.None);
                while (!work.IsCompleted) yield return null;
                milliseconds.Add((Time.realtimeSinceStartup - since) * 1000f);
                string heard = work.Result;
                bool sameTarget = Names(heard, wanted), sameAmount = Amounts(heard) == Amounts(said), sameNot = Refuses(heard) == Refuses(said), same = Meaning(heard) == Meaning(said);
                if (sameTarget) target++;
                if (sameAmount) amount++;
                if (sameNot) not++;
                if (lines[i].Said.Contains("{") && sameTarget) names++;
                if (IsRisky(heard) && !(same && sameTarget && sameAmount && sameNot)) risky++;
                if (same && sameTarget && sameAmount && sameNot) right++;
                else missed.Add($"“{said}” was heard as “{heard}”");
            }
            milliseconds.Sort();
            float p95 = milliseconds[(int)Mathf.Ceil(milliseconds.Count * 0.95f) - 1];
            Note($"{(others ? "thirty others" : "first thirty")}, {(noise == 0f ? "quiet" : "noisy")}, {SpeechRecognizer.Model}: {right}/30 understood; target {target}, number {amount}, not {not}, names {names}/{lines.Count(line => line.Said.Contains("{"))}; "
                + $"{risky} that would do harm if nobody read them first; {milliseconds[15]:0} ms in the middle, {p95:0} ms p95. {string.Join("; ", missed)}");
            if (noise == 0f) Assert.That(right, Is.GreaterThanOrEqualTo(27), string.Join("\n", missed));
            Assert.That(p95, Is.LessThan(2000f));
            Assert.That(World.SpokenAloud, Is.Zero);
        }
    }
}
