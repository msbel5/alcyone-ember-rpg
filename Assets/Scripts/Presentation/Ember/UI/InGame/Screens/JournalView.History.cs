using System;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public sealed partial class JournalView
    {
        private readonly HistoryPages _past;
        private readonly Action _showMap;
        private VisualElement _page;

        private static Button HistoryButton(string title, Action onClick)
        {
            var b = new Button(onClick) { text = title };
            ResetButton(b);
            ApplyFont(b, Serif);
            b.style.fontSize = Px(18);
            b.style.color = Gold;
            b.style.marginRight = 19;
            b.style.paddingBottom = 6;
            return b;
        }

        private void Page()
        {
            _page?.RemoveFromHierarchy();
            _page = new VisualElement { focusable = true };
            _page.style.flexGrow = 1;
            _page.style.minHeight = 0;
            _body.Add(_page);
            var nav = Row();
            nav.style.flexWrap = Wrap.Wrap;
            nav.style.flexShrink = 0;
            nav.Add(HistoryButton(_past.Opening ? "Public records" : "Read the opening", () =>
            {
                _past.Opening = !_past.Opening;
                Filter();
            }));
            if (!_past.Opening)
            {
                if (_past.Town != null)
                    nav.Add(HistoryButton(_past.Local ? "Place: home" : "Place: all", () => { _past.Local = !_past.Local; Filter(); }));
                nav.Add(HistoryButton(_past.Recent ? "Last century" : "All eras", () => { _past.Recent = !_past.Recent; Filter(); }));
            }
            if (_past.Offset > 0) nav.Add(HistoryButton("Previous", () => Turn(false)));
            if (_past.More) nav.Add(HistoryButton("Next", () => Turn(true)));
            _page.Add(nav);
            if (_past.Town != null)
                _page.Add(HistoryButton("Where your journey began · " + _past.Town + "  ↗", _showMap));
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 0;
            StyleScroll(scroll);
            foreach (string line in _past.Lines())
            {
                var label = Text(line, Serif, 17, Parch);
                label.enableRichText = false;
                label.style.whiteSpace = WhiteSpace.Normal;
                label.style.marginTop = 14;
                scroll.Add(label);
            }
            _page.Add(scroll);
            _page.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode is not (KeyCode.PageDown or KeyCode.PageUp)) return;
                evt.StopImmediatePropagation();
                Turn(evt.keyCode == KeyCode.PageDown);
            }, TrickleDown.TrickleDown);
            _page.Focus();
        }

        private void Filter() { _past.Filter(); Page(); }
        private void Turn(bool forward) { _past.Turn(forward); Page(); }
    }
}
