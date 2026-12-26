using System;
using System.Collections.Generic;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI.InGame;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    /// <summary>What a visitor can see of the settlement they stand in. It gives no orders: nobody here takes them.</summary>
    public sealed class ColonyView
    {
        private readonly VisualElement _overlay;

        public ColonyView(VisualElement stageCanvas, Action onClose, TownReport town = null)
        {
            _overlay = IgModal.Build(string.IsNullOrEmpty(town?.Name) ? "Settlement" : town.Name, true,
                () => { Close(); onClose?.Invoke(); }, out var content);
            stageCanvas.Add(_overlay);
            if (town == null || town.People.Count == 0)
            {
                content.Add(EmptyState("Settlement", "Nobody lives here."));
                return;
            }

            var head = Row();
            head.style.flexShrink = 0;
            head.style.flexWrap = Wrap.Wrap;
            head.style.paddingTop = 14; head.style.paddingBottom = 14;
            head.style.paddingLeft = 24; head.style.paddingRight = 24;
            head.Add(Fact("People", town.People.Count + ", " + town.AtWork + " at work"));
            head.Add(Fact("Food in store", town.Food == 0 ? "none" : town.Food + (town.Food == 1 ? " meal" : " meals")));
            if (town.Families > 0) head.Add(Fact("Families", town.Families + " people, " + (town.FamilyDays < 0 ? "nobody has counted their bread" : town.FamilyDays == 0 ? "no bread left at home" : "bread for " + town.FamilyDays + (town.FamilyDays == 1 ? " day" : " days"))));
            head.Add(Fact("Trouble", town.Trouble ?? "None that anybody speaks of."));
            head.Add(Fact("Latest word", string.IsNullOrEmpty(town.News) ? "A quiet day." : town.News));
            content.Add(head);

            var list = new ScrollView();
            list.style.flexGrow = 1;
            list.style.paddingLeft = 24; list.style.paddingRight = 24; list.style.paddingBottom = 20;
            list.contentContainer.style.flexDirection = FlexDirection.Row;
            list.contentContainer.style.flexWrap = Wrap.Wrap;
            foreach (var person in town.People) list.Add(BuildPerson(person));
            content.Add(list);
        }

        public void Close() { _overlay?.RemoveFromHierarchy(); }

        private static VisualElement Fact(string label, string value)
        {
            var fact = new VisualElement();
            fact.style.marginRight = 40;
            fact.style.maxWidth = 700;
            fact.Add(Text(label.ToUpperInvariant(), Sans, 12, Gold, FontStyle.Bold));
            var body = Text(value, Sans, 15, Parch);
            body.style.whiteSpace = WhiteSpace.Normal;
            fact.Add(body);
            return fact;
        }

        private static VisualElement BuildPerson(TownPerson person)
        {
            var card = new VisualElement();
            card.style.width = Length.Percent(31.5f);
            card.style.marginRight = Length.Percent(1.5f);
            card.style.marginBottom = 12;
            card.style.paddingTop = 12; card.style.paddingBottom = 12;
            card.style.paddingLeft = 16; card.style.paddingRight = 16;
            card.style.backgroundColor = Dark(0.65f);
            Border(card, PA(0.12f), 1);
            Radius(card, 12);

            card.Add(Text(person.Name, Sans, 15, Parch, FontStyle.Bold));
            card.Add(Text(person.Role, Sans, 13, Amber));
            var doing = Text(person.Doing ?? "At leisure", Serif, 14, PA(0.75f), FontStyle.Italic);
            doing.style.whiteSpace = WhiteSpace.Normal;
            doing.style.marginTop = 6;
            card.Add(doing);

            var needs = new List<string>();
            AddNeed(needs, person.Hunger, "hungry", "starving");
            AddNeed(needs, person.Thirst, "thirsty", "parched");
            AddNeed(needs, person.Fatigue, "tired", "exhausted");
            bool desperate = Mathf.Max(person.Hunger, person.Thirst, person.Fatigue) >= 85;
            card.Add(Text(needs.Count == 0 ? "Well" : string.Join(", ", needs), Sans, 13,
                needs.Count == 0 ? Success : desperate ? EmberGlow : ParchDim));
            return card;
        }

        private static void AddNeed(List<string> words, int pressure, string mild, string grave)
        {
            if (pressure >= 85) words.Add(grave);
            else if (pressure >= 50) words.Add(mild);
        }
    }
}
