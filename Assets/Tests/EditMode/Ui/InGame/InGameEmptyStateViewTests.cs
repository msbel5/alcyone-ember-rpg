#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using EmberCrpg.Presentation.Ember.UI.InGame.Screens;
using EmberCrpg.Simulation.Magic;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace EmberCrpg.Tests.EditMode.UI.InGame
{
    public sealed class InGameEmptyStateViewTests
    {
        [Test]
        public void SpellbookView_WithNoLiveSpells_RendersEmptyState()
        {
            var root = new VisualElement();

            Assert.DoesNotThrow(() => new SpellbookView(root, null));
            Assert.That(ContainsLabel(root, "You know no spells yet."), Is.True);
        }

        [Test]
        public void SpellbookView_ShowsEverySchoolThePlayerKnows()
        {
            var root = new VisualElement();
            new SpellbookView(root, null, new List<string>
            {
                WorldSpellCatalog.FlameBoltTemplateId, WorldSpellCatalog.MendingTouchTemplateId,
            });

            Assert.That(ContainsLabel(root, "Destruction"), Is.True);
            Assert.That(ContainsLabel(root, "Restoration"), Is.True);
        }

        [Test]
        public void ColonyView_WithNoLiveColonists_RendersEmptyState()
        {
            var root = new VisualElement();

            Assert.DoesNotThrow(() => new ColonyView(root, null));
            Assert.That(ContainsLabel(root, "Nobody lives here."), Is.True);
        }

        private static bool ContainsLabel(VisualElement root, string text)
        {
            if (root == null) return false;
            foreach (var label in root.Query<Label>().ToList())
            {
                if (string.Equals(label.text, text, StringComparison.Ordinal))
                    return true;
            }
            return false;
        }
    }
}
#endif
