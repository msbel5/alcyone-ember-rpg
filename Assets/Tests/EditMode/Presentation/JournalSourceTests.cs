#if UNITY_EDITOR
using EmberCrpg.Data.Quests;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Simulation.World;
using NUnit.Framework;

namespace EmberCrpg.Tests.EditMode.Presentation
{
    public sealed class JournalSourceTests
    {
        [Test]
        public void OpeningIsSavedOnceAndOldWorldEventsArePagedWithoutLiveSecrets()
        {
            var world = new WorldFactory().Create(roomSeed: 1);
            world.OpeningHistory = new[] { "The first river", "The second age" };
            for (int year = 1; year <= 7; year++)
                world.Chronicle.Add(new Domain.Worldgen.WorldHistoryEvent(year, Domain.Worldgen.WorldHistoryKind.Famine, "Home", "Harvest " + year));
            world.Chronicle.Add(new Domain.Worldgen.WorldHistoryEvent(8, Domain.Worldgen.WorldHistoryKind.FigureAssassinated, "Secret", "Hidden actor"));
            var saved = EmberCrpg.Data.Save.WorldSaveMapper.ToData(world);
            var restored = EmberCrpg.Data.Save.WorldSaveMapper.ToWorld(saved, new WorldFactory().Create(roomSeed: 1));
            var history = new EmberCrpg.Presentation.Ember.UI.InGame.Screens.HistoryPages(new DomainSimulationAdapter(restored));
            history.Local = false;
            history.Filter();
            Assert.That(history.Count, Is.EqualTo(7));
            StringAssert.Contains("Harvest 7", string.Join(" ", history.Lines()));
            history.Turn(true);
            Assert.That(history.Offset, Is.EqualTo(5));
            history.Opening = true;
            history.Filter();
            Assert.That(string.Join("/", history.Lines()), Is.EqualTo("The first river/The second age"));
        }

        [Test]
        public void UnavailableAdapter_DoesNotFabricateJournalChapter()
        {
            var adapter = new UnavailableSimulationAdapter();

            var chapters = ((IJournalSource)adapter).GetChapters();

            Assert.That(chapters, Is.Empty);
        }

        [Test]
        public void DomainAdapter_ProjectsSeededQuestIntoJournal()
        {
            var world = new WorldFactory().Create(roomSeed: 1);
            world.Quests.Add(QuestCatalog.ForgeIronIngotId, new QuestState(1, new GameTime(90)));
            var adapter = new DomainSimulationAdapter(world);

            var chapters = ((IJournalSource)adapter).GetChapters();

            Assert.That(chapters.Count, Is.EqualTo(1));
            Assert.That(chapters[0].Entries.Count, Is.EqualTo(1));
            Assert.That(chapters[0].Entries[0].Title, Is.EqualTo("Forge an Iron Ingot"));
            StringAssert.Contains("Year 1", chapters[0].Entries[0].DateLabel);
            Assert.That(chapters[0].Entries[0].Status, Is.EqualTo(JournalEntryStatus.Active));
        }

        [Test]
        public void DomainAdapter_UsesStartingSettlementHookWhenWorldIsSeeded()
        {
            var world = new WorldFactory().Create(roomSeed: 1);
            var adapter = new DomainSimulationAdapter(world);

            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            world.Quests.Add(QuestCatalog.ForgeIronIngotId, new QuestState(1, world.Time));
            var chapters = ((IJournalSource)adapter).GetChapters();

            Assert.That(chapters, Is.Not.Empty);
            Assert.That(chapters[0].Entries, Is.Not.Empty);
            Assert.That(chapters[0].Title, Is.EqualTo("The Ember"), "the story comes first, whatever else was taken on");
            StringAssert.Contains(adapter.StartingSettlementName, chapters[1].Entries[0].Body);
        }

        // FRP-15: the journal keeps what was learned in order. The narrator's last sentence must not replace it.
        [Test]
        public void ShortAdventure_ListsTheStoryInOrder_AndIgnoresTheNarratorsLastLine()
        {
            var world = new WorldFactory().Create(roomSeed: 1);
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld("grim", "survival", "crossroads", 7u);
            world.IsShortAdventure = true;
            world.MainQuest.Story.Add(new StoryEntry { Minutes = 480, Text = "Mira told you about the caravan." });
            world.MainQuest.Story.Add(new StoryEntry { Minutes = 1980, Text = "You found the copper roll." });
            world.LastNarrative = "The wind carries a sound like breathing.";

            var chapters = ((IJournalSource)adapter).GetChapters();

            Assert.That(chapters.Count, Is.EqualTo(1));
            var rows = chapters[0].Entries;
            Assert.That(rows.Count, Is.EqualTo(3));
            Assert.That(rows[0].Status, Is.EqualTo(JournalEntryStatus.Active));
            StringAssert.Contains("Next:", rows[0].Body);
            Assert.That(rows[1].Body, Is.EqualTo("Mira told you about the caravan."));
            StringAssert.Contains("Day 1", rows[1].DateLabel);
            Assert.That(rows[2].Body, Is.EqualTo("You found the copper roll."));
            StringAssert.Contains("Day 2", rows[2].DateLabel);
            foreach (var row in rows) StringAssert.DoesNotContain("breathing", row.Body);
        }
    }
}
#endif
