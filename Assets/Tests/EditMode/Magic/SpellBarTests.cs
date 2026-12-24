using System.Collections.Generic;
using EmberCrpg.Simulation.Magic;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Magic
{
    public sealed class SpellBarTests
    {
        [Test]
        public void TryAssign_SwapsPlaces_AndRefusesUnknownSpellsAndSlots()
        {
            var known = new List<string> { "a", "b", "c", "d", "e", "f" };

            Assert.That(SpellBar.TryAssign(known, "f", 1), Is.True);
            Assert.That(known, Is.EqualTo(new[] { "a", "f", "c", "d", "e", "b" }));

            Assert.That(SpellBar.TryAssign(known, "never_learned", 0), Is.False);
            Assert.That(SpellBar.TryAssign(known, "a", SpellBar.Slots), Is.False, "place 6 is not on the bar");
            Assert.That(SpellBar.TryAssign(new List<string> { "a" }, "a", 3), Is.False, "no spell to swap with");
            Assert.That(known, Is.EqualTo(new[] { "a", "f", "c", "d", "e", "b" }));
        }
    }
}
