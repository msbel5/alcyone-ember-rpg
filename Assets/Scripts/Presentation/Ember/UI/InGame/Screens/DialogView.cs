// Why this file is intentionally long: the full NPC dialog surface keeps portrait state, ask-about topics, free-text input, and floating thread history together so the approved in-game layout stays readable in one place.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using EmberCrpg.Presentation.Ember.UI.InGame;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public readonly struct DialogTopicOption
    {
        public DialogTopicOption(string id, string label, bool asked = false)
        {
            Id = id ?? string.Empty;
            Label = label ?? string.Empty;
            Asked = asked;
        }

        public string Id { get; }
        public string Label { get; }
        public bool Asked { get; }
    }

    public sealed class DialogView
    {
        private readonly VisualElement _overlay;
        private readonly List<ThreadEntryView> _threadEntries = new List<ThreadEntryView>();
        private readonly ScrollView _thread;
        private readonly VisualElement _threadCard;
        private readonly Label _lineLabel;
        private VisualElement _portraitBox;
        private Label _portraitGlyph;
        private Sprite _portrait;
        private readonly Label _hint;
        private readonly string _hintText;
        private readonly Button _again;

        public bool HasPortrait { get; private set; }
        public bool HasPendingResponse
        {
            get
            {
                for (int i = 0; i < _threadEntries.Count; i++)
                {
                    if (_threadEntries[i].Loading)
                        return true;
                }

                return false;
            }
        }

        public DialogView(VisualElement stageCanvas, Action onClose)
            : this(
                stageCanvas,
                onClose,
                "No Conversation",
                null,
                "No one is speaking with you right now.",
                Array.Empty<DialogTopicOption>(),
                _ => { },
                _ => { },
                null,
                onClose)
        {
        }

        public DialogView(
            VisualElement stageCanvas,
            Action onClose,
            string npcName,
            string portraitPath,
            string greeting,
            IReadOnlyList<DialogTopicOption> topics,
            Action<string> onTopic,
            Action<string> onFreeAsk,
            Action onTrade,
            Action onFarewell,
            Action onAskAgain = null)
        {
            _overlay = new VisualElement();
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0;
            _overlay.style.right = 0;
            _overlay.style.top = 0;
            _overlay.style.bottom = 0;
            _overlay.style.backgroundColor = C(4, 3, 2, 0.52f);
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.FlexEnd;
            _overlay.style.paddingBottom = Length.Percent(5);
            _overlay.pickingMode = PickingMode.Position;

            _threadCard = BuildThreadCard();
            _thread = new ScrollView();
            _thread.style.maxHeight = 200;
            _thread.style.minHeight = 0;
            StyleScroll(_thread);   // slim gold themed scrollbar, not the default OS up/down arrows
            FollowNewest(_thread);
            _threadCard.Add(_thread);
            _overlay.Add(_threadCard);

            var panel = new VisualElement();
            panel.style.width = Length.Percent(72);
            panel.style.maxWidth = 980;
            panel.style.minHeight = 0;
            panel.style.backgroundColor = Parch;
            Border(panel, Gold, 1);
            Radius(panel, 20);
            panel.style.paddingTop = 26;
            panel.style.paddingBottom = 26;
            panel.style.paddingLeft = 26;
            panel.style.paddingRight = 26;
            _overlay.Add(panel);

            var top = Row();
            top.style.marginBottom = 14;
            top.style.flexShrink = 0;
            panel.Add(top);

            top.Add(BuildPortraitPane(npcName, portraitPath));

            var right = new VisualElement();
            right.style.flexGrow = 1;
            _lineLabel = Text(greeting ?? string.Empty, Serif, 17, Ink);
            _lineLabel.style.whiteSpace = WhiteSpace.Normal;
            _lineLabel.style.unityFontStyleAndWeight = FontStyle.Italic;
            _lineLabel.style.minHeight = 60;
            right.Add(_lineLabel);
            top.Add(right);

            var hasTopics = topics != null && topics.Count > 0;
            var topicsPane = new ScrollView(); // of everything here only the topics give way
            topicsPane.style.minHeight = 0;
            StyleScroll(topicsPane);
            _topicsPane = topicsPane;
            _onTopic = onTopic;
            topicsPane.style.borderTopWidth = 1;
            topicsPane.style.borderTopColor = Alpha(Ink, 0.12f);
            topicsPane.style.paddingTop = 10;
            panel.Add(topicsPane);

            if (hasTopics) SetTopics(topics);
            else
            {
                topicsPane.Add(EmptyState(
                    "Dialogue Idle",
                    "Open this screen from a real NPC interaction to see live topics and replies.",
                    "The standalone browser entry does not have a conversation source behind it."));
            }

            if (hasTopics)
                panel.Add(BuildFreeAskRow(npcName, onFreeAsk));

            var bottom = Row();
            bottom.style.flexShrink = 0;
            bottom.style.justifyContent = Justify.SpaceBetween;
            bottom.style.alignItems = Align.Center;
            bottom.style.marginTop = 10;
            bottom.style.borderTopWidth = 1;
            bottom.style.borderTopColor = Alpha(Ink, 0.10f);
            bottom.style.paddingTop = 10;
            _hintText = hasTopics ? "ESC to leave · 1-9, or the arrows and Enter, to pick a line · or type anything. They remember what you tell them." : "ESC · Close";
            _hint = Text(_hintText, Sans, 11, Alpha(Ink, 0.38f));
            _hint.style.whiteSpace = WhiteSpace.Normal;
            _hint.style.flexShrink = 1;
            bottom.Add(_hint);

            var actions = Row();
            actions.style.alignItems = Align.Center;
            actions.style.flexShrink = 0;
            _again = BuildActionButton("ASK AGAIN", Alpha(Gold, 0.18f), Amber, () =>
            {
                if (_threadEntries.Count > 0) _threadEntries[_threadEntries.Count - 1].SetAnswer("Thinking…", true);
                onAskAgain?.Invoke();
            });
            _again.style.marginRight = 8;
            _again.style.display = DisplayStyle.None;
            actions.Add(_again);
            if (hasTopics && onTrade != null)
            {
                var trade = BuildActionButton("TRADE", Alpha(Gold, 0.18f), Amber, onTrade);
                trade.style.marginRight = 8;
                actions.Add(trade);
            }

            var close = new Button(() => (onFarewell ?? onClose)?.Invoke()) { text = hasTopics ? "FAREWELL" : "CLOSE" };
            ResetButton(close);
            close.style.height = 32;
            close.style.paddingLeft = 16;
            close.style.paddingRight = 16;
            close.style.backgroundColor = Alpha(Ink, 0.10f);
            close.style.color = Ink;
            close.style.fontSize = Px(12);
            ApplyFont(close, Sans);
            Border(close, Alpha(Ink, 0.22f), 1);
            Radius(close, 7);
            actions.Add(close);
            bottom.Add(actions);
            panel.Add(bottom);

            stageCanvas.Add(_overlay);
        }

        public void Close() { _overlay?.RemoveFromHierarchy(); }

        /// <summary>Says that the line above is the game's own and why, and offers to ask once more.</summary>
        public void SetNote(string note, bool canAskAgain)
        {
            _hint.text = note ?? _hintText;
            _hint.style.color = Alpha(Ink, note == null ? 0.38f : 0.75f);
            _again.style.display = note != null && canAskAgain ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void SetResponseLine(string text) => ResolveLatestResponse(text);

        public void SetCurrentLine(string text)
        {
            if (_lineLabel != null && !string.IsNullOrEmpty(text))
                _lineLabel.text = text;
        }

        /// <summary>M3a: pour the growing streamed answer into the newest loading bubble.</summary>
        public void UpdateLatestLoading(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            for (int i = _threadEntries.Count - 1; i >= 0; i--)
            {
                if (_threadEntries[i].Loading)
                {
                    _threadEntries[i].SetAnswer(text, true); // keeps the loading styling until resolve
                    return;
                }
            }
        }

        /// <summary>A face of their own, which may still be on its way.</summary>
        public void ShowPortrait(VisualElement picture)
        {
            HasPortrait = true;
            _portraitBox.style.display = DisplayStyle.None;
            _portraitBox.parent.Insert(0, picture);
        }

        public void SetPortrait(Sprite sprite)
        {
            if (sprite == null || _portraitBox == null)
                return;

            HasPortrait = true;
            if (_portrait == sprite) return;
            _portrait = sprite;
            _portraitBox.style.backgroundImage = new StyleBackground(sprite);
            if (_portraitGlyph != null)
                _portraitGlyph.style.display = DisplayStyle.None;
        }

        public void BeginQuestion(string question)
        {
            var trimmed = question == null ? string.Empty : question.Trim();
            if (string.IsNullOrEmpty(trimmed))
                return;

            _threadCard.style.display = DisplayStyle.Flex;
            foreach (var open in _threadEntries) // the answer that is still coming belongs to the new question
                if (open.Loading) open.SetAnswer("You moved on before the answer came.", false);
            var entry = BuildThreadPair(trimmed, "Thinking…", true);
            _threadEntries.Add(entry);
            _thread.Add(entry.Root);
        }

        public void ResolveLatestResponse(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                return;

            for (int i = _threadEntries.Count - 1; i >= 0; i--)
            {
                if (_threadEntries[i].Loading)
                {
                    _threadEntries[i].SetAnswer(text, false);
                    return;
                }
            }
        }

        private VisualElement BuildThreadCard()
        {
            var card = new VisualElement();
            card.style.width = Length.Percent(64);
            card.style.maxWidth = 860;
            card.style.maxHeight = 200;
            card.style.flexShrink = 0;
            card.style.marginBottom = 10;
            card.style.paddingTop = 10;
            card.style.paddingBottom = 10;
            card.style.paddingLeft = 14;
            card.style.paddingRight = 14;
            card.style.backgroundColor = C(10, 8, 5, 0.90f);
            Border(card, PA(0.14f), 1);
            Radius(card, 14);
            card.style.display = DisplayStyle.None;
            return card;
        }

        private VisualElement BuildPortraitPane(string npcName, string portraitPath)
        {
            var left = new VisualElement();
            left.style.width = 120;
            left.style.flexShrink = 0;
            left.style.marginRight = 22;

            _portraitBox = new VisualElement();
            _portraitBox.style.width = 120;
            _portraitBox.style.height = 150;
            _portraitBox.style.backgroundColor = InputBg;
            Border(_portraitBox, Alpha(Ink, 0.35f), 1);
            Radius(_portraitBox, 12);
            _portraitBox.style.alignItems = Align.Center;
            _portraitBox.style.justifyContent = Justify.FlexEnd;
            _portraitGlyph = Text(string.IsNullOrWhiteSpace(npcName) ? "?" : npcName.Substring(0, 1).ToUpperInvariant(), Serif, 78, Alpha(Ink, 0.22f));
            _portraitBox.Add(_portraitGlyph);
            left.Add(_portraitBox);

            var name = Text((npcName ?? "Unknown").ToUpperInvariant(), Sans, 11, Ink, FontStyle.Bold);
            name.style.letterSpacing = 0.6f;
            name.style.unityTextAlign = TextAnchor.MiddleCenter;
            name.style.whiteSpace = WhiteSpace.Normal;
            name.style.marginTop = 8;
            left.Add(name);

            return left;
        }

        private IReadOnlyList<DialogTopicOption> _topicList = Array.Empty<DialogTopicOption>();

        /// <summary>The number in front of a topic is also its key.</summary>
        public void ChooseTopic(int number)
        {
            if (number >= 1 && number <= _topicList.Count) Choose(_topicList[number - 1]);
        }

        private int _marked = -1;

        /// <summary>The arrows go through all options, also those past the ninth, and Enter takes the marked one.</summary>
        public void MarkTopic(int step)
        {
            if (_topicList.Count == 0) return;
            _marked = Mathf.Clamp(_marked + step, 0, _topicList.Count - 1);
            for (int i = 0; i < _topicsPane.childCount; i++)
                Border(_topicsPane[i], i == _marked ? Gold : Alpha(Ink, _topicList[i].Asked ? 0.07f : 0.14f), 1);
            _topicsPane.ScrollTo(_topicsPane[_marked]);
        }

        public void TakeMarkedTopic()
        {
            if (_marked >= 0 && _marked < _topicList.Count) Choose(_topicList[_marked]);
        }

        private void Choose(DialogTopicOption topic)
        {
            BeginQuestion(topic.Label);
            _onTopic?.Invoke(topic.Id);
        }

        private Button BuildTopicButton(int index, DialogTopicOption topic)
        {
            var button = new Button(() => Choose(topic)) { text = index + ". " + topic.Label, focusable = false }; // Enter belongs to the marked one
            ResetButton(button);
            button.style.width = Length.Percent(100);
            button.style.height = 38;
            button.style.marginBottom = 6;
            button.style.paddingLeft = 12;
            button.style.paddingRight = 12;
            button.style.backgroundColor = Alpha(Ink, 0.06f);
            button.style.color = topic.Asked ? Alpha(Ink, 0.5f) : Ink;
            button.style.fontSize = Px(14);
            ApplyFont(button, Sans);
            Border(button, Alpha(Ink, topic.Asked ? 0.07f : 0.14f), 1);
            Radius(button, 8);
            if (topic.Asked)
            {
                // Grey alone would not tell everybody.
                var mark = Text("asked", Sans, 11, Alpha(Ink, 0.5f));
                mark.pickingMode = PickingMode.Ignore;
                mark.style.position = Position.Absolute;
                mark.style.right = 12;
                mark.style.top = mark.style.bottom = 0;
                mark.style.unityTextAlign = TextAnchor.MiddleRight;
                button.Add(mark);
            }
            return button;
        }

        private readonly ScrollView _topicsPane;
        private Action<string> _onTopic;

        /// <summary>The options as they stand now. What was asked stays in its place and is only grey.</summary>
        public void SetTopics(System.Collections.Generic.IReadOnlyList<DialogTopicOption> topics)
        {
            if (_topicsPane == null || topics == null || topics.Count == 0) return;
            _topicsPane.Clear();
            _topicList = topics;
            _marked = -1;
            for (int i = 0; i < topics.Count; i++)
                _topicsPane.Add(BuildTopicButton(i + 1, topics[i]));
        }

        private VisualElement BuildFreeAskRow(string npcName, Action<string> onFreeAsk)
        {
            var row = Row();
            row.style.flexShrink = 0;
            row.style.marginTop = 8;
            row.style.marginBottom = 4;

            var field = new TextField();
            KeepInside(field);
            field.value = string.Empty;
            field.style.flexGrow = 1;
            field.style.height = 40;
            field.style.color = Ink;
            field.style.borderTopWidth = 1;
            field.style.borderBottomWidth = 1;
            field.style.borderLeftWidth = 1;
            field.style.borderRightWidth = 1;
            field.style.borderTopColor = Alpha(Ink, 0.22f);
            field.style.borderBottomColor = Alpha(Ink, 0.22f);
            field.style.borderLeftColor = Alpha(Ink, 0.22f);
            field.style.borderRightColor = Alpha(Ink, 0.22f);
            Radius(field, 8);
            ApplyFont(field, Serif);
            var input = field.Q("unity-text-input");
            if (input != null)
            {
                input.style.backgroundColor = Alpha(Ink, 0.09f);
                input.style.color = Ink;
                input.style.fontSize = Px(14);
                input.style.unityFontStyleAndWeight = FontStyle.Italic;
                ApplyFont(input, Serif);
            }

            // LIVE BUG ('enter ask tusuna basmiyor'): in edit mode the inner unity-text-input
            // handles KeyDown at target phase and stops propagation (and blurs on Enter), so a
            // bubble-phase handler never fires. Trickle-down runs FIRST; stopping propagation
            // also cancels the engine's blur, so the caret stays for the next question.
            field.RegisterCallback<KeyDownEvent>(evt =>
            {
                bool isEnter = evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter
                    || evt.character == '\n' || evt.character == '\r';
                if (!isEnter)
                    return;

                evt.StopPropagation();
                SubmitFreeAsk(field, onFreeAsk);
            }, TrickleDown.TrickleDown);
            row.Add(field);

            var ask = new Button(() => SubmitFreeAsk(field, onFreeAsk)) { text = "ASK" };
            ResetButton(ask);
            ask.style.height = 40;
            ask.style.marginLeft = 8;
            ask.style.paddingLeft = 18;
            ask.style.paddingRight = 18;
            ask.style.backgroundColor = Gold;
            ask.style.color = Ink;
            ask.style.fontSize = Px(11);
            ask.style.letterSpacing = 1f;
            ask.style.unityFontStyleAndWeight = FontStyle.Bold;
            ApplyFont(ask, Sans);
            Border(ask, Amber, 1);
            Radius(ask, 8);
            row.Add(new MicButton(field, 40f));
            row.Add(ask);

            var hint = Text("Ask or answer " + ((npcName ?? "them").Split(' ')[0]) + " — type freely…", Serif, 12, Alpha(Ink, 0.36f), FontStyle.Italic);
            hint.style.position = Position.Absolute;
            hint.style.left = 16;
            hint.style.top = 10;
            hint.pickingMode = PickingMode.Ignore;
            row.Add(hint);

            field.RegisterValueChangedCallback(evt =>
            {
                hint.style.display = string.IsNullOrEmpty(evt.newValue) ? DisplayStyle.Flex : DisplayStyle.None;
            });

            return row;
        }

        private void SubmitFreeAsk(TextField field, Action<string> onFreeAsk)
        {
            if (field == null || onFreeAsk == null)
                return;

            var question = field.value == null ? string.Empty : field.value.Trim();
            if (string.IsNullOrEmpty(question))
            {
                field.Focus(); // nothing to ask yet, so show where to write it
                return;
            }

            field.value = string.Empty;
            BeginQuestion(question);
            onFreeAsk(question);
            field.schedule.Execute(() => field.Focus()); // ASK-button path also keeps the caret
        }

        private static Button BuildActionButton(string text, Color background, Color border, Action onClick)
        {
            var button = new Button(() => onClick?.Invoke()) { text = text };
            ResetButton(button);
            button.style.height = 32;
            button.style.paddingLeft = 16;
            button.style.paddingRight = 16;
            button.style.backgroundColor = background;
            button.style.color = Ink;
            button.style.fontSize = Px(12);
            button.style.letterSpacing = 0.7f;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            ApplyFont(button, Sans);
            Border(button, border, 1);
            Radius(button, 7);
            return button;
        }

        private static ThreadEntryView BuildThreadPair(string question, string answer, bool loading)
        {
            var wrap = new VisualElement();
            wrap.style.paddingTop = 8;
            wrap.style.paddingBottom = 8;
            wrap.style.borderTopWidth = 1;
            wrap.style.borderTopColor = PA(0.07f);

            var qBubble = new VisualElement();
            qBubble.style.alignSelf = Align.FlexEnd;
            qBubble.style.maxWidth = Length.Percent(70);
            qBubble.style.marginLeft = StyleKeyword.Auto;
            qBubble.style.paddingTop = 5;
            qBubble.style.paddingBottom = 5;
            qBubble.style.paddingLeft = 12;
            qBubble.style.paddingRight = 12;
            qBubble.style.backgroundColor = C(60, 40, 10, 0.80f);
            Border(qBubble, C(154, 122, 18, 0.30f), 1);
            Radius(qBubble, 10);
            var qLabel = Text(question, Sans, 12, ParchDim);
            qLabel.enableRichText = false; // the player's own words
            qLabel.style.whiteSpace = WhiteSpace.Normal;
            qBubble.Add(qLabel);
            wrap.Add(qBubble);

            var aBubble = new VisualElement();
            aBubble.style.marginTop = 4;
            aBubble.style.maxWidth = Length.Percent(78);
            aBubble.style.paddingTop = 5;
            aBubble.style.paddingBottom = 5;
            aBubble.style.paddingLeft = 12;
            aBubble.style.paddingRight = 12;
            aBubble.style.backgroundColor = C(22, 16, 8, 0.70f);
            Border(aBubble, PA(0.10f), 1);
            Radius(aBubble, 10);
            var answerLabel = Text(answer, Serif, loading ? 11 : 13, loading ? C(230, 217, 179, 0.45f) : C(230, 217, 179, 0.75f), FontStyle.Italic);
            answerLabel.style.whiteSpace = WhiteSpace.Normal;
            aBubble.Add(answerLabel);
            wrap.Add(aBubble);

            return new ThreadEntryView(wrap, aBubble, answerLabel, loading);
        }

        private sealed class ThreadEntryView
        {
            private readonly VisualElement _answerBubble;
            private readonly Label _answerLabel;

            public ThreadEntryView(VisualElement root, VisualElement answerBubble, Label answerLabel, bool loading)
            {
                Root = root;
                _answerBubble = answerBubble;
                _answerLabel = answerLabel;
                Loading = loading;
            }

            public VisualElement Root { get; }
            public bool Loading { get; private set; }

            public void SetAnswer(string answer, bool loading)
            {
                Loading = loading;
                _answerLabel.text = answer;
                _answerLabel.style.fontSize = Px(loading ? 11 : 13);
                _answerLabel.style.color = loading ? C(230, 217, 179, 0.45f) : C(230, 217, 179, 0.75f);
                var border = loading ? PA(0.10f) : Alpha(Amber, 0.27f);
                _answerBubble.style.borderTopColor = border;
                _answerBubble.style.borderBottomColor = border;
                _answerBubble.style.borderLeftColor = border;
                _answerBubble.style.borderRightColor = border;
            }
        }
    }
}
