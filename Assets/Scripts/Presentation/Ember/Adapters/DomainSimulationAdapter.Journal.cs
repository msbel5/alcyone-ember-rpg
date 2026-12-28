using System.Collections.Generic;
using System.Globalization;
using EmberCrpg.Data.Quests;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.Quest;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter : IJournalSource
    {
        public IReadOnlyList<JournalChapterRow> GetChapters()
        {
            if (_world?.IsShortAdventure == true)
                return new[] { MissingChapter() };
            var chapters = new List<JournalChapterRow>();
            if (_world?.MainQuest != null && _world.MainQuest.FinalDelveId != 0UL)
                chapters.Add(EmberChapter(chapters.Count));
            var errands = ErrandChapter(chapters.Count);
            if (errands.Entries.Count > 0) chapters.Add(errands);
            return chapters;
        }

        private JournalChapterRow MissingChapter()
        {
            var quest = _world.MainQuest;
            var next = PersonalStoryGuidance();
            var story = Missing;
            bool done = quest.ReturnedHome && quest.NightsOwed < 1;
            string body = $"Your {story.Kin} {story.Lost} vanished with {story.Others}.\n"
                + (quest.ReturnedHome ? "They are home." + (done && quest.KeptPact ? " Your oath is paid. " + NightWatch.HowItWasPaid(quest) : "\n") : string.Empty)
                + (done ? string.Empty : $"Next: {next.Line}\nWhere: {next.TargetName}")
                + (NightWatch.IsOwed(_world) ? "\n" + WatchInWords() + " " + LanternInWords() : string.Empty);
            return StoryChapter(0, HomeName, new JournalEntryRow("missing", "The Missing", LastStoryDate(), body, "Main",
                done ? JournalEntryStatus.Completed : JournalEntryStatus.Active, EndingPicture));
        }

        private JournalChapterRow EmberChapter(int index)
        {
            var quest = _world.MainQuest;
            var next = MainGuidance(); // what the tracker says, also between two places
            string body = quest.IsComplete ? quest.KeptPact ? $"The Warden of {FinalDelveName()} has its rest, and {quest.LifeGiven} of your health stay in its stone. The name of the ember is yours." : "The Warden has fallen. The name of the ember is yours."
                : (quest.Act == 1 ? $"The name of the ember was cut into copper and broken into {quest.RequiredInscriptions} pieces. You have {quest.InscriptionsFound}.\n"
                    : quest.Act == 2 ? "The copper is whole. It waits to be read.\n" : LastWatch.WhatIsKnown(_world, FinalDelveName()) + "\n") + $"Next: {next.Line}";
            return StoryChapter(index, "The Ember", new JournalEntryRow("ember", "The Name of the Ember", LastStoryDate(), body,
                "Main", quest.IsComplete ? JournalEntryStatus.Completed : JournalEntryStatus.Active, EndingPicture));
        }

        // The open step first, then everything learned so far, oldest first.
        private JournalChapterRow StoryChapter(int index, string title, JournalEntryRow open)
        {
            var rows = new List<JournalEntryRow> { open };
            foreach (var entry in _world.MainQuest.Story)
                rows.Add(new JournalEntryRow("story", string.Empty,
                    FormatJournalDate(new EmberCrpg.Domain.Core.GameTime(entry.Minutes)), entry.Text, "Event", JournalEntryStatus.Completed));
            return new JournalChapterRow(index, title, rows);
        }

        private string LastStoryDate()
        {
            var story = _world.MainQuest.Story;
            return story.Count == 0 ? FormatJournalDate(_world.Time)
                : "Last news " + FormatJournalDate(new EmberCrpg.Domain.Core.GameTime(story[story.Count - 1].Minutes));
        }

        private JournalChapterRow ErrandChapter(int index)
        {
            if (_world?.Quests == null || _world.Quests.Count == 0)
                return new JournalChapterRow(index, string.Empty, null);

            var entries = new List<EntryProjection>();
            var settlement = ResolveStartingSettlementName();
            foreach (var pair in _world.Quests.Active)
            {
                var definition = QuestCatalog.Resolve(pair.Key);
                var state = pair.Value;
                if (state == null)
                    continue;

                entries.Add(new EntryProjection(
                    state.StartTick.TotalMinutes,
                    new JournalEntryRow(
                        pair.Key.Value.ToString(CultureInfo.InvariantCulture),
                        definition.DisplayName,
                        FormatJournalDate(state.StartTick),
                        BuildJournalBody(pair.Key, definition.DisplayName, settlement, state),
                        index == 0 ? "Main" : "Side",
                        ResolveStatus(state))));
            }

            entries.Sort(CompareEntries);
            var rows = new JournalEntryRow[entries.Count];
            for (int i = 0; i < entries.Count; i++)
                rows[i] = entries[i].Row;
            return new JournalChapterRow(index, BuildChapterTitle(settlement), rows);
        }

        public int GetCurrentChapter() => 0;

        private static int CompareEntries(EntryProjection left, EntryProjection right)
        {
            int byDate = left.SortKey.CompareTo(right.SortKey);
            if (byDate != 0) return byDate;
            return string.CompareOrdinal(left.Row.EntryId, right.Row.EntryId);
        }

        private static JournalEntryStatus ResolveStatus(QuestState state)
        {
            if (state == null || !state.IsComplete) return JournalEntryStatus.Active;
            return state.IsSuccess ? JournalEntryStatus.Completed : JournalEntryStatus.Failed;
        }

        private static string FormatJournalDate(EmberCrpg.Domain.Core.GameTime time)
        {
            return "Year " + time.Year.ToString(CultureInfo.InvariantCulture)
                + " · Day " + time.DayOfYear.ToString(CultureInfo.InvariantCulture)
                + " · " + time.Hour.ToString("00", CultureInfo.InvariantCulture)
                + ":" + time.Minute.ToString("00", CultureInfo.InvariantCulture);
        }

        private static string BuildJournalBody(QuestId id, string title, string settlement, QuestState state)
        {
            if (id == QuestCatalog.ForgeIronIngotId)
            {
                if (state != null && state.IsComplete)
                    return "The forged ingot has been delivered. The first useful work now anchors your name in local memory.";
                if (state != null && state.IsTaskTriggered(0))
                    return "Return the forged iron ingot to the smith who trusted you with ore and fuel.";
                if (!string.IsNullOrWhiteSpace(settlement))
                    return "The forge at " + settlement + " needs iron worked into an ingot. Speak with a smith, take the materials, and prove you can shape something useful.";
            }

            if (state != null && state.IsComplete)
                return title + " is complete.";
            return title + " remains unresolved.";
        }

        private static string BuildChapterTitle(string settlement)
        {
            return string.IsNullOrWhiteSpace(settlement)
                ? "Chapter 1 · First Threads"
                : "Chapter 1 · " + settlement;
        }

        private readonly struct EntryProjection
        {
            public readonly long SortKey;
            public readonly JournalEntryRow Row;

            public EntryProjection(long sortKey, JournalEntryRow row)
            {
                SortKey = sortKey;
                Row = row;
            }
        }
    }
}
