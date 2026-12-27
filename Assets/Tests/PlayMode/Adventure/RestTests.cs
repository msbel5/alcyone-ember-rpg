using System.Collections;
using EmberCrpg.Domain.Actors;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>One page for waiting and for sleeping: with its keys, from the HUD and by a word to the Dungeon Master.</summary>
    public sealed class RestTests : SceneDriver
    {
        [UnityTest]
        public IEnumerator WaitingAndSleeping_OnOnePage()
        {
            yield return NewAdventure();
            int hour = World.Time.Hour, day = World.Time.DayOfYear;
            yield return Tap(Keys.tKey);
            yield return Until(() => Shows("Wait or rest"), "the page");
            Assert.That(Shows($"Day {day} of year 1, {hour:00}:"), Is.True, Everything);
            Assert.That(Shows("WAIT 1 HOUR"), Is.True, Everything);
            for (int i = 0; i < 3; i++) yield return Tap(Keys.rightArrowKey);
            yield return Frames(3);
            Assert.That(Shows("WAIT 4 HOURS"), Is.True, Everything);
            Assert.That(Shows($"Until {hour + 4:00}:"), Is.True, Everything);
            PlayerRoutes.Picture("rest-1-page");
            long before = World.Time.TotalMinutes;
            yield return Tap(Keys.tKey);
            yield return Until(() => Free, "its own key to close it");
            Assert.That(World.Time.TotalMinutes - before, Is.LessThan(3), "nobody has waited yet");

            // Four hours awake.
            yield return Tap(Keys.tKey);
            yield return Until(() => Shows("WAIT 1 HOUR"), "the page again");
            for (int i = 0; i < 3; i++) yield return Tap(Keys.rightArrowKey);
            before = World.Time.TotalMinutes;
            yield return Tap(Keys.enterKey);
            yield return Until(() => Shows("You wait - hour"), "the hours to pass");
            PlayerRoutes.Picture("rest-2-hours");
            yield return Until(() => Free, "the wait to end");
            Assert.That(World.Time.TotalMinutes - before, Is.InRange(240, 244));

            // Until dusk by one click, and the night in one's own time: the other key, twice.
            Assert.That(Shows(" · REST"), Is.True, "beside the clock stands the key");
            yield return Tap(Keys.tKey);
            yield return Until(() => Shows("UNTIL DUSK"), "the page once more");
            yield return Click("UNTIL DUSK");
            yield return Frames(3);
            Assert.That(Shows("Until 18:00 on day"), Is.True, Everything);
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the page to close");
            Hero.ApplyVitals(Hero.Vitals.WithHealth(new VitalStat(5, Hero.Vitals.Health.Max)));
            yield return Tap(Keys.hKey);
            yield return Until(() => Shows("Health 5 → "), "what a night is good for");
            yield return Tap(Keys.hKey);
            yield return Until(() => Free && World.Time.DayOfYear > day, "the morning", 3000);
            Assert.That(World.Time.Hour, Is.EqualTo(6));
            Assert.That(Hero.Vitals.Health.Current, Is.GreaterThan(5));

            // And in words. The owner wrote "i rest", and the Dungeon Master asked back what they wanted to achieve.
            yield return Tap(Keys.rKey);
            yield return Until(() => Shows("AT THE TABLE"), "the table");
            var field = Page().Q<TextField>();
            field.value = "i rest";
            yield return Click("SEND");
            yield return Until(() => Shows("SLEEP UNTIL DAWN"), "the page after the word");
            yield return Tap(Keys.escapeKey);
            yield return Until(() => Free, "the page to close");
        }
    }
}
