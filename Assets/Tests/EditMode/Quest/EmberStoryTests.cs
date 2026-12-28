#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Overland;
using EmberCrpg.Simulation.World;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Quest
{
    /// <summary>FRP-38, PATH-02 to 05, through the live adapter: a large world played to its end, games from before mended, and
    /// one count of days on every page.</summary>
    public sealed class EmberStoryTests
    {
        internal const uint OwnersWorld = 703503887u;
        private const uint NoDelveInReach = unchecked(28u * 2654435761u);

        [TearDown]
        public void TearDown() => RuntimeMainQuestMirror.FinaleRequested = false;

        internal static DomainSimulationAdapter Large(out WorldState world, uint seed = OwnersWorld, string classId = "diplomat")
        {
            world = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(world);
            adapter.SeedWorld(seed == OwnersWorld ? "heroic" : "steam", seed == OwnersWorld ? "pilgrimage" : "survival", "tavern", seed);
            adapter.ApplyCharacterCreation(new EmberWorldGenIntent("heroic", "pilgrimage", "tavern", "Cinder Vey", classId, "the_kiln",
                "neutral_good", "court", new[] { "athletics", "deception", "history" },
                new[] { "MIG=15", "AGI=11", "END=13", "MND=6", "INS=16", "PRE=8" }, seed, 82,
                new[] { "a", "b", "c", "a", "a", "b", "b", "b", "a", "b" }, "{}"));
            adapter.BeginPersonalStory();
            adapter.AdvanceTick(0);
            return adapter;
        }

        // The tracker, the list of the map and the plan of the journey say the same about the same place at the same minute.
        private static void AssertOneCountOfDays(DomainSimulationAdapter adapter, WorldState world)
        {
            foreach (var row in new[] { adapter.ReadQuestGuidance(), adapter.ReadSideGuidance() })
            {
                if (!row.HasTarget || row.Place == 0UL) continue;
                var plan = adapter.PlanJourney(row.Place);
                Assert.That(plan.Found, Is.True, plan.Refusal);
                Assert.That((adapter.MinutesToPlaces()[row.Place], row.DistanceTiles), Is.EqualTo((plan.Minutes, plan.Days)), row.Line);
                Assert.That(row.Line, Does.Contain(NameOf(world, row.Place)).And.Contain(plan.Days == 1 ? "one day" : plan.Days + " days"));
            }
        }

        [Test]
        public void ALargeWorld_IsPlayedFromItsFirstPage_ToTheWarden_AndHome()
        {
            var adapter = Large(out var world);
            ulong home = adapter.CurrentSettlementKey;
            var first = adapter.ReadQuestGuidance();
            Assert.That(DomainSimulationAdapter.OpeningHook, Does.Contain(first.TargetName).And.Contain("has them read"), "the first page says why, what and where");
            Assert.That(DomainSimulationAdapter.OpeningHook, Does.Not.Contain(NameOf(world, world.MainQuest.FinalDelveId)).And.Not.Contain("Warden"), "and keeps the rest");
            var smith = adapter.ReadSideGuidance();
            Assert.That((smith.Unit, smith.Place), Is.EqualTo(("m", 0UL)), "three smiths live in this very town: " + smith.Line);

            for (int piece = 1; piece <= 3; piece++)
            {
                var row = adapter.ReadQuestGuidance();
                TestContext.WriteLine($"day {world.Time.TotalMinutes / 1440 + 1}: {row.Step} · {row.TargetName} · {row.DistanceTiles} · {row.Direction} | {row.Line}");
                Assert.That(row.Step, Is.EqualTo($"Recover inscription {piece}/3"));
                Assert.That(((IJournalSource)adapter).GetChapters()[0].Entries[0].Body, Does.Contain(row.Line).And.Contain($"You have {piece - 1}."), "the journal says what the tracker says");
                AssertOneCountOfDays(adapter, world);
                Travel(adapter, world, row.Place);
                Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(row.Place), "one arrives where one was sent");
                Assert.That(adapter.ReadQuestGuidance().Line, Does.Contain("chest"));
                adapter.LootDungeonChest();
                adapter.LootDungeonChest();
                Assert.That(world.MainQuest.InscriptionsFound, Is.EqualTo(piece), "one piece in each ruin");
                if (row.Place == world.MainQuest.FinalDelveId) KillEverybodyHere(adapter, world); // as the owner did, long before the copper was read
                adapter = Reload(adapter, out world);
            }
            var fallen = Lairs(world);
            Assert.That(fallen.Count > 1 && fallen.All(foe => !foe.IsAlive), Is.True, "whoever was killed there stays dead in the first two acts");

            Assert.That(world.PlayerInventory.Items.Where(item => item.TemplateId == EmberCrpg.Simulation.Inventory.WorldItemCatalog.WornIronSwordTemplateId)
                .Select(item => item.Id).Distinct().Count(), Is.EqualTo(3), "three ruins, three swords, three numbers (ITEM-02)");
            Assert.That(world.MainQuest.Act, Is.EqualTo(2));
            var way = adapter.ReadQuestGuidance();
            Assert.That(way.Step, Is.EqualTo("Read the inscription"));
            AssertOneCountOfDays(adapter, world);
            Travel(adapter, world, way.Place);
            var reader = adapter.ReadQuestGuidance();
            Assert.That((reader.Unit, reader.Place), Is.EqualTo(("m", 0UL)), reader.Line);
            Assert.That(way.TargetName, Does.StartWith(reader.TargetName), "nobody else than who was named");
            var body = Residents.BodyOf(world.NpcSeeds.First(npc => npc.Name == reader.TargetName && npc.Home.Value == adapter.CurrentSettlementKey).Id);
            var talk = adapter.GetDialogSource(body);
            talk.SelectTopic(Option(talk, "Will you read this copper inscription?"));
            Assert.That(world.MainQuest.Act, Is.EqualTo(3), talk.GetCurrentLine());
            Assert.That(talk.GetCurrentLine(), Does.Contain("has risen again"), "why somebody who was struck down waits there once more");
            foreach (string asked in new[] { "what embers", "Who is this warden?" }) // the owner asked, and nobody knew
            {
                talk.AskFreeText(asked);
                Assert.That(talk.GetCurrentLine(), Does.Contain("the old fire under the world").And.Contain(NameOf(world, world.MainQuest.FinalDelveId)), asked);
            }
            Assert.That(Option(talk, "What did the copper say about the ember?"), Is.Not.Null);
            adapter.EndConversation();

            var last = adapter.ReadQuestGuidance();
            Assert.That((last.Step, last.Place), Is.EqualTo(("Face the Warden", world.MainQuest.FinalDelveId)));
            AssertOneCountOfDays(adapter, world);
            Travel(adapter, world, last.Place);
            adapter.TickHostileAi(1f);
            Assert.That(world.MainQuest.Act, Is.EqualTo(3), "to arrive is no victory");

            // A game that was saved with a Warden that fell too early: it is mended when it is opened, once.
            KillEverybodyHere(adapter, world);
            adapter = Reload(adapter, out world);
            adapter.TickHostileAi(1f);
            Assert.That((world.MainQuest.Act, Lairs(world).Exists(foe => foe.Name.StartsWith("Warden"))), Is.EqualTo((3, false)), "not won by the dead of another day");
            Assert.That(Lairs(world).Select(foe => foe.IsAlive), Has.None.True.And.Not.Empty, "whoever else was killed there stays dead");
            int told = world.MainQuest.Story.Count(entry => entry.Text.Contains("has risen again."));
            adapter = Reload(adapter, out world);
            Assert.That((told, world.MainQuest.Story.Count(entry => entry.Text.Contains("has risen again."))), Is.EqualTo((2, 2)), "by the reader and by the journal");
            StoryJourneyTests.FellTheWarden(adapter, world);
            Assert.That(adapter.ReadQuestGuidance().HasTarget, Is.False);
            Assert.That(((IJournalSource)adapter).GetChapters()[0].Entries[0].Status, Is.EqualTo(JournalEntryStatus.Completed));
            Travel(adapter, world, home);
            Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(home));
            TestContext.WriteLine($"home on day {world.Time.TotalMinutes / 1440 + 1} with {world.PlayerGold} gold");
        }

        private static List<ActorRecord> Lairs(WorldState world) => world.Actors.Records.Where(a => a.Role == ActorRole.Enemy
            && Residents.SeedOf(world, a.Id) is { } seed && seed.Home.Value == world.MainQuest.FinalDelveId).ToList();

        // Everybody the scene puts there, the Warden too, without a word to the story.
        private static void KillEverybodyHere(DomainSimulationAdapter adapter, WorldState world)
        {
            var ground = EnterTheDelve(adapter, world);
            var (x, z) = ground.ToTown(ground.Warden);
            adapter.EnsureDungeonDwellers(System.Array.Empty<UnityEngine.Vector3>(), new UnityEngine.Vector3(x, 0f, z));
            Assert.That(Lairs(world).Any(foe => foe.IsAlive && foe.Name.StartsWith("Warden of")), Is.True);
            foreach (var foe in Lairs(world)) Hurt(foe, 0);
        }

        // As the version before wrote it down: three inhabited places for delves and not a word about them.
        private static string OlderSave(uint seed, System.Action<WorldState> meanwhile = null)
        {
            var adapter = Large(out var world, seed);
            world.MainQuest.Delves.Clear();
            world.MainQuest.Ferries.Clear();
            var land = adapter.GeneratedWorld.Geography;
            world.Overland = OverlandWorldgen.Generate(adapter.GeneratedWorld, new OverlandParameters(land.Width, land.Height), OverlandMap.GrownTowns);
            world.TownFacts = new List<TownFacts>(world.Overland.Facts);
            var delves = Delves(world);
            world.MainQuest.Configure(delves.Count, delves.Last().Id.Value);
            meanwhile?.Invoke(world);
            string json = adapter.ExportStateJson();
            json = Regex.Replace(json, "\"mainQuest(?:Delves|Ferries)\"\\s*:\\s*\\[[^\\]]*\\],?", string.Empty);
            return Regex.Replace(json, "\"schemaVersion\"\\s*:\\s*\\d+", "\"schemaVersion\": 5");
        }

        private static List<OverlandSettlement> Delves(WorldState world) => world.Overland.Settlements.Where(place => place.Kind == SettlementKind.Dungeon).ToList();

        private static DomainSimulationAdapter Open(string save, out WorldState world)
        {
            world = new WorldFactory().Create(roomSeed: 7);
            var adapter = new DomainSimulationAdapter(world);
            adapter.RestoreStateJson(save);
            adapter.AdvanceTick(0);
            return adapter;
        }

        [TestCase(OwnersWorld, 1)]
        [TestCase(NoDelveInReach, 3)]
        public void AGameFromBefore_GetsABoat_AndCanBeFinished(uint seed, int shut)
        {
            string save = OlderSave(seed);
            var adapter = Open(save, out var world);
            ulong home = adapter.CurrentSettlementKey;
            Assert.That(world.MainQuest.Ferries.Count, Is.InRange(1, shut), "as few boats as it takes");
            var told = world.MainQuest.Story.Where(entry => entry.Text.StartsWith("A boatman")).Select(entry => entry.Text).ToList();
            TestContext.WriteLine(string.Join("\n", told));
            Assert.That(told.Count, Is.EqualTo(world.MainQuest.Ferries.Count));
            Assert.That((world.MainQuest.Act, world.MainQuest.InscriptionsFound, world.PlayerGold), Is.EqualTo((1, 0, 240)), "nothing is found, paid or finished by it");
            foreach (var delve in Delves(world)) Assert.That(adapter.PlanJourney(delve.Id.Value).Found, Is.True, delve.Name + " " + adapter.PlanJourney(delve.Id.Value).Refusal);
            AssertOneCountOfDays(adapter, world);

            // Opened three times, and saved in between: the same boats.
            string boats = string.Join("|", world.MainQuest.Ferries.Select(boat => $"{boat.FromX},{boat.FromY},{boat.ToX},{boat.ToY}"));
            for (int load = 0; load < 3; load++)
            {
                adapter = load == 0 ? Open(save, out world) : Reload(adapter, out world);
                Assert.That(string.Join("|", world.MainQuest.Ferries.Select(boat => $"{boat.FromX},{boat.FromY},{boat.ToX},{boat.ToY}")), Is.EqualTo(boats));
                Assert.That(world.MainQuest.Story.Count(entry => entry.Text.StartsWith("A boatman")), Is.EqualTo(told.Count));
            }

            // To the delve nobody could reach, and back with an empty purse.
            var over = Delves(world).Select(delve => (delve, Plan: adapter.PlanJourney(delve.Id.Value))).Where(way => way.Plan.Fare > 0).OrderBy(way => way.Plan.Fare).First();
            int gold = world.PlayerGold;
            Travel(adapter, world, over.delve.Id.Value);
            Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(over.delve.Id.Value));
            Assert.That(gold - world.PlayerGold, Is.EqualTo(over.Plan.Fare).Within(0));
            adapter.LootDungeonChest();
            Assert.That(world.MainQuest.InscriptionsFound, Is.EqualTo(1));
            world.PlayerGold = 0; // the boat is paid for both ways, and whatever ships come after it take hands instead of gold
            Assert.That(adapter.TryBeginTravel(home, out _, out var road, working: true), Is.True, road);
            while (adapter.AdvanceTravelStep() || adapter.PassBy()) { }
            adapter.ArriveAtDestination();
            Assert.That((adapter.CurrentSettlementKey, world.PlayerGold), Is.EqualTo((home, 0)));
        }

        [Test]
        public void AnEmptyPurse_KeepsNobodyOnAShore()
        {
            var adapter = Open(OlderSave(OwnersWorld), out var world);
            ulong goal = Delves(world)[0].Id.Value; // behind five ships
            var paid = adapter.PlanJourney(goal);
            world.PlayerGold = 3;
            Assert.That(adapter.TryBeginTravel(goal, out _, out var refusal), Is.False);
            Assert.That(refusal, Does.Contain($"{paid.Fare} gold").And.Contain("work for it"), "short of gold is another thing than no way at all");
            Assert.That(world.Journey, Is.Null);
            Assert.That(adapter.TryBeginTravel(goal, out int days, out var road, working: true), Is.True, road);
            Assert.That(days, Is.EqualTo(paid.Days + 3 * paid.Boardings), "work costs days instead");
            while (adapter.AdvanceTravelStep() || adapter.PassBy()) { }
            adapter.ArriveAtDestination();
            Assert.That((adapter.CurrentSettlementKey, world.PlayerGold), Is.EqualTo((goal, 3)));
        }

        [Test]
        public void EveryStageOfAGameFromBefore_IsOpenedAsItWas()
        {
            foreach (var (name, boats, stage) in new (string, int, System.Action<WorldState>)[]
            {
                ("the beginning", 1, _ => { }),
                ("two pieces", 1, world => world.MainQuest.ClaimedDelveIds.AddRange(Delves(world).Take(2).Select(delve => delve.Id.Value))),
                ("the reader", 1, world => { world.MainQuest.ClaimedDelveIds.AddRange(Delves(world).Select(delve => delve.Id.Value)); world.MainQuest.Act = 2; }),
                ("before the last fight", 1, world => { world.MainQuest.ClaimedDelveIds.AddRange(Delves(world).Select(delve => delve.Id.Value)); world.MainQuest.Act = 3; }),
                ("the end", 0, world => { world.MainQuest.ClaimedDelveIds.AddRange(Delves(world).Select(delve => delve.Id.Value)); world.MainQuest.Act = 4; }),
            })
            {
                string before = null;
                string save = OlderSave(OwnersWorld, world => { stage(world); before = Stands(world); });
                var adapter = Open(save, out var opened);
                Assert.That(Stands(opened), Is.EqualTo(before), name);
                Assert.That(opened.MainQuest.Ferries.Count, Is.EqualTo(boats), name);
                TestContext.WriteLine($"{name}: {adapter.ReadQuestGuidance().Line}");
            }

            string Stands(WorldState world) => string.Join("|", world.MainQuest.Act, string.Join(",", world.MainQuest.ClaimedDelveIds), world.MainQuest.FinalDelveId, world.MainQuest.RequiredInscriptions,
                world.PlayerGold, world.PlayerXp, world.Time.TotalMinutes, string.Join(",", Delves(world).Select(delve => delve.Id.Value + delve.Name + delve.TilePosition)));
        }

        [Test]
        public void APaidPassage_AndACamp_OfAGameFromBefore_GoOn()
        {
            var adapter = Open(OlderSave(OwnersWorld), out var world);
            // The boat is there now. Before, one could have been on any other ship: the first delve lies behind five of them.
            ulong goal = Delves(world)[0].Id.Value;
            Assert.That(adapter.TryBeginTravel(goal, out _, out var road), Is.True, road);
            while (world.Journey is { OnBoard: false }) if (!adapter.AdvanceTravelStep()) adapter.PassBy();
            Assert.That(adapter.HaltJourney(), Is.True);
            int gold = world.PlayerGold;
            var spot = adapter.PlayerSpot;
            string at = Regex.Replace(Regex.Replace(adapter.ExportStateJson(), "\"mainQuestFerries\"\\s*:\\s*\\[[^\\]]*\\],?", string.Empty), "\"schemaVersion\"\\s*:\\s*\\d+", "\"schemaVersion\": 5");
            adapter = Open(at, out world);
            Assert.That((world.Journey?.OnBoard, world.PlayerGold, world.MainQuest.Ferries.Count), Is.EqualTo(((bool?)true, gold, 1)), "at sea, and the boat for later is found from the next quay");
            Assert.That(adapter.PlayerSpot.MetresTo(spot, world.Overland), Is.LessThan(1.1));
            Assert.That(adapter.TryResumeJourney(out road), Is.True, road);
            int passage = world.Journey.PaidLeg;
            while (world.Journey is { OnBoard: true } && world.Journey.PaidLeg == passage)
            {
                Assert.That(world.PlayerGold, Is.EqualTo(gold), "a passage is paid once");
                if (!adapter.AdvanceTravelStep()) adapter.PassBy();
            }
            while (world.Journey is { } on && on.Now?.Kind == WayKind.Ship) if (!adapter.AdvanceTravelStep()) adapter.PassBy();
            for (int i = 0; i < 40; i++) if (!adapter.AdvanceTravelStep()) adapter.PassBy();
            Assert.That(adapter.HaltJourney() && adapter.MakeCamp(out road), Is.True, road);
            adapter = Reload(adapter, out world);
            Assert.That((world.Camp.HasValue, world.MainQuest.Ferries.Count), Is.EqualTo((true, 1)));
        }
    }
}
#endif
