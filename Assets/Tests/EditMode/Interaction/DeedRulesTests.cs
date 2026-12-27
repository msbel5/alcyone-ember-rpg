#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Interaction.DeedStage;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Interaction
{
    /// <summary>FRP-33 ACT3-03, 04 and 05: doors, windows, chests and seats, with whoever is there to see it.</summary>
    public sealed class DeedRulesTests
    {
        [Test]
        public void EveryThingOfATown_HasOneAddress_AndKeepsIt([Values(7u, 11u, 1364u, 1707u, 2453608692u)] uint seed)
        {
            var adapter = Begin(out var world, seed: seed);
            foreach (var settlement in world.Overland.Settlements.Take(6))
            {
                TownScene Town() => new TownScene(TownPlan.At(world.Overland, settlement.TilePosition), settlement.Id, default);
                List<FixtureId> Ids(TownScene town) => TownThings.OfSquare(town).Concat(Enumerable.Range(0, town.Plan.Buildings.Count).SelectMany(i => TownThings.OfHouse(town, i))).Select(thing => thing.Id).ToList();
                var ids = Ids(Town());
                Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count), settlement.Name);
                Assert.That(Ids(Town()), Is.EqualTo(ids));
                foreach (var id in ids) Assert.That(TownThings.TryFind(Town(), id, out var thing) && thing.Id.Equals(id), Is.True, id.ToString());
            }
        }

        [Test]
        public void AStrangersDoor_KnockAskComeIn()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: true);
            var door = AtTheDoor(adapter, house);
            Assert.That(adapter.OfferOf(door.Id).Prompt, Is.EqualTo("Knock on a stranger's door"));
            Assert.That(Do(adapter, Deed.AskIn, door.Id).Reason, Is.EqualTo("nobody"), "nobody has come yet");

            Assert.That(Do(adapter, Deed.Knock, door.Id).Reason, Is.EqualTo("answered"));
            Assert.That(adapter.OfferOf(door.Id).Prompt, Is.EqualTo("Ask to come in"));
            var host = Household.Awake(world, adapter.Town, house, out _);
            world.NpcMemory.GetOrCreate(host.Id).MarkDialogueSeen("met_player"); // somebody one has met lets one in without dice
            var asked = Do(adapter, Deed.AskIn, door.Id);
            Assert.That(asked.Done && asked.Crime == CrimeOutcome.NoCrime, Is.True, asked.Text);
            Assert.That(asked.Text, Does.Contain(host.Name).And.Not.Contain("d100"));
            Assert.That(world.Fixtures.Find(door.Id).Open, Is.True);
            Assert.That(world.HousePermits.Single().GivenBy, Is.EqualTo(host.Id));
        }

        [Test]
        public void NobodyIn_NobodyAnswers_AndTheDoorIsLocked()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: false);
            var door = AtTheDoor(adapter, house);
            Assert.That(Do(adapter, Deed.Knock, door.Id).Reason, Is.EqualTo("no_answer"));
            Assert.That(Do(adapter, Deed.Open, door.Id).Reason, Is.EqualTo("locked"));
            Assert.That(Do(adapter, Deed.Pick, door.Id).Reason, Is.EqualTo("no_tool"));
            Assert.That(Do(adapter, Deed.Unlock, door.Id).Reason, Is.EqualTo("no_key"));
            Give(world, "house_key/1", "House Key");
            Assert.That(Do(adapter, Deed.Unlock, door.Id).Reason, Is.EqualTo("wrong_key"));
            Assert.That(world.Fixtures.Find(door.Id)?.Open ?? false, Is.False);
            Assert.That(world.PlayerBountyGold, Is.Zero);
        }

        // The dice of a warrior against this very door are thrown once, whatever is said and however often it is loaded.
        [Test]
        public void AForcedDoor_IsOneRoll_ForOneSituation()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: false);
            SendEverybodyAway(adapter);
            var door = AtTheDoor(adapter, house);
            var before = adapter.Do(new DeedCommand(Deed.Force, door.Id));
            Assert.That(before.Reason, Is.EqualTo("consent"), "the odds and the crime are told first");
            Assert.That(before.Text, Does.Contain("% chance").And.Contain("crime"));
            Assert.That(world.Fixtures.Find(door.Id), Is.Null, "and nothing has happened");

            var again = Reload(adapter, out var otherWorld);
            var first = Do(adapter, Deed.Force, door.Id);
            AtTheDoor(again, house);
            Assert.That(Do(again, Deed.Force, door.Id).Text, Is.EqualTo(first.Text), "loading brings no new luck");
            Assert.That(first.Text, Does.Match(@"\[athletics · MIG · d100 \d+ vs \d+ · (success|failure)\]"));
            if (first.Reason == "failed")
                Assert.That(Do(adapter, Deed.Force, door.Id).Reason, Is.EqualTo("tried"));
            else
                Assert.That(world.Fixtures.Find(door.Id).Damage, Is.EqualTo(FixtureDamage.LockBroken));
        }

        [Test]
        public void ABreakIn_Seen_Heard_AndNeither_LeavesThreeDifferentTowns()
        {
            CrimeOutcome Force(int where, out WorldState world, out DomainSimulationAdapter adapter, out ActorRecord other)
            {
                adapter = Begin(out world);
                int house = Home(adapter, somebodyIn: false);
                SendEverybodyAway(adapter);
                var door = AtTheDoor(adapter, house);
                other = Resident(adapter, world, NpcRole.Farmer);
                var place = adapter.Town.Plan.Buildings[house];
                var street = adapter.Town.CellAt(door.X + place.DoorX * 5f, door.Z + place.DoorZ * 5f);
                if (where == 1) other.MoveTo(street);
                else if (where == 2) other.MoveTo(adapter.Town.CellAt(place.OriginX * 2f - door.X - place.DoorX * 1.4f, place.OriginZ * 2f - door.Z - place.DoorZ * 1.4f)); // behind the house
                return Do(adapter, Deed.Force, door.Id).Crime;
            }

            Assert.That(Force(1, out var seenWorld, out _, out var witness), Is.EqualTo(CrimeOutcome.Seen));
            var saw = seenWorld.NpcMemory.GetOrCreate(witness.Id).Events.Single(e => e.EventType == PlayerCrimeRules.Seen);
            Assert.That(saw.ActorSeen, Is.EqualTo(Player(seenWorld).Id));
            Assert.That(PlayerCrimeRules.TryPending(seenWorld, witness.Id, out _), Is.True, "they will tell the watch");

            Assert.That(Force(2, out var heardWorld, out var heardGame, out var listener), Is.EqualTo(CrimeOutcome.Unseen));
            var memory = heardWorld.NpcMemory.GetOrCreate(listener.Id);
            var noise = memory.Events.Single(e => e.EventType == PropertyCrimeRules.Heard);
            Assert.That(noise.ActorSeen.IsEmpty, Is.True, "a sound has no face");
            Assert.That(PlayerCrimeRules.TryPending(heardWorld, listener.Id, out _), Is.False);
            Assert.That(PlayerCrimeRules.Holds(heardWorld, listener.Id), Is.False);
            var later = Reload(heardGame, out var laterWorld);
            Assert.That(laterWorld.NpcMemory.GetOrCreate(listener.Id).Events.Single(e => e.EventType == PropertyCrimeRules.Heard).ActorSeen.IsEmpty, Is.True, "nor after loading");

            Assert.That(Force(0, out var quietWorld, out _, out var far), Is.EqualTo(CrimeOutcome.Unseen));
            Assert.That(quietWorld.NpcMemory.GetOrCreate(far.Id).Events.Any(e => e.EventType == PropertyCrimeRules.Heard || e.EventType == PlayerCrimeRules.Seen), Is.False);
            Assert.That((seenWorld.PlayerBountyGold, heardWorld.PlayerBountyGold, quietWorld.PlayerBountyGold), Is.EqualTo((0, 0, 0)), "nobody has told the watch yet");
        }

        [Test]
        public void ANoise_GetsTheSleepersUp()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: true);
            adapter.WaitHours(18); // two in the morning
            var sleeper = Household.Of(world, adapter.Town, house).First(person => person.ActionState.CurrentAction == ActorActionType.Sleep);
            var door = AtTheDoor(adapter, house);
            Assert.That(Do(adapter, Deed.Knock, door.Id).Reason, Is.EqualTo("no_answer"));
            Do(adapter, Deed.Force, door.Id);
            Assert.That(world.NpcMemory.GetOrCreate(sleeper.Id).Remembers(PropertyCrimeRules.Heard), Is.True);
            for (int i = 0; i < 3; i++) adapter.AdvanceTick(adapter.TickIndex + 1);
            Assert.That(sleeper.ActionState.CurrentAction, Is.Not.EqualTo(ActorActionType.Sleep));
        }

        // The owner broke a window and a door with people at home and heard no more of it (27 December).
        [TestCase(true, 0)]
        [TestCase(false, 11)]
        [TestCase(false, 40)]
        public void ABrokenWindow_IsSeenByWhoeverLooksThroughIt_AndByTheStreet(bool inside, int metres)
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: false);
            SendEverybodyAway(adapter);
            var (window, wall) = SideWindow(adapter, house);
            adapter.StandAt(window.X + wall.OutX * 1.2f, window.Z + wall.OutZ * 1.2f);
            var town = adapter.Town;
            var witness = Household.Of(world, town, house)[0];
            var culprit = town.CellAt(window.X + wall.OutX * 1.2f, window.Z + wall.OutZ * 1.2f);
            var seat = inside ? town.CellAt(window.X - wall.OutX * 2f, window.Z - wall.OutZ * 2f) // at home, two steps behind the glass
                : AlongTheStreet(world, town, culprit, metres);
            witness.MoveTo(seat);
            Assert.That(Do(adapter, Deed.Break, window.Id).Crime, Is.EqualTo(metres > 12 ? CrimeOutcome.Unseen : CrimeOutcome.Seen));
            if (metres > 12) return;
            Assert.That(PlayerCrimeRules.TryPending(world, witness.Id, out var crime), Is.True, "with the face, so the watch will hear of it");
            Assert.That(crime.SubjectId, Does.StartWith("smash"));
            Assert.That(world.NpcMemory.GetOrCreate(witness.Id).Remembers(PropertyCrimeRules.Heard), Is.False, "nobody who saw it wonders who it was");
        }

        private static (TownThing Window, HouseWall Wall) SideWindow(DomainSimulationAdapter adapter, int house)
        {
            var wall = HouseShape.Walls(adapter.Town.Plan.Buildings[house]).First(w => w.Gap == WallGap.Window && (w.Number == HouseShape.Left || w.Number == HouseShape.Right));
            return (TownThings.OfHouse(adapter.Town, house).Single(thing => thing.Id.Kind == FixtureKind.Window && thing.Id.Number == wall.Number), wall);
        }

        // Out of doors, that far away and with nothing in between.
        private static GridPosition AlongTheStreet(WorldState world, TownScene town, GridPosition from, int metres)
        {
            for (int turn = 0; turn < 32; turn++)
            {
                var cell = from.Translate((int)System.Math.Round(metres * System.Math.Cos(turn * System.Math.PI / 16)), (int)System.Math.Round(metres * System.Math.Sin(turn * System.Math.PI / 16)));
                if (cell.ChebyshevDistanceTo(from) >= metres - 1 && town.HouseOf(cell) < 0 && Sight.Clear(world.NavView, cell, from)) return cell;
            }
            Assert.Fail("no open street of that length here");
            return default;
        }

        [Test]
        public void WhoeverIsGotUp_AndFindsTheIntruder_TellsTheWatch()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: true);
            adapter.WaitHours(18); // two in the morning
            var town = adapter.Town;
            var home = Household.Of(world, town, house);
            Assert.That(home.All(person => person.ActionState.CurrentAction == ActorActionType.Sleep), Is.True);
            foreach (var other in world.Actors.Records.ToList()) // the watch would see it from the street
                if (other.Role != ActorRole.Player && !home.Contains(other)) other.MoveTo(other.Position.Translate(400, 400));
            var door = AtTheDoor(adapter, house);
            Assert.That(Do(adapter, Deed.Force, door.Id).Crime, Is.EqualTo(CrimeOutcome.Unseen), "they are all asleep");
            world.Fixtures.Touch(door.Id).Open = true; // whatever the dice said
            StepInto(adapter, world, house);
            Assert.That(adapter.Hands.House, Is.EqualTo(house));
            for (int i = 0; i < 12 && !home.Any(person => PlayerCrimeRules.TryPending(world, person.Id, out _)); i++) adapter.AdvanceTick(adapter.TickIndex + 1);
            var found = home.FirstOrDefault(person => PlayerCrimeRules.TryPending(world, person.Id, out _));
            Assert.That(found, Is.Not.Null, "got up and saw a stranger in the room");
            PlayerCrimeRules.TryPending(world, found.Id, out var crime);
            Assert.That((crime.ActorSeen, crime.Amount), Is.EqualTo((Player(world).Id, PropertyCrimeRules.BreakInFine)));
            int events = world.NpcMemory.GetOrCreate(found.Id).Events.Count(known => known.EventType == PlayerCrimeRules.Seen);
            var place = town.Plan.Buildings[house];
            Resident(adapter, world, NpcRole.Guard).MoveTo(town.CellAt(place.OriginX * 2f - door.X - place.DoorX * 6f, place.OriginZ * 2f - door.Z - place.DoorZ * 6f)); // on the round, behind the house
            for (int i = 0; i < 90 && world.PlayerBountyGold == 0; i++) adapter.AdvanceTick(adapter.TickIndex + 1);
            Assert.That(world.PlayerBountyGold, Is.EqualTo(PropertyCrimeRules.BreakInFine), "the watch was told, once");
            Assert.That(world.NpcMemory.GetOrCreate(found.Id).Events.Count(known => known.EventType == PlayerCrimeRules.Seen), Is.EqualTo(events), "one crime, however long one stays");
        }

        [Test]
        public void AGuest_IsNoIntruder_AndNeitherIsWhoeverLeftInTime()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: false);
            SendEverybodyAway(adapter);
            var town = adapter.Town;
            var door = AtTheDoor(adapter, house);
            Assert.That(Do(adapter, Deed.Force, door.Id).Crime, Is.EqualTo(CrimeOutcome.Unseen));
            var host = Household.Of(world, town, house)[0];
            host.MoveTo(host.Home);
            StepInto(adapter, world, house);
            world.HousePermits.Add(new HousePermit { House = town.KeyOf(house), Guest = Player(world).Id, GivenBy = host.Id, UntilMinutes = world.Time.TotalMinutes + 60 });
            Assert.That(CaughtRules.FindOut(adapter.Hands), Is.EqualTo(CrimeOutcome.NoCrime), "asked in since");
            world.HousePermits.Clear();
            adapter.StandAt(door.X + town.Plan.Buildings[house].DoorX * 15f, door.Z + town.Plan.Buildings[house].DoorZ * 15f);
            Assert.That(CaughtRules.FindOut(adapter.Hands), Is.EqualTo(CrimeOutcome.NoCrime), "gone before anybody came");
            StepInto(adapter, world, house);
            Assert.That(CaughtRules.FindOut(adapter.Hands), Is.EqualTo(CrimeOutcome.Seen), "and found when they come back");
        }

        [Test]
        public void ChestPackFloorChest_KeepsEveryPiece_InOnePlace()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: false, chest => chest.Id.Number % 3 != 0);
            SendEverybodyAway(adapter);
            var chest = Beside(adapter, TownThings.OfHouse(adapter.Town, house).First(thing => thing.Id.Kind == FixtureKind.Chest && thing.Id.Number % 3 != 0));
            Assert.That(Do(adapter, Deed.Take, chest.Id).Reason, Is.EqualTo("shut"));
            Assert.That(Do(adapter, Deed.Open, chest.Id).Done, Is.True);
            var heap = world.Fixtures.Find(chest.Id).Contents.Items.First();
            string kind = heap.TemplateId;
            int all = CountOf(world, kind), amount = heap.Quantity;
            var keeper = heap.Owner;
            void Whole(string where)
            {
                Assert.That(CountOf(world, kind), Is.EqualTo(all), where);
                var ids = Heaps(world).Select(item => item.Id).ToList();
                Assert.That(ids.Distinct().Count(), Is.EqualTo(ids.Count), where);
            }

            Assert.That(adapter.Do(new DeedCommand(Deed.Take, chest.Id, heap.Id, amount)).Reason, Is.EqualTo("consent"));
            Assert.That(Do(adapter, Deed.Take, chest.Id, heap.Id, amount + 1).Reason, Is.EqualTo("quantity"));
            Assert.That(Do(adapter, Deed.Take, chest.Id, heap.Id, 0).Reason, Is.EqualTo("quantity"));
            Assert.That(Do(adapter, Deed.Take, chest.Id, heap.Id, amount).Done, Is.True);
            Whole("in the pack");
            var mine = world.PlayerInventory.Items.Single(item => item.TemplateId == kind && item.Owner.Equals(keeper));
            Assert.That(mine.Id, Is.EqualTo(heap.Id), "it is the same thing");
            Assert.That(Do(adapter, Deed.Take, chest.Id, heap.Id, amount).Reason, Is.EqualTo("gone"), "Enter twice");

            Assert.That(Do(adapter, Deed.Drop, default, mine.Id, amount).Done, Is.True);
            Whole("on the floor");
            Assert.That(world.PlayerInventory.FindById(mine.Id), Is.Null);
            var later = Reload(adapter, out world);
            adapter = later;
            Beside(adapter, chest);
            Whole("after loading");
            var loose = world.LooseItems.Single();
            Assert.That((loose.Item.Id, loose.Item.Owner), Is.EqualTo((mine.Id, keeper)));

            Assert.That(Do(adapter, Deed.Take, default, loose.Item.Id, amount).Done, Is.True);
            Assert.That(world.LooseItems, Is.Empty);
            Whole("in the pack again");
            Assert.That(Do(adapter, Deed.Put, chest.Id, loose.Item.Id, amount).Done, Is.True);
            Whole("back in the chest");
            Assert.That(world.Fixtures.Find(chest.Id).Missing, Is.Null, "brought back before anybody missed it");
        }

        [Test]
        public void AFullPack_TakesNothing_AndNothingIsLost()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: false, chest => chest.Id.Number % 3 != 0);
            SendEverybodyAway(adapter);
            var chest = Beside(adapter, TownThings.OfHouse(adapter.Town, house).First(thing => thing.Id.Kind == FixtureKind.Chest && thing.Id.Number % 3 != 0));
            Do(adapter, Deed.Open, chest.Id);
            for (int i = 0; !world.PlayerInventory.IsFull; i++) Give(world, "pebble_" + i, "Pebble " + i);
            var heap = world.Fixtures.Find(chest.Id).Contents.Items.First();
            int before = heap.Quantity;
            Assert.That(Do(adapter, Deed.Take, chest.Id, heap.Id).Reason, Is.EqualTo("full"));
            Assert.That(world.Fixtures.Find(chest.Id).Contents.FindById(heap.Id).Quantity, Is.EqualTo(before));
            Assert.That(world.PlayerBountyGold, Is.Zero);
        }

        [Test]
        public void TheHousehold_MissesWhatIsGone_WithoutAName_LocksUp_AndMends()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: false, chest => chest.Id.Number % 3 != 0);
            var people = Household.Of(world, adapter.Town, house);
            SendEverybodyAway(adapter);
            var door = AtTheDoor(adapter, house);
            var state = world.Fixtures.Touch(door.Id); // as if it had been forced
            (state.Open, state.Damage, state.Keeper, state.ChangedAt) = (true, FixtureDamage.LockBroken, people[0].Id, world.Time.TotalMinutes);
            var chest = Beside(adapter, TownThings.OfHouse(adapter.Town, house).First(thing => thing.Id.Kind == FixtureKind.Chest && thing.Id.Number % 3 != 0));
            Do(adapter, Deed.Open, chest.Id);
            var heap = world.Fixtures.Find(chest.Id).Contents.Items.First();
            Do(adapter, Deed.Take, chest.Id, heap.Id);
            Assert.That(world.Fixtures.Find(chest.Id).Missing, Is.EqualTo(heap.DisplayName));

            foreach (var person in people) person.MoveTo(person.Home);
            HouseholdSystem.Tick(world, world.Time);
            var found = world.NpcMemory.GetOrCreate(people[0].Id).Events.Single(e => e.EventType == PropertyCrimeRules.Missed);
            Assert.That(found.ActorSeen.IsEmpty, Is.True);
            Assert.That(world.Fixtures.Find(chest.Id).Open, Is.False, "and closed the lid");
            HouseholdSystem.Tick(world, world.Time);
            Assert.That(world.NpcMemory.GetOrCreate(people[0].Id).Events.Count(e => e.EventType == PropertyCrimeRules.Missed), Is.EqualTo(1), "once");
            Assert.That(world.PlayerBountyGold, Is.Zero, "nobody knows who it was");

            var night = new GameTime(world.Time.TotalMinutes / GameTime.MinutesPerDay * GameTime.MinutesPerDay + 23 * 60);
            HouseholdSystem.Tick(world, night);
            Assert.That(world.Fixtures.Find(door.Id).Open, Is.False, "shut for the night, though it does not lock");
            Assert.That(world.Fixtures.Find(door.Id).Damage, Is.EqualTo(FixtureDamage.LockBroken));
            // LIFE4-01: without wood and iron nobody mends a lock, and what it takes is gone from the store of the town.
            var pile = world.FindStockpile(EmberCrpg.Simulation.Living.Residents.SiteOf(adapter.Town.Town));
            pile.Remove("fuel", pile.Get("fuel"));
            HouseholdSystem.Tick(world, new GameTime(night.TotalMinutes + 4 * GameTime.MinutesPerDay));
            Assert.That(world.Fixtures.Find(door.Id).Damage, Is.EqualTo(FixtureDamage.LockBroken));
            pile.Add("fuel", 3);
            pile.Add("iron_ore", 2);
            int iron = pile.Get("iron_ore") + pile.Get("iron_ingot");
            HouseholdSystem.Tick(world, new GameTime(night.TotalMinutes + 7 * GameTime.MinutesPerDay));
            Assert.That((world.Fixtures.Find(door.Id).Damage, world.Fixtures.Find(door.Id).Mended), Is.EqualTo((FixtureDamage.None, 1)));
            HouseholdSystem.Tick(world, new GameTime(night.TotalMinutes + 8 * GameTime.MinutesPerDay));
            Assert.That((pile.Get("fuel"), pile.Get("iron_ore") + pile.Get("iron_ingot")), Is.EqualTo((2, iron - 1)), "once");
        }

        [Test]
        public void AHostsBread_IsAGift_AndEverythingElseIsNot()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: true, chest => chest.Id.Number % 3 != 0);
            var host = Household.Awake(world, adapter.Town, house, out _);
            world.HousePermits.Add(new HousePermit { House = adapter.Town.KeyOf(house), Guest = Player(world).Id, GivenBy = host.Id, UntilMinutes = world.Time.TotalMinutes + 60, Gifts = 1 });
            var chest = Beside(adapter, TownThings.OfHouse(adapter.Town, house).First(thing => thing.Id.Kind == FixtureKind.Chest && thing.Id.Number % 3 != 0));
            Do(adapter, Deed.Open, chest.Id);
            var store = world.Fixtures.Find(chest.Id).Contents;
            store.TryAdd(new InventoryItem(new ItemId(90001), "bread", "Bread", 2, EquipmentSlot.None, 0, 0, host.Id));
            store.TryAdd(new InventoryItem(new ItemId(90002), "silver_comb", "Silver Comb", 1, EquipmentSlot.None, 0, 0, host.Id));
            var bread = store.Items.First(item => item.TemplateId == "bread");
            var gift = adapter.Do(new DeedCommand(Deed.Take, chest.Id, bread.Id));
            Assert.That((gift.Done, gift.Crime), Is.EqualTo((true, CrimeOutcome.NoCrime)), gift.Text);
            Assert.That(world.PlayerInventory.Items.Single(item => item.TemplateId == "bread").Owner.IsEmpty, Is.True, "it is the player's now");
            Assert.That(adapter.Do(new DeedCommand(Deed.Take, chest.Id, bread.Id)).Reason, Is.EqualTo("consent"), "one was offered");
            Assert.That(adapter.Do(new DeedCommand(Deed.Take, chest.Id, new ItemId(90002))).Reason, Is.EqualTo("consent"));
        }

        [Test]
        public void AWindow_IsLookedThrough_Opened_AndBrokenOnce()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: true);
            var wall = HouseShape.Walls(adapter.Town.Plan.Buildings[house]).First(w => w.Gap == WallGap.Window && (w.Number == HouseShape.Left || w.Number == HouseShape.Right));
            var window = TownThings.OfHouse(adapter.Town, house).Single(thing => thing.Id.Kind == FixtureKind.Window && thing.Id.Number == wall.Number);
            adapter.StandAt(window.X + wall.OutX * 1.2f, window.Z + wall.OutZ * 1.2f);
            Assert.That(Do(adapter, Deed.Look, window.Id).Text, Does.StartWith("You look inside."));
            Assert.That(Do(adapter, Deed.Open, window.Id).Reason, Is.EqualTo("latched"));
            Assert.That(Do(adapter, Deed.Take, window.Id).Reason, Is.EqualTo("too_small"));
            Assert.That(Do(adapter, Deed.Break, window.Id).Crime, Is.Not.EqualTo(CrimeOutcome.NoCrime));
            Assert.That(world.Fixtures.Find(window.Id).Damage, Is.EqualTo(FixtureDamage.Broken));
            Assert.That(Do(adapter, Deed.Break, window.Id).Reason, Is.EqualTo("broken"));
            Assert.That(Reload(adapter, out var later) != null && later.Fixtures.Find(window.Id).Damage == FixtureDamage.Broken, Is.True);
        }

        [Test]
        public void BenchBedAndWell_HaveTheirOwnTerms()
        {
            var adapter = Begin(out var world);
            SendEverybodyAway(adapter);
            var seat = Beside(adapter, Thing(adapter, -1, FixtureKind.Seat));
            var stamina = Player(world).Vitals.Fatigue;
            Player(world).ApplyVitals(Player(world).Vitals.WithFatigue(new VitalStat(5, stamina.Max)));
            Assert.That(Do(adapter, Deed.Sit, seat.Id).Done, Is.True);
            Assert.That(Do(adapter, Deed.Sit, seat.Id).Reason, Is.EqualTo("seated"));
            world.Time = new GameTime(world.Time.TotalMinutes + 20);
            Assert.That(Do(adapter, Deed.Rise, seat.Id).Text, Does.Contain("+10 stamina"));
            Assert.That(world.Fixtures.Find(seat.Id), Is.Null, "the bench is free again");
            var other = Resident(adapter, world, NpcRole.Farmer);
            other.MoveTo(adapter.Town.CellAt(seat.X, seat.Z));
            Assert.That(Do(adapter, Deed.Sit, seat.Id).Reason, Is.EqualTo("occupied"));

            var well = Beside(adapter, Thing(adapter, -1, FixtureKind.Well));
            Assert.That(Do(adapter, Deed.Drink, well.Id).Done, Is.True);
            Assert.That(Do(adapter, Deed.Drink, well.Id).Reason, Is.EqualTo("not_thirsty"));
            world.Time = new GameTime(world.Time.TotalMinutes + 61);
            other.MoveTo(adapter.Town.CellAt(well.X + 2f, well.Z));
            Hurt(other, 0);
            Assert.That(Do(adapter, Deed.Drink, well.Id).Reason, Is.EqualTo("fouled"));

            int house = adapter.Town.Plan.Homes().First(i => TownThings.OfHouse(adapter.Town, i).Any(thing => thing.Id.Kind == FixtureKind.Bed));
            Assert.That(Do(adapter, Deed.Sleep, Beside(adapter, Thing(adapter, house, FixtureKind.Bed)).Id).Reason, Is.EqualTo("not_yours"));
        }

        [Test]
        public void WhatIsNotHere_CannotBeTouched()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: true);
            var door = AtTheDoor(adapter, house, 6f);
            Assert.That(Do(adapter, Deed.Knock, door.Id).Reason, Is.EqualTo("far"));
            var chest = Thing(adapter, house, FixtureKind.Chest);
            var place = adapter.Town.Plan.Buildings[house];
            adapter.StandAt(place.OriginX - place.DoorX * (place.SizeX / 2f + 0.4f), place.OriginZ - place.DoorZ * (place.SizeZ / 2f + 0.4f));
            Assert.That(Do(adapter, Deed.Open, chest.Id).Reason, Is.EqualTo("far"), "behind the back wall");
            Assert.That(Do(adapter, Deed.Open, new FixtureId(chest.Id.Town + 1, chest.Id.House, chest.Id.Kind, chest.Id.Number)).Reason, Is.EqualTo("elsewhere"));
            Assert.That(Do(adapter, Deed.Open, new FixtureId(chest.Id.Town, chest.Id.House, chest.Id.Kind, chest.Id.Number ^ 1)).Reason, Is.EqualTo("elsewhere"), "an address somebody made up");
            Assert.That(world.Fixtures.Rows, Is.Empty);
        }

        [Test]
        public void AnOldSave_OpensWithATown_NobodyHasTouched()
        {
            var adapter = Begin(out _);
            string old = System.Text.RegularExpressions.Regex.Replace(adapter.ExportStateJson(), @"""schemaVersion""\s*:\s*\d+", @"""schemaVersion"":4");
            foreach (string field in new[] { "fixtures", "housePermits", "looseItems" })
                old = System.Text.RegularExpressions.Regex.Replace(old, "\"" + field + @"""\s*:\s*\[\s*\]\s*,?", string.Empty);
            Assert.That(old, Does.Not.Contain("looseItems"));
            var world = new EmberCrpg.Simulation.World.WorldFactory().Create(roomSeed: 7);
            var later = new DomainSimulationAdapter(world);
            later.RestoreStateJson(old);
            later.AdvanceTick(adapter.TickIndex);
            Assert.That((world.Fixtures.Rows.Count, world.HousePermits.Count, world.LooseItems.Count), Is.EqualTo((0, 0, 0)));
            Assert.That(world.PlayerInventory.Items.All(item => item.Owner.IsEmpty), Is.True);
            int house = Home(later, somebodyIn: true);
            Assert.That(Do(later, Deed.Knock, AtTheDoor(later, house).Id).Reason, Is.EqualTo("answered"));
        }
    }
}
#endif
