#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Interaction.DeedStage;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Interaction
{
    /// <summary>FRP-49: what somebody of the house does in the first moment and why, who hears a cry, what is found the morning after, and
    /// how it is made good.</summary>
    public sealed class FirstReactionTests
    {
        private static (TownThing Window, HouseWall Wall) SideWindow(DomainSimulationAdapter adapter, int house)
        {
            var wall = HouseShape.Walls(adapter.Town.Plan.Buildings[house]).First(w => w.Gap == WallGap.Window && (w.Number == HouseShape.Left || w.Number == HouseShape.Right));
            return (TownThings.OfHouse(adapter.Town, house).Single(thing => thing.Id.Kind == FixtureKind.Window && thing.Id.Number == wall.Number), wall);
        }

        // Before the window, with somebody of the house on the other side of the glass or in bed, and nobody else near.
        private static ActorRecord AtTheWindow(DomainSimulationAdapter adapter, WorldState world, out int house, out TownThing window, bool night = false, bool somebodyIn = true)
        {
            house = Home(adapter, somebodyIn: somebodyIn);
            if (night) adapter.WaitHours(18); // two in the morning
            var home = Household.Of(world, adapter.Town, house);
            foreach (var other in world.Actors.Records.ToList()) if (other.Role != ActorRole.Player && (!somebodyIn || !home.Contains(other))) other.MoveTo(other.Position.Translate(400, 400));
            HouseWall wall;
            (window, wall) = SideWindow(adapter, house);
            adapter.StandAt(window.X + wall.OutX * 1.2f, window.Z + wall.OutZ * 1.2f);
            if (somebodyIn && !night) home[0].MoveTo(adapter.Town.CellAt(window.X - wall.OutX * 2f, window.Z - wall.OutZ * 2f));
            return home[0];
        }

        private static List<InteractionEvent> Of(WorldState world, ActorRecord who, string type) => world.NpcMemory.GetOrCreate(who.Id).Events.Where(known => known.EventType == type).ToList();
        private static AlarmRecord AlarmOf(WorldState world, ActorRecord who) => world.Alarms.Find(alarm => alarm.Person.Equals(who.Id));
        private static void Pass(DomainSimulationAdapter adapter, int minutes) { for (int i = 0; i < minutes; i++) adapter.AdvanceTick(adapter.TickIndex + 1); }
        private static List<string> Cries(WorldState world) => world.Events.Events.Select(evt => FirstReaction.Cried(evt, out _)).Where(cry => cry != null).ToList();

        private static void Disarm(WorldState world) => world.PlayerEquipment.Unequip(EquipmentSlot.Weapon);
        private static void Arm(WorldState world)
        {
            var sword = EmberCrpg.Simulation.Inventory.WorldItemCatalog.CreateWornIronSword(world.MintItem());
            world.PlayerInventory.TryAdd(sword);
            world.PlayerEquipment.Equip(EquipmentSlot.Weapon, sword.Id);
        }

        // Somebody of this town who takes strangers like that, alone at home with everybody else far away.
        private static ActorRecord Somebody(DomainSimulationAdapter adapter, WorldState world, bool standsUp, out int house)
        {
            var town = adapter.Town;
            var (index, person) = town.Plan.Homes().SelectMany(i => Household.Of(world, town, i).Select(who => (i, who))).First(row => Temper.StandsUp(world, row.who) == standsUp && row.who.Role != ActorRole.Guard);
            house = index;
            foreach (var other in world.Actors.Records.ToList()) if (other.Role != ActorRole.Player && other != person) other.MoveTo(other.Position.Translate(400, 400));
            person.MoveTo(person.Home);
            return person;
        }

        private static bool SeeEachOther(DomainSimulationAdapter adapter, WorldState world, ActorRecord person)
            => person.Position.ChebyshevDistanceTo(adapter.Hands.Cell) <= PlayerCrimeRules.SightCells && Sight.Clear(world.NavView, person.Position, adapter.Hands.Cell);

        [Test]
        public void TheChoice_FollowsFromWhatOneSees_FromWounds_Temper_AndTheWayOut()
        {
            foreach (bool sees in new[] { true, false })
                foreach (bool hurt in new[] { true, false })
                    foreach (bool armed in new[] { true, false })
                        foreach (bool standsUp in new[] { true, false })
                            foreach (bool way in new[] { true, false })
                            {
                                var (reaction, because) = FirstReaction.Choose(sees, hurt, armed, standsUp, way);
                                var expected = !sees ? hurt || !standsUp ? Reaction.Hides : Reaction.Looks : hurt || armed && !standsUp ? way ? Reaction.Flees : Reaction.Hides : Reaction.Warns;
                                Assert.That(reaction, Is.EqualTo(expected), $"sees {sees}, hurt {hurt}, armed {armed}, stands up {standsUp}, way out {way}");
                                Assert.That(because, Is.Not.Empty);
                            }
        }

        /// <summary>REACT-01: four places, four kinds of knowledge, and each of them only what its ears and eyes give.</summary>
        [TestCase("through the glass by day", true, true, false)]
        [TestCase("asleep at night", true, false, true)]
        [TestCase("behind stone, at the other end of the street", false, false, false)]
        [TestCase("nobody at home", false, false, false)]
        public void ABrokenWindow_IsKnown(string where, bool atHome, bool knowsWho, bool onlyHears)
        {
            var adapter = Begin(out var world);
            var person = AtTheWindow(adapter, world, out int house, out var window, night: where.StartsWith("asleep"), somebodyIn: atHome);
            if (where.StartsWith("behind")) person.MoveTo(adapter.Town.CellAt(window.X, window.Z).Translate(22, 0));
            Do(adapter, Deed.Break, window.Id);
            var known = world.Actors.Records.Where(actor => actor.Role != ActorRole.Player && world.NpcMemory.TryGet(actor.Id, out _)).ToList();
            var identify = known.Where(actor => Of(world, actor, PlayerCrimeRules.Seen).Any(seen => !seen.ActorSeen.IsEmpty)).ToList();
            var hear = known.Where(actor => Of(world, actor, PropertyCrimeRules.Heard).Any(noise => noise.SubjectId.StartsWith("glass"))).ToList(); // not the cry that came of it
            TestContext.WriteLine($"{where}: could name the one who did it {identify.Count}, only heard it {hear.Count}, startled {world.Alarms.Count} ({string.Join(", ", world.Alarms.Select(alarm => alarm.Reaction + ", " + alarm.Because))}), cries: {string.Join(" | ", Cries(world))}");
            Assert.That((identify.Contains(person), hear.Contains(person)), Is.EqualTo((knowsWho, onlyHears)));
            if (!atHome) Assert.That((identify.Count, hear.Count, world.Alarms.Count, Cries(world).Count), Is.EqualTo((0, 0, 0, 0)));
            else Assert.That(AlarmOf(world, person), Is.Not.Null, "with the same step");
            foreach (var noise in hear.SelectMany(actor => Of(world, actor, PropertyCrimeRules.Heard))) Assert.That((noise.ActorSeen.IsEmpty, noise.SubjectId.Contains(Player(world).Name)), Is.EqualTo((true, false)), "a sound has no name");
            var trace = world.Fixtures.Find(window.Id).Trace;
            Assert.That((trace.FoundAt, trace.By), Is.EqualTo((0L, Player(world).Id)), "what is left behind is there for whoever comes");
            Assert.That(world.PlayerBountyGold, Is.Zero, "nobody has told the watch yet");
        }

        /// <summary>REACT-02: the same person, the same window. What they do depends on what is before them.</summary>
        [TestCase("nobody is armed", Reaction.Warns)]
        [TestCase("the stranger is armed", Reaction.Flees)]
        [TestCase("they are hurt", Reaction.Flees)]
        [TestCase("they stand up to a blade", Reaction.Warns)]
        [TestCase("the door is shut to them", Reaction.Hides)]
        public void InTheirHouse_TheyWarn_Flee_OrHide(string how, Reaction expected)
        {
            var adapter = Begin(out var world);
            var person = Somebody(adapter, world, standsUp: how == "they stand up to a blade", out int house);
            if (how is "nobody is armed" or "they are hurt") Disarm(world); else Arm(world);
            if (how == "they are hurt") Hurt(person, person.Vitals.Health.Max / 3);
            // The two in one room: the player at the door or deep in it.
            var place = adapter.Town.Plan.Buildings[house];
            var door = Thing(adapter, house, FixtureKind.Door);
            var room = adapter.Town.Plan.Room(house);
            var deep = room.OrderByDescending(cell => Math.Pow(cell.X - door.X, 2) + Math.Pow(cell.Y - door.Z, 2)).First();
            bool shut = expected == Reaction.Hides;
            var mine = shut ? (X: door.X - place.DoorX * 1.1f, Z: door.Z - place.DoorZ * 1.1f) : (X: (float)deep.X, Z: (float)deep.Y);
            var theirs = shut ? deep : room.OrderBy(cell => Math.Abs(Math.Sqrt(Math.Pow(cell.X - door.X, 2) + Math.Pow(cell.Y - door.Z, 2)) - 2.0)).First();
            person.MoveTo(adapter.Town.CellAt(theirs.X, theirs.Y));
            adapter.StandAt(mine.X, mine.Z);
            Assert.That(adapter.Hands.House, Is.EqualTo(house));
            Assert.That(SeeEachOther(adapter, world, person), Is.True, "they stand in one room");
            FirstReaction.Minute(adapter.Hands);
            var alarm = AlarmOf(world, person);
            Assert.That(alarm, Is.Not.Null);
            TestContext.WriteLine($"{how}: {alarm.Reaction} because {alarm.Because}, first word “{Cries(world).First()}”, to {alarm.Goal.X - adapter.Town.Centre.X},{alarm.Goal.Y - adapter.Town.Centre.Y} from {theirs.X},{theirs.Y}, the stranger at {mine.X:0},{mine.Z:0}");
            Assert.That(alarm.Reaction, Is.EqualTo(expected));

            int gap = person.Position.ChebyshevDistanceTo(adapter.Hands.Cell), least = gap;
            var way = new List<GridPosition>();
            for (int minute = 0; minute < 12; minute++)
            {
                Pass(adapter, 1);
                if (way.Count == 0 || !way[way.Count - 1].Equals(person.Position)) way.Add(person.Position);
                Assert.That(((IWorldNavigability)world).IsWalkable(person.Position), Is.True, "through no wall");
                least = Math.Min(least, person.Position.ChebyshevDistanceTo(adapter.Hands.Cell));
            }
            TestContext.WriteLine("their way: " + string.Join(" ", way.Select(cell => $"{cell.X - adapter.Town.Centre.X},{cell.Y - adapter.Town.Centre.Y}")));
            if (expected == Reaction.Warns) Assert.That(least, Is.InRange(1, FirstReaction.SpeakingDistance), "near enough to speak");
            if (expected == Reaction.Flees) Assert.That((adapter.Town.HouseOf(way.First()) >= 0 || way.Count > 0, way.Any(cell => adapter.Town.HouseOf(cell) < 0)), Is.EqualTo((true, true)), "out of the house");
            if (expected == Reaction.Hides) Assert.That(least, Is.GreaterThanOrEqualTo(Math.Min(gap, 2)), "and never past the stranger");
        }

        /// <summary>A cry for help gets the watch on its way. It learns where, and neither who nor what.</summary>
        [Test]
        public void ACryForHelp_BringsAGuard_WhoKnowsOnlyWhereItCameFrom()
        {
            var adapter = Begin(out var world);
            var town = adapter.Town;
            var guard = Resident(adapter, world, NpcRole.Guard);
            var person = Somebody(adapter, world, standsUp: false, out int house);
            Arm(world);
            var door = Thing(adapter, house, FixtureKind.Door);
            var place = town.Plan.Buildings[house];
            guard.MoveTo(town.CellAt(door.X + place.DoorX * 9f, door.Z + place.DoorZ * 9f));
            world.Fixtures.Touch(door.Id).Open = true;
            var deep = town.Plan.Room(house).OrderByDescending(cell => Math.Pow(cell.X - door.X, 2) + Math.Pow(cell.Y - door.Z, 2)).First();
            adapter.StandAt(deep.X, deep.Y);
            person.MoveTo(town.CellAt(door.X - place.DoorX * 1.5f, door.Z - place.DoorZ * 1.5f));
            Assert.That(SeeEachOther(adapter, world, person), Is.True);
            FirstReaction.Minute(adapter.Hands);
            Assert.That(Cries(world).Single(), Does.StartWith("Help!"));
            Assert.That(AlarmOf(world, guard).Reaction, Is.EqualTo(Reaction.Answers));
            var heard = Of(world, guard, PropertyCrimeRules.Heard).Single();
            Assert.That((heard.ActorSeen.IsEmpty, heard.SubjectId, heard.Amount), Is.EqualTo((true, "somebody calling for help", 0)));

            // Saved in the middle of it, and opened again.
            adapter = Reload(adapter, out world);
            guard = world.Actors.Get(guard.Id);
            adapter.StandAt(deep.X, deep.Y);
            Assert.That(world.Alarms.Count, Is.EqualTo(2));
            int before = guard.Position.ChebyshevDistanceTo(town.CellAt(door.X, door.Z)), least = before;
            for (int minute = 0; minute < 15; minute++) { Pass(adapter, 1); least = Math.Min(least, guard.Position.ChebyshevDistanceTo(town.CellAt(door.X, door.Z))); }
            Assert.That(least, Is.LessThan(before).And.LessThanOrEqualTo(4), "he comes to where it was called");
            Assert.That(world.PlayerBountyGold, Is.Zero, "to be a stranger in a house with an open door is no crime anybody is fined for");
            Pass(adapter, 60);
            Assert.That(world.Alarms, Is.Empty, "and everybody calms down");
        }

        /// <summary>REACT-03: the player is gone, the keeper comes home, and finds what there is to find.</summary>
        [Test]
        public void GoneBeforeAnybodyCame_TheOwnerFindsTheDamage_ButNoName()
        {
            var adapter = Begin(out var world);
            AtTheWindow(adapter, world, out int house, out var window, somebodyIn: false);
            Do(adapter, Deed.Break, window.Id);
            var keeper = world.Actors.Get(world.Fixtures.Find(window.Id).Keeper);
            foreach (var other in world.Actors.Records.ToList()) if (other.Role != ActorRole.Player) other.MoveTo(other.Position.Translate(-400, -400)); // everybody comes back
            Travel(adapter, world, world.MainQuest.FinalDelveId); // a day away
            adapter = Reload(adapter, out world);
            Pass(adapter, 6 * 60);
            keeper = world.Actors.Get(keeper.Id);
            var found = Of(world, keeper, PropertyCrimeRules.Found);
            Assert.That(found.Count, Is.EqualTo(1));
            Assert.That((found[0].SubjectId, found[0].ActorSeen.IsEmpty), Is.EqualTo(("my window smashed", true)));
            Assert.That((world.PlayerBountyGold, world.NpcMemory.GetOrCreate(keeper.Id).Remembers(PlayerCrimeRules.Seen)), Is.EqualTo((0, false)), "no name and no fine");
            Assert.That(world.Events.Events.Count(evt => evt.Reason == PropertyCrimeRules.News), Is.EqualTo(1), "it is told once");
            Travel(adapter, world, adapter.StartingSettlement.Value);
            Assert.That(NpcLocalVoice.Recall(world, keeper.Id), Does.Contain("my window smashed").And.Contain("Nobody knows who it was"));
            // Thirty days: it is mended, the trace is gone and nothing has piled up.
            Pass(adapter, 30 * GameTime.MinutesPerDay);
            Assert.That((world.Fixtures.Find(window.Id)?.Trace, world.Fixtures.Find(window.Id)?.Damage ?? FixtureDamage.None, world.Alarms.Count), Is.EqualTo(((CrimeTrace)null, FixtureDamage.None, 0)));
            Assert.That(Of(world, keeper, PropertyCrimeRules.Found).Count, Is.LessThanOrEqualTo(1));
            Assert.That(world.NpcMemory.GetOrCreate(keeper.Id).Events.Count, Is.LessThanOrEqualTo(ActorMemory.MaxEvents));
        }

        /// <summary>REACT-04: owned up to, paid once, and nobody holds it against them afterwards.</summary>
        [Test]
        public void WhatWasTaken_IsBroughtBack_AndWhatWasBroken_IsPaidFor_Once()
        {
            var adapter = Begin(out var world);
            var person = AtTheWindow(adapter, world, out int house, out var window);
            Do(adapter, Deed.Break, window.Id);
            Assert.That(PlayerCrimeRules.Holds(world, person.Id), Is.True);
            var keeper = world.Actors.Get(world.Fixtures.Find(window.Id).Keeper);
            var comb = Give(world, "silver_comb", "Silver comb", owner: keeper.Id);
            var chest = TownThings.OfHouse(adapter.Town, house).First(thing => thing.Id.Kind == FixtureKind.Chest);
            var store = world.Fixtures.Touch(chest.Id);
            (store.Keeper, store.Contents, store.Missing) = (keeper.Id, new InventoryState(FixtureState.Room), "Silver comb");
            int combs = CountOf(world, "silver_comb"), reputation = world.PlayerReputation;
            world.PlayerGold = 14;

            string Pick(string start)
            {
                adapter.StandAt(keeper.Position.X - adapter.Town.Centre.X, keeper.Position.Y - adapter.Town.Centre.Y);
                var talk = adapter.GetDialogSource(keeper.Id);
                string topic = talk.GetTopics().FirstOrDefault(id => talk.GetTopicLabel(id).StartsWith(start));
                if (topic == null) { adapter.EndConversation(); return null; }
                talk.SelectTopic(topic);
                string line = talk.GetCurrentLine();
                adapter.EndConversation();
                return line;
            }

            TestContext.WriteLine(Pick("I broke your window."));
            Assert.That((world.PlayerGold, world.Fixtures.Find(window.Id).Damage), Is.EqualTo((14, FixtureDamage.Broken)), "too little is nothing");
            world.PlayerGold = 100;
            TestContext.WriteLine(Pick("I broke your window."));
            Assert.That((world.PlayerGold, world.Fixtures.Find(window.Id).Damage, world.Fixtures.Find(window.Id).Trace), Is.EqualTo((100 - PropertyCrimeRules.DamageFine, FixtureDamage.None, (CrimeTrace)null)));
            Assert.That(Pick("I broke your window."), Is.Null, "nobody pays twice");
            string thanks = Pick("This is yours. I took it.");
            TestContext.WriteLine(thanks);
            Assert.That(thanks, Does.Contain("silver comb"));
            Assert.That((CountOf(world, "silver_comb"), world.PlayerInventory.Items.Any(item => item.TemplateId == "silver_comb"), store.Missing), Is.EqualTo((combs, false, (string)null)), "one comb, and it is back");
            Assert.That(Pick("This is yours. I took it."), Is.Null);
            Assert.That(PlayerCrimeRules.Holds(world, person.Id), Is.False, "settled between the two of them");
            var guard = Resident(adapter, world, NpcRole.Guard);
            Assert.That(PlayerCrimeRules.FileReport(world, person, world.Time), Is.False, "and nobody carries it to the watch");
            Assert.That((world.PlayerBountyGold, world.PlayerReputation), Is.EqualTo((0, reputation)));
            adapter = Reload(adapter, out world);
            Assert.That((world.PlayerGold, CountOf(world, "silver_comb"), PlayerCrimeRules.Holds(world, person.Id)), Is.EqualTo((100 - PropertyCrimeRules.DamageFine, combs, false)));
            Pass(adapter, GameTime.MinutesPerDay);
            Assert.That(NpcLocalVoice.Recall(world, keeper.Id), Does.Contain("That took some courage"));
        }

        /// <summary>A chain of three: whoever saw it tells one, and that one tells a third no more than they were told.</summary>
        [Test]
        public void NewsOfIt_GrowsWithNobody()
        {
            var adapter = Begin(out var world);
            var witness = AtTheWindow(adapter, world, out _, out var window);
            Do(adapter, Deed.Break, window.Id);
            string deed = Of(world, witness, PlayerCrimeRules.Seen).Single().SubjectId;
            var second = Resident(adapter, world, NpcRole.Farmer);
            var third = Resident(adapter, world, NpcRole.Merchant);
            var spot = adapter.Town.Centre.Translate(200, 0);
            world.Alarms.Clear();
            foreach (var one in new[] { witness, second, third }) one.ApplyActionState(default);
            witness.MoveTo(spot); second.MoveTo(spot.Translate(1, 0)); third.MoveTo(spot.Translate(60, 0));
            NpcExchangeService.Exchange(world, world.Time);
            var told = Of(world, second, "heard_news");
            Assert.That(told.Count, Is.EqualTo(1));
            Assert.That(told[0].SubjectId, Does.Contain(deed));
            witness.MoveTo(spot.Translate(60, 60)); third.MoveTo(spot.Translate(2, 0));
            NpcExchangeService.Exchange(world, world.Time.AddMinutes(60));
            Assert.That(Of(world, third, "heard_news").Any(news => news.SubjectId.Contains(deed)), Is.False, "hearsay is not told on");
            Assert.That(PlayerCrimeRules.TryPending(world, second.Id, out _) || PlayerCrimeRules.TryPending(world, third.Id, out _), Is.False, "and nobody bears witness who was only told");
        }
    }
}
#endif
