using System;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Interaction;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    /// <summary>
    /// Everything one can do with the thing at hand, each with its odds or the reason why not, and what lies in an open
    /// chest. A risky deed asks once more, and the yes counts for that very deed only.
    /// </summary>
    public sealed class ThingView
    {
        private readonly VisualElement _overlay;
        private readonly ScrollView _list = new ScrollView();
        private readonly VisualElement _question = new VisualElement();
        private readonly Label _said;
        private readonly DomainSimulationAdapter _game;
        private readonly FixtureId _thing;
        private readonly DeedCommand? _loose; // for what is no fixture: the one thing one can do with it
        private readonly Action _close;

        public ThingView(VisualElement stageCanvas, Action onClose, DomainSimulationAdapter game, FixtureId thing, DeedCommand? pending)
        {
            _game = game;
            _thing = thing;
            if (thing.IsEmpty) _loose = pending;
            _close = onClose;
            _overlay = IgModal.Build(Read()?.Title ?? "Nothing here", wide: false, onClose, out var content);
            content.style.paddingLeft = content.style.paddingRight = 28;
            content.style.paddingTop = content.style.paddingBottom = 18;
            StyleScroll(_list);
            _list.style.flexGrow = 1;
            content.Add(_list);
            _question.style.flexShrink = 0;
            content.Add(_question);
            _said = Text(string.Empty, Sans, 15, Gold);
            _said.style.whiteSpace = WhiteSpace.Normal;
            _said.style.flexShrink = 0;
            _said.style.marginTop = 10;
            content.Add(_said);
            stageCanvas.Add(_overlay);
            Show();
            if (pending.HasValue) Do(pending.Value);
        }

        private ThingPage Read() => _loose is { } take ? _game?.ReadLoose(take) : _game?.ReadThing(_thing);

        private void Show()
        {
            _list.Clear();
            var page = Read();
            if (page == null) return;
            foreach (var deed in page.Deeds) AddDeed(deed);
            if (page.Inside != null) AddGoods("INSIDE", page.Inside, "It is empty.", Deed.Take, "TAKE");
            if (page.Pack != null) AddGoods("YOUR PACK", page.Pack, "You carry nothing.", Deed.Put, "PUT");
        }

        private void AddDeed(ThingDeed deed)
        {
            var row = Row();
            row.style.alignItems = Align.Center;
            row.style.marginBottom = 8;
            var button = Button(deed.Label, () => Do(deed.Wish), deed.Possible);
            button.style.minWidth = 330;
            row.Add(button);
            var note = Text(deed.Note ?? string.Empty, Sans, 13, deed.Possible ? ParchDim : PA(0.5f));
            note.style.whiteSpace = WhiteSpace.Normal;
            note.style.flexShrink = 1;
            note.style.flexGrow = 1;
            note.style.marginLeft = 16;
            row.Add(note);
            _list.Add(row);
        }

        private void AddGoods(string title, ThingRow[] rows, string none, Deed verb, string word)
        {
            var head = Text(title, Sans, 12, Gold, FontStyle.Bold);
            head.style.letterSpacing = 1.6f;
            head.style.marginTop = 12;
            head.style.marginBottom = 6;
            _list.Add(head);
            if (rows.Length == 0) _list.Add(Text(none, Sans, 14, ParchDim));
            foreach (var goods in rows)
            {
                var row = Row();
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 5;
                var name = Text(goods.Name + (goods.Quantity > 1 ? "  ×" + goods.Quantity : string.Empty) + (goods.Note == null ? string.Empty : "   (" + goods.Note + ")"), Sans, 15, Parch);
                name.style.flexGrow = 1;
                name.style.flexShrink = 1;
                name.style.whiteSpace = WhiteSpace.Normal;
                row.Add(name);
                row.Add(Button(goods.Quantity > 1 ? word + " ONE" : word, () => Do(new DeedCommand(verb, _thing, goods.Id)), true));
                if (goods.Quantity > 1) row.Add(Button(word + " ALL", () => Do(new DeedCommand(verb, _thing, goods.Id, goods.Quantity)), true));
                _list.Add(row);
            }
        }

        // The yes belongs to the deed it was asked for. Choosing anything else throws it away.
        private void Do(DeedCommand wish)
        {
            _question.Clear();
            HudNotice.Clear(); // A witness can speak during Do. Keep that new caption.
            var result = _game.Do(wish);
            _said.text = result.Reason == "consent" ? string.Empty : result.Text;
            if (result.Reason == "consent") Ask(wish, result.Text);
            bool shows = result.Done && (wish.Verb == Deed.Open || wish.Verb == Deed.Shut || wish.Verb == Deed.Sit || wish.Verb == Deed.Sleep || wish.Verb == Deed.AskIn || wish.Verb == Deed.Lead || _thing.Kind == FixtureKind.Seal && wish.Verb != Deed.Look || _thing.Kind == FixtureKind.Crop && wish.Verb != Deed.Look);
            if (shows && _thing.Kind != FixtureKind.Chest && result.Reason == "ok") // now it is there to be seen
            {
                HudNotice.Show(result.Text);
                WorldDirector.RuntimeThing.Happened(wish);
                _close?.Invoke();
                return;
            }
            Show();
        }

        private void Ask(DeedCommand wish, string stakes)
        {
            var box = new VisualElement();
            box.style.backgroundColor = Alpha(InputBg, 0.9f);
            Border(box, GA(0.35f), 1);
            Radius(box, 10);
            box.style.paddingLeft = box.style.paddingRight = 18;
            box.style.paddingTop = box.style.paddingBottom = 12;
            var text = Text(stakes, Sans, 15, Parch);
            text.style.whiteSpace = WhiteSpace.Normal;
            text.style.marginBottom = 10;
            box.Add(text);
            var row = Row();
            row.Add(Button("DO IT", () => Do(wish.WithConsent()), true));
            row.Add(Button("LEAVE IT", _question.Clear, true));
            box.Add(row);
            _question.Add(box);
        }

        private static Button Button(string text, Action click, bool possible)
        {
            var button = new Button(click) { text = text };
            ResetButton(button);
            button.SetEnabled(possible);
            button.style.fontSize = Px(14);
            ApplyFont(button, Sans);
            button.style.minHeight = Fit(32);
            button.style.paddingLeft = button.style.paddingRight = 14;
            button.style.marginRight = 8;
            button.style.color = Parch; // the theme halves what cannot be pressed, and one has to be able to read it
            button.style.backgroundColor = possible ? PA(0.12f) : PA(0.04f);
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            Radius(button, 6);
            return button;
        }
    }
}
