using System;
using System.Collections.Generic;
using EmberCrpg.Presentation.Ember.UI.InGame;
using UnityEngine;
using UnityEngine.UIElements;
using static EmberCrpg.Presentation.Ember.UI.InGame.IgDesign;

namespace EmberCrpg.Presentation.Ember.UI.InGame.Screens
{
    public sealed partial class JournalView
    {
        private readonly VisualElement _overlay;
        private readonly VisualElement _body;

        public JournalView(VisualElement stageCanvas, Action onClose, HistoryPages past = null, Action showMap = null)
        {
            _overlay = IgModal.Build("Journal", false, () => { Close(); onClose?.Invoke(); }, out var content);
            content.style.flexDirection = FlexDirection.Column;
            content.style.paddingTop = 18; content.style.paddingBottom = 18;
            content.style.paddingLeft = 28; content.style.paddingRight = 28;
            _body = content;

            _past = past;
            _showMap = showMap;
            var chapters = IgJournalData.Chapters ?? Array.Empty<JournalChapterData>();
            if (chapters.Length == 0 && _past == null)
            {
                content.Add(EmptyState(
                    IgJournalData.EmptyTitle,
                    IgJournalData.EmptyBody,
                    IgJournalData.EmptyDetail));
                stageCanvas.Add(_overlay);
                return;
            }

            stageCanvas.Add(_overlay);
            Show(chapters, past?.Active == true || chapters.Length == 0 ? chapters.Length :
                Mathf.Clamp(IgJournalData.CurrentChapter, 0, chapters.Length - 1));
        }

        public void Close() { _overlay?.RemoveFromHierarchy(); }

        private void Show(JournalChapterData[] chapters, int index)
        {
            _body.Clear();
            var tabs = Row();
            tabs.style.flexShrink = 0;
            tabs.style.flexWrap = Wrap.Wrap;
            tabs.style.marginBottom = 14;
            for (int i = 0; i < chapters.Length; i++)
            {
                int chapter = i;
                var tab = new Button(() => Show(chapters, chapter)) { text = chapters[i].Title };
                ResetButton(tab);
                tab.style.fontSize = Px(18);
                tab.style.color = i == index ? Parch : PA(0.60f);
                tab.style.marginRight = 24;
                tab.style.paddingBottom = 6;
                tab.style.borderBottomWidth = 2;
                tab.style.borderBottomColor = i == index ? Gold : Color.clear;
                ApplyFont(tab, Serif);
                tabs.Add(tab);
            }
            if (_past != null)
            {
                _past.Active = index == chapters.Length;
                var history = HistoryButton("World History", () => Show(chapters, chapters.Length));
                history.style.color = _past.Active ? Gold : ParchDim;
                tabs.Add(history);
            }
            _body.Add(tabs);
            if (_past?.Active == true) Page();
            else _body.Add(BuildEntries(chapters[index]));
        }

        private static ScrollView BuildEntries(JournalChapterData chapter)
        {
            var scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.style.flexGrow = 1;
            scroll.style.minHeight = 0;
            StyleScroll(scroll);

            var active = new List<JournalEntryData>();
            var resolved = new List<JournalEntryData>();
            for (int i = 0; i < chapter.Entries.Length; i++)
            {
                var entry = chapter.Entries[i];
                if (entry == null) continue;
                if (entry.Status == EmberCrpg.Presentation.Ember.UI.JournalEntryStatus.Active) active.Add(entry);
                else resolved.Add(entry);
            }

            AddSection(scroll, "Now", active);
            AddSection(scroll, "So far", resolved);
            return scroll;
        }

        private static void AddSection(ScrollView scroll, string title, IReadOnlyList<JournalEntryData> entries)
        {
            if (entries.Count == 0) return;
            var head = Text(title.ToUpperInvariant(), Sans, 12, Gold, FontStyle.Bold);
            head.style.letterSpacing = 2.0f;
            head.style.marginBottom = 10;
            head.style.marginTop = scroll.childCount == 0 ? 0 : 18;
            scroll.Add(head);

            for (int i = 0; i < entries.Count; i++)
                scroll.Add(BuildEntry(entries[i]));
        }

        private static VisualElement BuildEntry(JournalEntryData entry)
        {
            var card = new VisualElement();
            card.style.marginBottom = 10;
            card.style.paddingLeft = 16;
            card.style.paddingRight = 16;
            card.style.paddingTop = 14;
            card.style.paddingBottom = 14;
            card.style.backgroundColor = Dark(0.58f);
            Border(card, EntryBorder(entry.Status), 1);
            Radius(card, 10);

            if (!string.IsNullOrEmpty(entry.Title)) // an event has no title and no status, it simply happened
            {
                var top = Row();
                top.style.alignItems = Align.Center;
                top.Add(Text(entry.Title, Sans, 16, Parch, FontStyle.Bold));
                var status = Text(entry.StatusLabel.ToUpperInvariant(), Sans, 12, EntryBorder(entry.Status), FontStyle.Bold);
                status.style.marginLeft = StyleKeyword.Auto;
                status.style.letterSpacing = 1f;
                top.Add(status);
                card.Add(top);
            }

            card.Add(Text(entry.DateLabel, Sans, 12, PA(0.65f)));
            if (entry.Picture != null)
                card.Add(new PaintedPicture(entry.Picture, null, 420, 280) { style = { marginTop = 10 } });

            var body = Text(entry.Body, Serif, 16, ParchDim);
            body.style.marginTop = 8;
            body.style.whiteSpace = WhiteSpace.Normal;
            card.Add(body);
            return card;
        }

        private static Color EntryBorder(EmberCrpg.Presentation.Ember.UI.JournalEntryStatus status)
        {
            switch (status)
            {
                case EmberCrpg.Presentation.Ember.UI.JournalEntryStatus.Completed: return Alpha(Success, 0.70f);
                case EmberCrpg.Presentation.Ember.UI.JournalEntryStatus.Failed: return Alpha(Health, 0.70f);
                default: return Alpha(Gold, 0.70f);
            }
        }
    }
}
