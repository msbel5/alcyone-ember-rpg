using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Magic;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Simulation.Magic;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    /// <summary>Known spells by school. Pick one, read it, cast it or put it on a quick bar slot.</summary>
    public sealed class SpellbookView
    {
        private readonly VisualElement _overlay;
        private readonly VisualElement _content;
        private readonly IReadOnlyList<string> _known;
        private readonly Action<int> _cast;
        private readonly Action<string, int> _assign;
        private readonly Func<IReadOnlyList<SpellStatus>> _status;
        private readonly Func<SpellDefinition, int> _chance;
        private SpellDefinition _selected;

        /// <param name="known">The live known-spell list. Its first places are the quick bar.</param>
        /// <param name="cast">Casts the spell at that place in the list.</param>
        /// <param name="assign">Puts a spell on a quick bar slot.</param>
        /// <param name="status">What cools down and what still works, the same the quick bar shows.</param>
        /// <param name="chance">How many casts in a hundred succeed.</param>
        public SpellbookView(VisualElement stageCanvas, Action onClose, IReadOnlyList<string> known = null,
            Action<int> cast = null, Action<string, int> assign = null,
            Func<IReadOnlyList<SpellStatus>> status = null, Func<SpellDefinition, int> chance = null)
        {
            _known = known ?? Array.Empty<string>();
            _cast = cast;
            _assign = assign;
            _status = status;
            _chance = chance;
            _overlay = IgModal.Build("Spellbook", false, () => { Close(); onClose?.Invoke(); }, out _content);
            _content.style.flexDirection = FlexDirection.Row;
            _content.style.backgroundColor = VoidWarm;
            stageCanvas.Add(_overlay);

            _selected = Spells().FirstOrDefault();
            if (_selected == null)
                _content.Add(EmptyState("Spellbook", "You know no spells yet.", "A new level can teach you one."));
            else
                Rebuild();
        }

        public void Close() { _overlay?.RemoveFromHierarchy(); }

        private IEnumerable<SpellDefinition> Spells()
            => _known.Select(EmberCrpg.Simulation.Magic.WorldSpellCatalog.Find).Where(spell => spell != null);

        private void Select(SpellDefinition spell)
        {
            _selected = spell;
            Rebuild();
        }

        private void Rebuild()
        {
            _content.Clear();
            _content.Add(BuildSchoolPane());
            _content.Add(BuildSpellListPane());
            _content.Add(BuildSpellDetailPane());
        }

        private VisualElement BuildSchoolPane()
        {
            var pane = new VisualElement();
            pane.style.width = 190;
            pane.style.borderRightWidth = 1;
            pane.style.borderRightColor = PA(0.10f);
            pane.style.paddingTop = 16;
            pane.style.paddingBottom = 16;
            pane.style.paddingLeft = 12;
            pane.style.paddingRight = 12;
            pane.style.flexShrink = 0;

            var label = Text("SCHOOL", Sans, 12, PA(0.60f), FontStyle.Bold);
            label.style.letterSpacing = 1.8f;
            label.style.marginBottom = 6;
            pane.Add(label);

            foreach (var group in Spells().GroupBy(spell => spell.School).OrderBy(g => g.Key.ToString(), StringComparer.Ordinal))
            {
                var first = group.First();
                string school = group.Key.ToString();
                bool active = group.Key.Equals(_selected.School);
                var row = new Button(() => Select(first));
                ResetButton(row);
                row.style.flexDirection = FlexDirection.Row;
                row.style.alignItems = Align.Center;
                row.style.height = 40;
                row.style.marginBottom = 6;
                row.style.paddingLeft = 12;
                row.style.paddingRight = 12;
                row.style.backgroundColor = active ? Alpha(School(school), 0.10f) : Dark(0.5f);
                Border(row, active ? School(school) : PA(0.10f), 1);
                Radius(row, 9);
                row.Add(Text(school, Sans, 13, active ? Parch : PA(0.65f), FontStyle.Bold));
                var count = Text(group.Count().ToString(), Sans, 12, active ? School(school) : PA(0.55f));
                count.style.marginLeft = StyleKeyword.Auto;
                row.Add(count);
                pane.Add(row);
            }
            return pane;
        }

        private VisualElement BuildSpellListPane()
        {
            string school = _selected.School.ToString();
            var pane = new ScrollView();
            pane.style.flexGrow = 1;
            pane.style.paddingTop = 16;
            pane.style.paddingBottom = 16;
            pane.style.paddingLeft = 20;
            pane.style.paddingRight = 20;

            foreach (var spell in Spells().Where(s => s.School.Equals(_selected.School)))
            {
                var picked = spell;
                bool active = spell.TemplateId == _selected.TemplateId;
                var card = new Button(() => Select(picked));
                ResetButton(card);
                card.style.flexDirection = FlexDirection.Row;
                card.style.alignItems = Align.Center;
                card.style.marginBottom = 8;
                card.style.paddingTop = 14;
                card.style.paddingBottom = 14;
                card.style.paddingLeft = 16;
                card.style.paddingRight = 16;
                card.style.backgroundColor = active ? Alpha(School(school), 0.08f) : Dark(0.65f);
                Border(card, active ? School(school) : PA(0.12f), active ? 2 : 1);
                Radius(card, 10);

                var words = new VisualElement();
                words.style.flexGrow = 1;
                words.style.alignItems = Align.FlexStart;
                words.Add(Text(spell.DisplayName, Sans, 15, active ? Parch : ParchDim, FontStyle.Bold));
                var sub = Text(SpellText.Effect(spell) + " · " + SpellText.Range(spell), Sans, 12, PA(0.65f));
                sub.style.marginTop = 2;
                words.Add(sub);
                card.Add(words);
                card.Add(Text(spell.ManaCost + " MP", Sans, 13, Mana, FontStyle.Bold));
                pane.Add(card);
            }
            return pane;
        }

        private VisualElement BuildSpellDetailPane()
        {
            string school = _selected.School.ToString();
            var pane = new ScrollView();
            pane.style.width = 290;
            pane.style.borderLeftWidth = 1;
            pane.style.borderLeftColor = PA(0.10f);
            pane.style.paddingTop = 18;
            pane.style.paddingBottom = 18;
            pane.style.paddingLeft = 16;
            pane.style.paddingRight = 16;
            pane.style.flexShrink = 0;

            pane.Add(Text(_selected.DisplayName, Serif, 18, Parch));
            var schoolLabel = Text(school.ToUpperInvariant(), Sans, 12, School(school));
            schoolLabel.style.marginTop = 4;
            schoolLabel.style.marginBottom = 14;
            pane.Add(schoolLabel);

            pane.Add(BuildDetail("Effect", SpellText.Effect(_selected)));
            pane.Add(BuildDetail("Target", SpellText.Target(_selected)));
            pane.Add(BuildDetail("Lasts", SpellText.Duration(_selected)));
            pane.Add(BuildDetail("Cost", _selected.ManaCost + " mana"));

            int place = _known.ToList().IndexOf(_selected.TemplateId);
            var all = _status?.Invoke();
            var status = all != null && place < all.Count ? all[place] : new SpellStatus(_selected, 0, 0, true);
            if (_chance != null) pane.Add(BuildDetail("Works", _chance(_selected) + " times in 100. A failure costs no mana."));
            pane.Add(BuildDetail("Now", SpellText.Now(status)));
            if (_cast != null)
            {
                var cast = new Button(() => _cast(place)) { text = "CAST NOW" };
                ResetButton(cast);
                cast.style.marginTop = 14;
                cast.style.height = 40;
                cast.style.backgroundColor = Gold;
                cast.style.color = Ink;
                cast.style.fontSize = Px(13);
                cast.style.unityFontStyleAndWeight = FontStyle.Bold;
                ApplyFont(cast, Sans);
                Border(cast, Amber, 1);
                Radius(cast, 7);
                cast.SetEnabled(status.CanCast);
                pane.Add(cast);
            }

            if (_assign == null) return pane;
            var head = Text("QUICK BAR", Sans, 12, PA(0.60f), FontStyle.Bold);
            head.style.letterSpacing = 1.4f;
            head.style.marginTop = 18;
            head.style.marginBottom = 8;
            pane.Add(head);
            for (int i = 0; i < Mathf.Min(EmberCrpg.Simulation.Magic.SpellBar.Slots, _known.Count); i++)
            {
                int slot = i;
                bool here = slot == place;
                var row = new Button(() => { _assign(_selected.TemplateId, slot); Rebuild(); })
                {
                    text = (slot + 1) + " · " + (EmberCrpg.Simulation.Magic.WorldSpellCatalog.Find(_known[slot])?.DisplayName ?? "empty"),
                };
                ResetButton(row);
                row.SetEnabled(!here);
                row.style.height = 32;
                row.style.marginBottom = 4;
                row.style.paddingLeft = 10;
                row.style.unityTextAlign = TextAnchor.MiddleLeft;
                row.style.color = here ? Gold : ParchDim;
                row.style.fontSize = Px(13);
                ApplyFont(row, Sans);
                row.style.backgroundColor = Dark(0.55f);
                Border(row, here ? Gold : PA(0.18f), 1);
                Radius(row, 7);
                pane.Add(row);
            }
            return pane;
        }

        private static VisualElement BuildDetail(string key, string value)
        {
            var row = Row();
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.paddingTop = 5;
            row.style.paddingBottom = 5;
            row.style.borderBottomWidth = 1;
            row.style.borderBottomColor = PA(0.07f);
            row.Add(Text(key, Sans, 13, PA(0.60f)));
            var body = Text(value, Sans, 13, Parch);
            body.style.whiteSpace = WhiteSpace.Normal;
            body.style.flexShrink = 1;
            body.style.marginLeft = 12;
            body.style.unityTextAlign = TextAnchor.MiddleRight;
            row.Add(body);
            return row;
        }
    }
}
