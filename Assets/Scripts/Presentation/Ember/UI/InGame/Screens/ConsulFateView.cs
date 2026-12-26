using System;
using System.Collections.Generic;
using EmberCrpg.Presentation.Ember.Adapters;
using UnityEngine;
using UnityEngine.UIElements;
using EmberCrpg.Presentation.Ember.UI.InGame;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public sealed class ConsulFateView
    {
        private readonly VisualElement _overlay;
        private readonly List<ThreadEntryView> _threadEntries = new List<ThreadEntryView>();
        private Label _line;
        private VisualElement _portraitBox;
        private Image _portraitImage;
        private VisualElement _portraitRing;
        private Label _portraitWait;
        private ScrollView _thread;
        private VisualElement _noteRow;
        private Label _note;
        private Button _again;
        private string _question;

        public bool HasPortrait { get; private set; }

        public ConsulFateView(VisualElement stageCanvas, Action onClose, Action<string> onAsk = null)
        {
            _overlay = new VisualElement();
            _overlay.style.position = Position.Absolute;
            _overlay.style.left = 0;
            _overlay.style.right = 0;
            _overlay.style.top = 0;
            _overlay.style.bottom = 0;
            _overlay.style.backgroundColor = C(4, 3, 2, 0.92f);
            _overlay.style.alignItems = Align.Center;
            _overlay.style.justifyContent = Justify.Center;
            _overlay.style.flexDirection = FlexDirection.Column;
            _overlay.pickingMode = PickingMode.Position;

            var close = new Button(() => { Close(); onClose?.Invoke(); }) { text = "✕" };
            ResetButton(close);
            close.style.position = Position.Absolute;
            close.style.top = 28;
            close.style.right = 32;
            close.style.fontSize = Px(18);
            close.style.color = PA(0.30f);
            ApplyFont(close, Sans);
            _overlay.Add(close);

            var shell = Row();
            shell.style.width = Length.Percent(70);
            shell.style.maxWidth = 960;
            _overlay.Add(shell);

            shell.Add(BuildOraclePane());
            shell.Add(BuildConversationPane(onAsk));

            stageCanvas.Add(_overlay);
        }

        public void Close() { _overlay?.RemoveFromHierarchy(); }

        /// <summary>Keep the answer in the thread rather than duplicating it across the header.</summary>
        public void SetOracleLine(string text)
        {
            if (_line != null && _threadEntries.Count == 0 && !string.IsNullOrEmpty(text)) _line.text = text;
        }

        public void SetPortrait(Sprite sprite)
        {
            if (sprite == null || _portraitImage == null)
                return;

            _portraitImage.sprite = sprite;
            _portraitImage.style.display = DisplayStyle.Flex;
            if (_portraitRing != null)
                _portraitRing.style.display = DisplayStyle.None;
            if (_portraitWait != null)
                _portraitWait.style.display = DisplayStyle.None;
            HasPortrait = true;
        }

        private VisualElement _prompts;
        private Action<string> _onAsk;
        private readonly List<(string Text, VisualElement Chip)> _promptChips = new List<(string, VisualElement)>();

        // A sentence that would do something is only written into the field. Sending it stays the player's decision.
        private VisualElement AttemptRow(List<string> attempts, TextField field)
        {
            var row = Row();
            row.style.flexWrap = Wrap.Wrap;
            row.style.alignItems = Align.Center;
            row.style.marginTop = 8;
            row.style.marginBottom = 6;
            row.Add(Text("TRY  ", Sans, 12, Amber, FontStyle.Bold));
            foreach (var attempt in attempts)
            {
                var line = new Button(() => { field.value = attempt; field.Focus(); }) { text = attempt };
                ResetButton(line);
                line.style.marginRight = 14;
                line.style.fontSize = Px(13);
                line.style.color = ParchDim;
                line.style.borderBottomWidth = 1;
                line.style.borderBottomColor = GA(0.35f);
                ApplyFont(line, Serif);
                row.Add(line);
            }
            return row;
        }

        /// <summary>Says that the last answer is the game's own and why, and offers to ask once more.</summary>
        public void SetNote(string note, bool canAskAgain)
        {
            _note.text = note ?? string.Empty;
            _noteRow.style.display = note == null ? DisplayStyle.None : DisplayStyle.Flex;
            _again.style.display = canAskAgain ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private VisualElement BuildNoteRow()
        {
            _noteRow = Row();
            _noteRow.style.display = DisplayStyle.None;
            _noteRow.style.flexShrink = 0;
            _noteRow.style.alignItems = Align.Center;
            _noteRow.style.marginTop = 6;
            _noteRow.style.marginBottom = 6;
            _note = Text(string.Empty, Sans, 12, GA(0.65f));
            _note.style.whiteSpace = WhiteSpace.Normal;
            _note.style.flexGrow = 1;
            _note.style.flexShrink = 1;
            _noteRow.Add(_note);
            _again = new Button(() => _onAsk?.Invoke(_question)) { text = "ASK AGAIN" };
            ResetButton(_again);
            _again.style.flexShrink = 0;
            _again.style.marginLeft = 12;
            _again.style.paddingTop = 6;
            _again.style.paddingBottom = 6;
            _again.style.paddingLeft = 14;
            _again.style.paddingRight = 14;
            _again.style.fontSize = Px(12);
            _again.style.color = Gold;
            Border(_again, GA(0.45f), 1);
            Radius(_again, 8);
            ApplyFont(_again, Sans);
            _noteRow.Add(_again);
            return _noteRow;
        }

        private void AddPromptChip(string promptText)
        {
            if (_prompts == null || string.IsNullOrWhiteSpace(promptText)) return;
            foreach (var known in _promptChips)
                if (string.Equals(known.Text, promptText, StringComparison.Ordinal)) return;
            if (_promptChips.Count >= 6) return;
            var chip = new VisualElement { name = "PromptChip" };
            chip.style.marginRight = 8;
            chip.style.marginBottom = 8;
            chip.style.paddingTop = 6;
            chip.style.paddingBottom = 6;
            chip.style.paddingLeft = 16;
            chip.style.paddingRight = 16;
            chip.style.backgroundColor = Alpha(Panel, 0.55f);
            Border(chip, GA(0.20f), 1);
            Radius(chip, 20);
            chip.Add(Text(promptText, Serif, 13, GA(0.60f), FontStyle.Italic));
            chip.AddManipulator(new Clickable(() => _onAsk?.Invoke(promptText)));
            _prompts.Add(chip);
            _promptChips.Add((promptText, chip));
        }

        /// <summary>Suggested actions still require an explicit choice by the player.</summary>
        public void AbsorbSuggestions(List<string> followups)
        {
            if (followups == null) return;
            foreach (var question in followups) AddPromptChip(question);
        }

        private void ConsumePromptChip(string question)
        {
            for (int i = 0; i < _promptChips.Count; i++)
            {
                if (!string.Equals(_promptChips[i].Text, question, StringComparison.Ordinal)) continue;
                _promptChips[i].Chip.RemoveFromHierarchy();
                _promptChips.RemoveAt(i);
                return;
            }
        }

        public void BeginQuestion(string question)
        {
            if (string.IsNullOrWhiteSpace(question) || _thread == null)
                return;

            _question = question.Trim();
            SetNote(null, false);
            ConsumePromptChip(_question); // asked = consumed, typed or clicked alike
            foreach (var open in _threadEntries)
                if (open.Loading) open.SetAnswer("You asked something else before the DM answered.", false);
            var entry = BuildThreadPair(question.Trim(), "The DM considers your words…", true);
            _threadEntries.Add(entry);
            _thread.Add(entry.Root);
        }

        public void ResolveLatestAnswer(string answer)
        {
            if (string.IsNullOrWhiteSpace(answer))
                return;

            for (int i = _threadEntries.Count - 1; i >= 0; i--)
            {
                if (_threadEntries[i].Loading)
                {
                    _threadEntries[i].SetAnswer(answer, false);
                    // PLAYTEST FIX ("oracle da konusmuyor"): the DM has a voice of its own -
                    // fixed key 7 keeps it the same oracle voice every session.
                    EmberCrpg.Presentation.Ember.Audio.SpeechDirector.FeedFinal(EmberCrpg.Presentation.Ember.Audio.SpeechDirector.Narrator, answer);
                    return;
                }
            }
        }

        private VisualElement BuildOraclePane()
        {
            var pane = new VisualElement();
            pane.style.width = 220;
            pane.style.flexShrink = 0;
            pane.style.marginRight = 22;
            pane.style.alignItems = Align.Center;

            _portraitBox = new VisualElement();
            _portraitBox.style.width = 220;
            _portraitBox.style.height = 280;
            _portraitBox.style.backgroundColor = Alpha(Panel, 0.65f);
            Border(_portraitBox, Amber, 2);
            Radius(_portraitBox, 14);
            _portraitBox.style.overflow = Overflow.Hidden;
            _portraitBox.style.alignItems = Align.Center;
            _portraitBox.style.justifyContent = Justify.Center;
            _portraitBox.style.flexDirection = FlexDirection.Column;

            _portraitImage = new Image();
            _portraitImage.scaleMode = ScaleMode.ScaleToFit;
            _portraitImage.style.position = Position.Absolute;
            _portraitImage.style.left = 0;
            _portraitImage.style.right = 0;
            _portraitImage.style.top = 0;
            _portraitImage.style.bottom = 0;
            _portraitImage.style.display = DisplayStyle.None;
            _portraitBox.Add(_portraitImage);

            _portraitRing = BuildRing();
            _portraitBox.Add(_portraitRing);
            _portraitWait = Text("The voice at your table", Serif, 11, GA(0.60f), FontStyle.Italic);
            _portraitWait.style.unityTextAlign = TextAnchor.MiddleCenter;
            _portraitWait.style.marginTop = 14;
            _portraitBox.Add(_portraitWait);
            pane.Add(_portraitBox);

            var title = Text("Dungeon Master", Serif, 15, Gold, FontStyle.Bold);
            title.style.marginTop = 12;
            pane.Add(title);
            pane.Add(Text("Narrator", Serif, 12, GA(0.65f), FontStyle.Italic));
            return pane;
        }

        private VisualElement BuildConversationPane(Action<string> onAsk)
        {
            var pane = new VisualElement();
            pane.style.flexGrow = 1;
            pane.style.maxHeight = 580;

            pane.style.minWidth = 0;
            pane.style.height = 500;
            var head = Text("AT THE TABLE", Sans, 11, Amber, FontStyle.Bold);
            head.style.letterSpacing = 2.8f;
            pane.Add(head);

            var adapter = EmberDomainAdapterLocator.Current as DomainSimulationAdapter;
            var last = adapter?.LatestStory;
            var table = adapter?.ReadTable() ?? (string.Empty, new List<string>(), new List<string>());
            _line = Text((table.Item1 + " Ask a question, or say what you try.").Trim(), Serif, 17, ParchDim, FontStyle.Italic);
            _line.enableRichText = false;
            _line.style.whiteSpace = WhiteSpace.Normal;
            pane.Add(_line);

            _prompts = Row();
            _prompts.style.flexWrap = Wrap.Wrap;
            _onAsk = onAsk;
            foreach (var question in table.Item2) AddPromptChip(question);
            pane.Add(_prompts);

            _thread = new ScrollView();
            _thread.style.flexGrow = 1;
            _thread.style.minHeight = 0;
            if (!string.IsNullOrWhiteSpace(last))
            {
                var recap = Text(last, Serif, 15, ParchDim, FontStyle.Italic);
                recap.style.whiteSpace = WhiteSpace.Normal;
                recap.enableRichText = false;
                _thread.Add(recap);
            }
            StyleScroll(_thread);   // slim gold themed scrollbar, not the default OS up/down arrows
            FollowNewest(_thread);
            pane.Add(_thread);
            pane.Add(BuildNoteRow());

            var askRow = Row();
            askRow.style.height = 48;
            var field = new TextField();
            KeepInside(field);
            field.maxLength = 500;
            field.value = string.Empty;
            field.style.flexGrow = 1;
            field.style.height = 48;
            field.style.color = Bone;
            field.style.borderTopWidth = 1;
            field.style.borderBottomWidth = 1;
            field.style.borderLeftWidth = 1;
            field.style.borderRightWidth = 1;
            field.style.borderTopColor = GA(0.30f);
            field.style.borderBottomColor = GA(0.30f);
            field.style.borderLeftColor = GA(0.30f);
            field.style.borderRightColor = GA(0.30f);
            Radius(field, 10);
            ApplyFont(field, Serif);
            var input = field.Q("unity-text-input");
            if (input != null)
            {
                input.style.backgroundColor = Alpha(InputBg, 0.85f);
                input.style.color = Bone;
                input.style.fontSize = Px(15);
                ApplyFont(input, Serif);
            }
            askRow.Add(field);

            // LIVE BUG ('enter ask tusuna basmiyor'): same trickle-down interception as the
            // NPC dialog input - see DialogView.BuildFreeAskRow for the full story.
            field.RegisterCallback<KeyDownEvent>(evt =>
            {
                bool isEnter = evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter
                    || evt.character == '\n' || evt.character == '\r';
                if (!isEnter)
                    return;

                evt.StopPropagation();
                SubmitAsk(field, onAsk);
            }, TrickleDown.TrickleDown);

            var ask = new Button(() => SubmitAsk(field, onAsk)) { text = "SEND" };
            ResetButton(ask);
            ask.style.width = 104;
            ask.style.height = 48;
            ask.style.backgroundColor = Gold;
            ask.style.color = Ink;
            ask.style.fontSize = Px(12);
            ask.style.letterSpacing = 1.2f;
            ask.style.unityFontStyleAndWeight = FontStyle.Bold;
            Border(ask, Amber, 1);
            Radius(ask, 10);
            ApplyFont(ask, Sans);
            askRow.Add(new MicButton(field, 48f));
            askRow.Add(ask);
            if (table.Item3.Count > 0) pane.Add(AttemptRow(table.Item3, field));
            pane.Add(askRow);
            return pane;
        }

        private static VisualElement BuildRing()
        {
            var ring = new VisualElement();
            ring.style.width = 80;
            ring.style.height = 80;
            Border(ring, GA(0.55f), 2);
            Radius(ring, 999);
            ring.style.alignItems = Align.Center;
            ring.style.justifyContent = Justify.Center;
            ring.Add(Text("⌖", Serif, 32, Amber));
            return ring;
        }

        private void SubmitAsk(TextField field, Action<string> onAsk)
        {
            if (field == null || onAsk == null)
                return;

            var question = field.value == null ? string.Empty : field.value.Trim();
            if (string.IsNullOrEmpty(question))
            {
                field.Focus(); // nothing to say yet, so show where to write it
                return;
            }

            field.value = string.Empty;
            onAsk(question);
            field.schedule.Execute(() => field.Focus()); // ASK-button path also keeps the caret
        }

        private static ThreadEntryView BuildThreadPair(string question, string answer, bool loading)
        {
            var wrap = new VisualElement();
            wrap.style.paddingTop = 10;
            wrap.style.paddingBottom = 10;
            wrap.style.borderTopWidth = 1;
            wrap.style.borderTopColor = WA(0.06f);

            var qBubble = new VisualElement();
            qBubble.style.alignSelf = Align.FlexEnd;
            qBubble.style.maxWidth = Length.Percent(72);
            qBubble.style.marginLeft = StyleKeyword.Auto;
            qBubble.style.paddingTop = 8;
            qBubble.style.paddingBottom = 8;
            qBubble.style.paddingLeft = 14;
            qBubble.style.paddingRight = 14;
            qBubble.style.backgroundColor = Alpha(Panel, 0.75f);
            Border(qBubble, GA(0.28f), 1);
            Radius(qBubble, 12);
            var qLabel = Text(question, Sans, 13, Parch);
            qLabel.enableRichText = false;
            qLabel.style.whiteSpace = WhiteSpace.Normal;
            qBubble.Add(qLabel);
            wrap.Add(qBubble);

            var aBubble = new VisualElement();
            aBubble.style.marginTop = 6;
            aBubble.style.maxWidth = Length.Percent(82);
            aBubble.style.paddingTop = 8;
            aBubble.style.paddingBottom = 8;
            aBubble.style.paddingLeft = 14;
            aBubble.style.paddingRight = 14;
            aBubble.style.backgroundColor = Alpha(VoidWarm, 0.85f);
            Border(aBubble, loading ? GA(0.10f) : Alpha(Amber, 0.27f), 1);
            Radius(aBubble, 12);
            var answerLabel = Text(answer, Serif, loading ? 13 : 15, loading ? GA(0.45f) : ParchDim, FontStyle.Italic);
            answerLabel.enableRichText = false;
            answerLabel.style.whiteSpace = WhiteSpace.Normal;   // long prophecies wrap inside the bubble instead of overflowing on one line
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
                _answerLabel.style.fontSize = Px(loading ? 13 : 15);
                _answerLabel.style.color = loading ? GA(0.45f) : ParchDim;
                _answerBubble.style.borderTopColor = loading ? GA(0.10f) : Alpha(Amber, 0.27f);
                _answerBubble.style.borderBottomColor = loading ? GA(0.10f) : Alpha(Amber, 0.27f);
                _answerBubble.style.borderLeftColor = loading ? GA(0.10f) : Alpha(Amber, 0.27f);
                _answerBubble.style.borderRightColor = loading ? GA(0.10f) : Alpha(Amber, 0.27f);
            }
        }
    }
}
