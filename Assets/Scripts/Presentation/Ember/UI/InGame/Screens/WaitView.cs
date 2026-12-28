using System;
using EmberCrpg.Domain.Core;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Inputs;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    /// <summary>How long one stays: so many hours awake, or asleep until the dawn. It says what day and hour it is, and what they
    /// will be then.</summary>
    public sealed class WaitView
    {
        private static readonly (string Name, int Hour)[] Marks = { ("DAWN", 6), ("NOON", 12), ("DUSK", 18), ("MIDNIGHT", 0) };

        private readonly WaitPage _page;
        private readonly Action<int> _onWait;
        private readonly Action _onSleep;
        private readonly SliderInt _slider;
        private readonly Label _then;
        private readonly Button _wait;
        private int _minutes;

        public static void ConfirmRoom(VisualElement stage, Action close, DomainSimulationAdapter inn)
        {
            var overlay = IgModal.Build("Stay at the inn", false, close, out var content);
            var terms = inn.OfferBed(out var confirm);
            content.style.alignItems = Align.Center;
            content.style.justifyContent = Justify.Center;
            content.Add(Said(terms, Parch, 18));
            content.Add(Plain("RENT FOR ONE NIGHT", () =>
            {
                var line = confirm();
                close();
                inn.LogCombat(line);
                HudNotice.Show(line);
            }, true));
            content.Add(Plain("LEAVE", close, true));
            overlay.RegisterCallback<DetachFromPanelEvent>(_ => inn.DeclineBed());
            stage.Add(overlay);
        }

        public WaitView(VisualElement stage, Action onClose, WaitPage page, Action<int> onWait, Action onSleep)
        {
            (_page, _onWait, _onSleep) = (page, onWait, onSleep);
            var overlay = IgModal.Build("Wait or rest", wide: false, onClose, out var content);
            var panel = overlay.Q("IgModalPanel");
            panel.style.width = 680;
            panel.style.height = StyleKeyword.Auto;
            content.style.flexGrow = 0;
            content.style.paddingLeft = content.style.paddingRight = 32;
            content.style.paddingTop = 20;
            content.style.paddingBottom = 26;

            content.Add(Text($"Day {page.Now.DayOfYear} of year {page.Now.Year}, {Clock(page.Now)}", Serif, 26, Parch, FontStyle.Bold));
            content.Add(Text(page.Place, Serif, 15, ParchDim, FontStyle.Italic));
            if (page.Refusal != null) content.Add(Said(page.Refusal, Health, 14));

            var row = Row();
            row.style.alignItems = Align.Center;
            row.style.marginTop = 22;
            _slider = new SliderInt(1, page.MostHours) { name = "WaitHours" };
            _slider.style.flexGrow = 1;
            _slider.style.height = 26;
            _slider.RegisterValueChangedCallback(change => Choose(change.newValue * 60));
            row.Add(Plain("−", () => Step(-1), true, 40f));
            row.Add(_slider);
            row.Add(Plain("+", () => Step(1), true, 40f));
            row.SetEnabled(page.MostHours > 1);
            content.Add(row);

            var marks = Row();
            marks.style.marginTop = 10;
            marks.style.flexWrap = Wrap.Wrap;
            foreach (var (name, hour) in Marks)
                if (page.MostHours > 1) marks.Add(Plain("UNTIL " + name, () => Choose(To(hour)), true));
            content.Add(marks);

            _wait = Plain(string.Empty, Wait, page.Refusal == null);
            _wait.style.marginTop = 18;
            _wait.style.minHeight = Fit(42);
            _wait.style.backgroundColor = Gold;
            _wait.style.color = Ink;
            content.Add(_wait);
            content.Add(_then = Said(string.Empty, ParchDim, 13));

            var sleep = Plain($"SLEEP UNTIL DAWN · {EmberKeys.Name("rest")}", Sleep, page.Refusal == null);
            sleep.style.marginTop = 20;
            sleep.style.minHeight = Fit(42);
            Border(sleep, Amber, 1);
            sleep.style.color = Gold;
            content.Add(sleep);
            content.Add(Said($"{Hours(page.SleepMinutes)}, {Until(page.SleepMinutes)}. {page.Sleep}", ParchDim, 13));
            stage.Add(overlay);
            Choose(60);
        }

        public void Wait() { if (_page.Refusal == null) _onWait(_minutes); }
        public void Sleep() { if (_page.Refusal == null) _onSleep(); }
        /// <summary>So many hours more or less.</summary>
        public void Step(int hours) => Choose(Mathf.Clamp(_minutes / 60 + hours + (hours < 0 && _minutes % 60 > 0 ? 1 : 0), 1, _page.MostHours) * 60);

        private void Choose(int minutes)
        {
            _minutes = minutes;
            _slider.SetValueWithoutNotify(Mathf.Max(1, minutes / 60));
            _wait.text = $"WAIT {Hours(minutes).ToUpperInvariant()} · ENTER";
            _then.text = char.ToUpperInvariant(Until(minutes)[0]) + Until(minutes).Substring(1) + ". It breaks off if somebody comes for you.";
        }

        private int To(int hour)
        {
            int left = (hour * 60 - _page.Now.Hour * 60 - _page.Now.Minute + GameTime.MinutesPerDay) % GameTime.MinutesPerDay;
            return left == 0 ? GameTime.MinutesPerDay : left;
        }

        private string Until(int minutes)
        {
            var then = _page.Now.AddMinutes(minutes);
            return $"until {Clock(then)} on day {then.DayOfYear}";
        }

        private static string Clock(GameTime time) => $"{time.Hour:00}:{time.Minute:00}";

        private static string Hours(int minutes)
        {
            int hours = minutes / 60, rest = minutes % 60;
            string whole = hours == 0 ? null : hours == 1 ? "1 hour" : hours + " hours";
            return rest == 0 ? whole : (whole == null ? string.Empty : whole + " ") + (rest == 1 ? "1 minute" : rest + " minutes");
        }

        private static Label Said(string text, Color color, int size)
        {
            var label = Text(text, Sans, size, color);
            label.style.whiteSpace = WhiteSpace.Normal;
            label.style.marginTop = 6;
            return label;
        }

        private static Button Plain(string text, Action click, bool possible, float width = 0f)
        {
            var button = new Button(click) { text = text };
            ResetButton(button);
            button.SetEnabled(possible);
            button.style.fontSize = Px(13);
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            ApplyFont(button, Sans);
            button.style.minHeight = Fit(32);
            if (width > 0f) button.style.width = width;
            button.style.paddingLeft = button.style.paddingRight = 14;
            button.style.marginRight = button.style.marginLeft = 4;
            button.style.marginBottom = 4;
            button.style.color = Parch;
            button.style.backgroundColor = PA(0.10f);
            button.style.unityTextAlign = TextAnchor.MiddleCenter;
            Radius(button, 7);
            return button;
        }
    }
}
