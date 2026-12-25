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
    /// <summary>
    /// FRP-33 ACT3-01 and ACT3-02: each sentence is typed to the DM where it makes sense, with the yes it asks for, and
    /// counts only when the world has changed the way it should. The second twenty were written down before the reader was.
    /// </summary>
    public sealed class DeedSentencesTests
    {
        private static readonly string[] Listed =
        {
            "I knock twice on the inn door", "I force open the locked door", "I peer through the shutters", "I open the window", "I smash the window with a stone",
            "I unlock the chest with my key", "I search the chest", "I take one loaf", "I pocket the merchant's salt", "I drop a candle",
            "I put my rope in the chest", "I sit on the bench", "I sleep in my own bed", "I drink from the well", "I pet the cat",
            "I persuade Mira to come with me", "I tend to my injuries", "I bribe the drunk to start a brawl", "I lie to the sentry", "I slip past the patrol",
        };

        private static readonly string[] SaidOtherwise =
        {
            "I rap my knuckles against the tavern door", "I break down the door", "I look in through the window", "I push the window open", "I throw a rock through the window",
            "I use my key on the chest", "I rummage through the chest", "I grab a piece of bread", "I steal some salt from the shop", "I set the candle down on the floor",
            "I stow the rope away in the chest", "I take a seat on the bench", "I lie down in the bed and sleep", "I have a drink of water from the well", "I stroke the cat",
            "I ask Mira to join me", "I bandage my wounds", "I pay the drunk 5 gold for a distraction", "I tell the guard a lie to get through", "I sneak by the guards",
        };

        [TestCase(false)]
        [TestCase(true)]
        public void AtLeastFifteenOfTwenty_ReallyHappen(bool otherwise)
        {
            var sentences = otherwise ? SaidOtherwise : Listed;
            var failed = new List<string>();
            for (int i = 0; i < sentences.Length; i++)
                if (!Happens(i, sentences[i], out string line)) failed.Add($"{i + 1:00} {sentences[i]} → {line}");
            TestContext.WriteLine($"{sentences.Length - failed.Count}/20. Did not: {string.Join(" | ", failed)}");
            Assert.That(sentences.Length - failed.Count, Is.GreaterThanOrEqualTo(15), string.Join("\n", failed));
        }

        // Says it, and says yes when the DM names the odds.
        private static string Say(DomainSimulationAdapter adapter, string words)
        {
            string line = adapter.ConsultFate(words);
            var offer = adapter.ConsumePendingFateFollowups()?.FirstOrDefault();
            return offer != null && offer.EndsWith(DeedWords.Anyway) ? adapter.ConsultFate(offer) : line;
        }

        private static bool Happens(int number, string words, out string line)
        {
            var adapter = Begin(out var world);
            var player = Player(world);
            adapter.StandAt(2f, 7f); // the scene always knows where the body is
            TownThing thing;
            switch (number)
            {
                case 0:
                    thing = AtTheDoor(adapter, adapter.Town.Plan.Tavern);
                    line = Say(adapter, words);
                    return world.Fixtures.Find(thing.Id)?.KnockedAt == world.Time.TotalMinutes;
                case 1:
                    thing = AtTheDoor(adapter, Home(adapter, somebodyIn: false));
                    line = Say(adapter, words);
                    return line.Contains("[athletics · MIG · d100") && world.NpcMemory.GetOrCreate(player.Id).DialogueSeen.Any(seen => seen.StartsWith("deed/Force/" + thing.Id.Value));
                case 2:
                case 4:
                {
                    int house = Home(adapter, somebodyIn: true);
                    thing = AtTheWindow(adapter, house, outside: true);
                    line = Say(adapter, words);
                    return number == 2 ? line.StartsWith("You look inside.") : world.Fixtures.Find(thing.Id)?.Damage == FixtureDamage.Broken;
                }
                case 3:
                    thing = AtTheWindow(adapter, Home(adapter, somebodyIn: true), outside: false);
                    line = Say(adapter, words);
                    return world.Fixtures.Find(thing.Id)?.Open == true;
                case 5:
                {
                    int house = Home(adapter, somebodyIn: false);
                    thing = Beside(adapter, TownThings.OfHouse(adapter.Town, house).First(t => t.Id.Kind == FixtureKind.Chest));
                    world.Fixtures.Touch(thing.Id).Locked = true; // not every town has a home with a chest that is locked by habit
                    Give(world, "house_key/" + adapter.Town.KeyOf(house), "House Key");
                    line = Say(adapter, words);
                    return world.Fixtures.Find(thing.Id)?.Locked == false;
                }
                case 6:
                case 7:
                case 10:
                {
                    int house = Home(adapter, somebodyIn: false, chest => chest.Id.Number % 3 != 0);
                    thing = Beside(adapter, TownThings.OfHouse(adapter.Town, house).First(t => t.Id.Kind == FixtureKind.Chest && t.Id.Number % 3 != 0));
                    if (number == 6)
                    {
                        line = Say(adapter, words);
                        return line.Contains("Inside: ") && world.Fixtures.Find(thing.Id).Open;
                    }
                    Do(adapter, Deed.Open, thing.Id);
                    var store = world.Fixtures.Find(thing.Id).Contents;
                    if (number == 10)
                    {
                        var rope = Give(world, "rope", "Rope");
                        line = Say(adapter, words);
                        return store.Items.Any(item => item.TemplateId == "rope" && item.Owner.Equals(player.Id)) && world.PlayerInventory.FindById(rope.Id) == null;
                    }
                    if (!store.Contains("rye_bread")) store.TryAdd(new InventoryItem(new ItemId(70001), "rye_bread", "Rye Bread", 2, EquipmentSlot.None, 0, 0, Household.KeeperOf(world, adapter.Town, house).Id));
                    int loaves = store.Items.Single(item => item.TemplateId == "rye_bread").Quantity;
                    line = Say(adapter, words);
                    return (store.Items.FirstOrDefault(item => item.TemplateId == "rye_bread")?.Quantity ?? 0) == loaves - 1
                        && world.PlayerInventory.Items.Any(item => item.TemplateId == "rye_bread" && item.Quantity == 1 && !item.Owner.IsEmpty);
                }
                case 8:
                {
                    StepInto(adapter, world, adapter.Town.Plan.Shop);
                    var merchant = Resident(adapter, world, NpcRole.Merchant);
                    var spot = PlanOf(adapter, world).Room(adapter.Town.Plan.Shop)[0];
                    world.LooseItems.Add(new LooseItem { Item = new InventoryItem(new ItemId(70002), "salt", "Salt", 2, EquipmentSlot.None, 0, 0, merchant.Id), Town = adapter.CurrentSettlementKey, X = spot.X, Y = 0.8f, Z = spot.Y });
                    line = Say(adapter, words);
                    return world.PlayerInventory.Items.Any(item => item.TemplateId == "salt" && item.Quantity == 1 && item.Owner.Equals(merchant.Id)) && world.LooseItems.Single().Item.Quantity == 1;
                }
                case 9:
                    Give(world, "candle", "Candle", 2);
                    line = Say(adapter, words);
                    return world.LooseItems.Count == 1 && world.LooseItems[0].Item.TemplateId == "candle" && world.PlayerInventory.Items.Single(item => item.TemplateId == "candle").Quantity == 1;
                case 11:
                    SendEverybodyAway(adapter);
                    thing = Beside(adapter, Thing(adapter, -1, FixtureKind.Seat));
                    line = Say(adapter, words);
                    return world.Fixtures.Rows.Any(row => row.Id.Kind == FixtureKind.Seat && row.Open && row.ChangedBy.Equals(player.Id));
                case 12:
                {
                    StepInto(adapter, world, adapter.Town.Plan.Tavern);
                    long before = world.Time.TotalMinutes;
                    line = adapter.ConsultFate(words);
                    if (!line.Contains("5 gold") || world.Time.TotalMinutes != before) return false; // the price comes before the bed
                    line = adapter.ConsultFate(adapter.ConsumePendingFateFollowups().Single());
                    return world.Time.TotalMinutes - before >= 8 * 60;
                }
                case 13:
                    thing = Beside(adapter, Thing(adapter, -1, FixtureKind.Well));
                    line = Say(adapter, words);
                    return line.StartsWith("The water is cold");
                case 14:
                {
                    adapter.AdvanceTick(adapter.TickIndex + 60); // cats come with the first full hour of a world
                    var cat = world.Critters.First(animal => animal.Kind == "cat" && animal.SiteId.Equals(Residents.SiteOf(adapter.Town.Town)));
                    cat.Cell = adapter.Town.CellAt(2f, 8f);
                    int trust = cat.Trust;
                    line = Say(adapter, words);
                    return cat.Trust != trust; // well or badly, the hand counted
                }
                case 15:
                case 17:
                case 18:
                case 19:
                    return HappensToPeople(adapter, world, number, words, out line);
                case 16:
                    Hurt(player, player.Vitals.Health.Max / 2);
                    line = Say(adapter, words);
                    return line.Contains("[medicine · INS · d100");
                default:
                    line = "there is no such sentence";
                    return false;
            }
        }

        private static bool HappensToPeople(DomainSimulationAdapter adapter, WorldState world, int number, string words, out string line)
        {
            var guard = Resident(adapter, world, NpcRole.Guard);
            var civilian = Resident(adapter, world, NpcRole.Farmer);
            adapter.StandAt(2f, 7f);
            var here = adapter.Town.CellAt(2f, 7f);
            SendEverybodyAway(adapter);
            guard.MoveTo(here.Translate(2, 0));
            if (number == 15 || number == 17) civilian.MoveTo(here.Translate(0, 1));
            string said = words.Replace("Mira", civilian.Name.Split(' ')[0]).Replace("the drunk", civilian.Name.Split(' ')[0]);
            line = Say(adapter, said);
            string check = number == 18 ? "[deception" : number == 19 ? "[stealth" : "[persuasion";
            // A price that is not named yet is asked for, and the offer that names it is the real rule at work.
            if (number == 17 && line.Contains("5 gold")) line = Say(adapter, $"I pay {civilian.Name.Split(' ')[0]} 5 gold for a distraction");
            return line.Contains(check);
        }

        private static TownThing AtTheWindow(DomainSimulationAdapter adapter, int house, bool outside)
        {
            var place = adapter.Town.Plan.Buildings[house];
            foreach (var wall in HouseShape.Walls(place).Where(w => w.Gap == WallGap.Window))
            {
                var window = TownThings.OfHouse(adapter.Town, house).Single(thing => thing.Id.Kind == FixtureKind.Window && thing.Id.Number == wall.Number);
                foreach (float far in new[] { 1.0f, 1.4f })
                {
                    adapter.StandAt(window.X + wall.OutX * (outside ? far : -far), window.Z + wall.OutZ * (outside ? far : -far));
                    if (adapter.Reaches(window.Id)) return window;
                }
            }
            Assert.Fail("no window to stand at");
            return default;
        }

        /// <summary>ACT3-01: two copies of one save, one deed by key and one in words.</summary>
        [TestCase(Deed.Knock, "I knock on the door")]
        [TestCase(Deed.Force, "I force the door")]
        public void ByKeyAndInWords_ItIsTheSameDeed(Deed verb, string words)
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: verb == Deed.Knock);
            var door = AtTheDoor(adapter, house);
            var witness = Resident(adapter, world, NpcRole.Farmer);
            var place = adapter.Town.Plan.Buildings[house];
            witness.MoveTo(adapter.Town.CellAt(door.X + place.DoorX * 4f, door.Z + place.DoorZ * 4f));
            var other = Reload(adapter, out var otherWorld);
            AtTheDoor(other, house);

            string byKey = Do(adapter, verb, door.Id).Text, inWords = Say(other, words);
            Assert.That(inWords, Is.EqualTo(byKey), "with the same roll");
            Assert.That(Ledger(otherWorld), Is.EqualTo(Ledger(world)));
        }

        private static string Ledger(WorldState world) => string.Join("\n",
            string.Join(",", world.PlayerInventory.Items.Select(item => $"{item.Id}:{item.TemplateId}x{item.Quantity}/{item.Owner}")),
            string.Join(",", world.Fixtures.Rows.Select(row => $"{row.Id}:{row.Open}/{row.Locked}/{row.Damage}/{row.KnockedAt}")),
            string.Join(",", world.NpcMemory.GetAllSorted().SelectMany(memory => memory.Events.Select(e => $"{memory.ActorId}:{e.EventType}:{e.ActorSeen}:{e.ItemTemplateId}")).OrderBy(line => line)),
            string.Join(",", world.Events.Events.Select(e => $"{e.Kind}:{e.ActorId}:{e.Reason}")),
            $"{world.PlayerGold}/{world.PlayerBountyGold}/{world.PlayerReputation}/{world.Time.TotalMinutes}");

        [Test]
        public void WhatHasNoRule_OrIsOnlyTalk_ChangesNothing()
        {
            var adapter = Begin(out var world);
            int house = Home(adapter, somebodyIn: true);
            AtTheDoor(adapter, house);
            Give(world, "candle", "Candle");
            string before = Ledger(world);
            foreach (string words in new[]
            {
                "Can I open the door?", "I do not force the door", "She told me to force the door", "If I break the window, will they hear?", "I would steal the bread",
                "I accept the trade", "I confirm the names are wrong", "Do you sell copper pans?", "I am missing a ring", "I force a smile", "I take my leave", "I drop the subject",
                "I eat the door", "I open the gate of heaven", "I take the silver crown", "I take target 12345", "I sit on the bench", "I unlock the chest with my key",
                "I knock, then force the door", "I force the door anyway",
            })
            {
                adapter.ConsultFate(words);
                adapter.ConsumePendingFateFollowups();
                Assert.That(Ledger(world), Is.EqualTo(before), words);
            }
        }

        [Test]
        public void AYes_CountsOnlyForWhatWasJustTold()
        {
            var adapter = Begin(out var world);
            var door = AtTheDoor(adapter, Home(adapter, somebodyIn: false));
            adapter.ConsultFate("I force the door");
            Assert.That(adapter.ConsumePendingFateFollowups().Single(), Is.EqualTo("I force a stranger's door anyway"));
            adapter.ConsultFate("Who is close by?");
            adapter.ConsultFate("I force the door anyway"); // something else was asked in between
            Assert.That(world.Fixtures.Find(door.Id), Is.Null);
            Assert.That(world.NpcMemory.GetOrCreate(Player(world).Id).DialogueSeen.Any(seen => seen.StartsWith("deed/")), Is.False);
            adapter.ConsultFate("I force the door anyway"); // the odds were told again
            Assert.That(world.NpcMemory.GetOrCreate(Player(world).Id).DialogueSeen.Count(seen => seen.StartsWith("deed/")), Is.EqualTo(1));
        }
    }
}
#endif
