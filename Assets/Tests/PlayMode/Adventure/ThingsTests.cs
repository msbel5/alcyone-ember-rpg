using System.Collections;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Camera;
using EmberCrpg.Presentation.Ember.Interaction;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EmberCrpg.Tests.PlayMode.Adventure
{
    /// <summary>FRP-37B with the hands: what is counted in the world is what lies on the shelf, in the chest and at one's feet,
    /// and who serves behind a wall serves nobody in front of it.</summary>
    public sealed class ThingsTests : SceneDriver
    {
        private static RuntimeShelfItem PieceOf(ItemId item) => Object.FindObjectsByType<RuntimeShelfItem>(FindObjectsSortMode.None).FirstOrDefault(piece => piece.Item.Equals(item));

        private IEnumerator Into(int house)
        {
            AskedInto(house);
            yield return WalkTo(Plan.Room(house).Select(Spot).First(spot => Touching(spot + Vector3.up * 0.1f) == "nothing"), 0.5f);
            yield return Frames(30);
        }

        [UnityTest]
        public IEnumerator TheLastPiece_IsGoneFromTheShelf()
        {
            yield return NewAdventure();
            Game.WaitHours(3);
            World.PlayerGold = 900;
            yield return Into(Plan.Shop);
            var keeper = Game.HostOf(Plan.Shop, out var refusal);
            Assert.That(keeper, Is.Not.Null, refusal);
            var shop = World.Shops.Single(counter => counter.Keeper.Equals(keeper.Id));
            yield return Until(() => Object.FindObjectsByType<RuntimeShelfItem>(FindObjectsSortMode.None).Length > 3, "wares on the shelves");
            // What the eye counts is what the book says, kind by kind.
            Assert.That(Object.FindObjectsByType<RuntimeShelfItem>(FindObjectsSortMode.None).Select(piece => piece.Item).Distinct().All(id => World.Shops.Any(counter => counter.Stock.FindById(id) != null)), Is.True);
            // The scarcest kind that can be looked at from somewhere in the room, past the open leaf of the door.
            var (heap, stand) = shop.Stock.Items.Where(item => PieceOf(item.Id) != null).OrderBy(item => item.Quantity).SelectMany(item => Plan.Room(Plan.Shop).Select(cell => (item, Spot(cell))))
                .First(way => Apart(way.Item2, PieceOf(way.item.Id).transform.position) is > 0.9f and < 2f && Touching(way.Item2 + Vector3.up * 0.1f) == "nothing"
                    && Physics.Linecast(way.Item2 + Vector3.up * 1.6f, PieceOf(way.item.Id).transform.position + Vector3.up * 0.08f, out var hit, ~(1 << 2), QueryTriggerInteraction.Collide)
                    && hit.collider.GetComponentInParent<RuntimeShelfItem>() == PieceOf(way.item.Id));
            int had = heap.Quantity;
            var piece = PieceOf(heap.Id);
            yield return WalkTo(stand, 0.25f);
            yield return LookAt(piece.transform.position + Vector3.up * 0.08f);
            Assert.That(EmberPlayerInteractRaycaster.Prompt, Does.Contain(heap.DisplayName).And.Contain($"{had} left"));
            PlayerRoutes.Picture("shelf-before");
            yield return Frames(3);
            yield return Tap(Keys.eKey);
            yield return Until(() => Shows(" for ") && Shows("in stock"), "the counter");
            for (int i = 0; i < had; i++)
            {
                int left = shop.Stock.FindById(heap.Id)?.Quantity ?? 0;
                yield return Click(Texts("Buy for ").OrderBy(button => button.worldBound.y).ThenBy(button => button.worldBound.x).First()); // what one looked at is on top
                yield return Until(() => (shop.Stock.FindById(heap.Id)?.Quantity ?? 0) == left - 1, "one piece less");
                yield return Frames(4);
            }
            while (!Free) { yield return Tap(Keys.escapeKey); yield return Frames(4); }
            yield return Frames(30);
            Assert.That(PieceOf(heap.Id), Is.Null, "sold out is gone from the board");
            Assert.That(World.PlayerInventory.Items.Where(item => item.TemplateId == heap.TemplateId).Sum(item => item.Quantity), Is.GreaterThanOrEqualTo(had));
            PlayerRoutes.Picture("shelf-after");
        }

        /// <summary>ITEM-04: two candles, bought one after the other and put down apart, are two things for the key and for the word.</summary>
        [UnityTest]
        public IEnumerator TwoCandles_LieApart_AndEachIsTakenOnce()
        {
            yield return NewAdventure();
            Game.WaitHours(3);
            yield return Into(Plan.Shop);
            var keeper = Game.HostOf(Plan.Shop, out var refusal);
            Assert.That(keeper, Is.Not.Null, refusal);
            int Carried() => World.PlayerInventory.Items.Where(item => item.TemplateId == "candle").Sum(item => item.Quantity);
            List<RuntimeLooseItem> Lying() => Object.FindObjectsByType<RuntimeLooseItem>(FindObjectsSortMode.None).ToList();
            var spots = Plan.Room(Plan.Shop).Select(Spot).Where(spot => Touching(spot + Vector3.up * 0.1f) == "nothing").ToList();
            var (first, second) = spots.SelectMany(one => spots.Select(other => (one, other))).OrderByDescending(pair => Apart(pair.one, pair.other)).First();
            foreach (var spot in new[] { first, second })
            {
                Game.ChooseTrader(keeper.Id.Value);
                yield return WalkTo(Beside(ActorView.Of(keeper.Id.Value).position, 2.4f), 0.4f);
                var row = Game.ReadTradeState().MerchantItems.First(item => item.TemplateId == "candle");
                var bought = Game.ExecuteTrade(new Presentation.Ember.UI.TradeActionRequest(Presentation.Ember.UI.TradeActionKind.Buy, row.TemplateId, row.ItemId, 1, row.UnitPrice));
                Assert.That((bought.Success, Carried()), Is.EqualTo((true, 1)), bought.Message);
                yield return WalkTo(spot, 0.3f);
                yield return Tap(Keys.iKey);
                yield return Until(() => Shows("Candle"), "the pack");
                yield return Click(Texts("Candle").First(text => text.text == "Candle")); // its card
                yield return Click("Put down");
                yield return Tap(Keys.escapeKey);
                yield return Until(() => Free, "the pack to close");
                yield return Frames(20);
                Assert.That(Carried(), Is.Zero);
            }
            int gold = World.PlayerGold;
            var numbers = World.LooseItems.Select(loose => loose.Item.Id.Value).ToList();
            Assert.That((numbers.Count, numbers.Distinct().Count(), Lying().Count), Is.EqualTo((2, 2, 2)), "two in the book, two numbers, two on the boards");

            IEnumerator SayIt(string words)
            {
                yield return Tap(Keys.rKey);
                yield return Until(() => !Free, "the table");
                yield return Write(words);
                yield return Click("SEND");
                yield return Until(() => !Shows("The DM considers your words"), "the answer", 1800);
                while (!Free) { yield return Tap(Keys.escapeKey); yield return Frames(4); }
            }

            // The second with the key, pressed twice.
            var near = Lying().OrderBy(piece => Apart(piece.transform.position, second)).First();
            foreach (var stand in spots.Where(spot => Apart(spot, near.transform.position) is > 0.6f and < 1.9f).OrderBy(spot => Apart(spot, Rig.position)).Take(8)) // somebody may stand before it
            {
                yield return WalkTo(stand, 0.25f);
                yield return LookAt(near.transform.position + Vector3.up * 0.06f);
                if (EmberPlayerInteractRaycaster.Prompt.ToLowerInvariant().Contains("candle")) break;
            }
            Assert.That(EmberPlayerInteractRaycaster.Prompt.ToLowerInvariant(), Does.Contain("candle"));
            PlayerRoutes.Picture("one-of-two-candles");
            yield return Tap(Keys.eKey);
            yield return Tap(Keys.eKey);
            yield return Frames(10);
            while (!Free) { yield return Tap(Keys.escapeKey); yield return Frames(4); }
            Assert.That((Carried(), World.LooseItems.Count, Lying().Count), Is.EqualTo((1, 1, 1)), "one and not both");

            // The first with words, from too far off and then from beside it.
            var left = Lying().Single();
            if (Apart(Rig.position, left.transform.position) > 2.6f)
            {
                yield return SayIt("I take the candle");
                Assert.That((Carried(), World.LooseItems.Count), Is.EqualTo((1, 1)), "nobody reaches so far");
            }
            yield return WalkTo(spots.Where(spot => Apart(spot, left.transform.position) < 1.9f).OrderBy(spot => Apart(spot, Rig.position)).First(), 0.3f);
            yield return SayIt("I take the candle");
            yield return Frames(10);
            Assert.That((Carried(), World.LooseItems.Count, Lying().Count, World.PlayerGold), Is.EqualTo((2, 0, 0, gold)), Everything);
        }

        [UnityTest]
        public IEnumerator AChest_ABench_AndTheCat()
        {
            yield return NewAdventure();
            Game.WaitHours(1); // cats come with the first full hour of a world
            yield return Until(() => Object.FindObjectsByType<RuntimeAnimal>(FindObjectsSortMode.None).Any(animal => animal.Kind == "cat"), "the cat");

            // A bench by the table: down with the key and up with the first step.
            var bench = Object.FindObjectsByType<RuntimeThing>(FindObjectsSortMode.None).Where(thing => thing.Id.Kind == FixtureKind.Seat).OrderBy(thing => Apart(thing.transform.position, Rig.position)).First();
            yield return WalkTo(Beside(bench.transform.position, 1.5f), 0.3f);
            yield return LookAt(bench.transform.position);
            float Height() => Eye.position.y - Rig.position.y; // over the feet: one may step back onto the foot of a cross
            float standing = Height();
            Assert.That(EmberPlayerInteractRaycaster.Prompt, Does.StartWith("Sit"));
            yield return Tap(Keys.eKey);
            yield return Frames(40);
            Assert.That(standing - Height(), Is.GreaterThan(0.25f), "the eyes are lower on a bench");
            PlayerRoutes.Picture("bench");
            Press(Keys.sKey);
            yield return Frames(20);
            Release(Keys.sKey);
            yield return Frames(30);
            Assert.That(Height(), Is.EqualTo(standing).Within(0.12f), "and up again");
            Assert.That(Touching(), Is.EqualTo("nothing"));

            // The chest of a house whose people have asked one in: what is taken is in the pack, what is put back is in the chest.
            int house = Plan.Homes().First(index => Household.Of(World, Game.Town, index).Count > 0 && Object.FindObjectsByType<RuntimeThing>(FindObjectsSortMode.None).Any(thing => thing.Id.Kind == FixtureKind.Chest && Plan.HouseAt(Mathf.RoundToInt(thing.transform.position.x), Mathf.RoundToInt(thing.transform.position.z)) == index));
            var chest = Object.FindObjectsByType<RuntimeThing>(FindObjectsSortMode.None).First(thing => thing.Id.Kind == FixtureKind.Chest && Plan.HouseAt(Mathf.RoundToInt(thing.transform.position.x), Mathf.RoundToInt(thing.transform.position.z)) == house);
            yield return Into(house);
            World.Fixtures.Touch(chest.Id).Locked = false;
            yield return WalkTo(Beside(chest.transform.position, 1.6f), 0.3f);
            yield return LookAt(chest.transform.position + Vector3.up * 0.2f);
            int carried = World.PlayerInventory.Items.Sum(item => item.Quantity);
            yield return Tap(Keys.eKey);
            yield return Frames(6);
            if (Shows("DO IT")) yield return Click("DO IT");
            yield return Until(() => !Free, "the chest");
            PlayerRoutes.Picture("chest");
            var inside = World.Fixtures.Find(chest.Id).Contents;
            int there = inside.Items.Sum(item => item.Quantity);
            Assert.That(there, Is.GreaterThan(0), Everything);
            yield return Click("Take");
            yield return Frames(6);
            if (Shows("DO IT")) yield return Click("DO IT");
            yield return Until(() => World.PlayerInventory.Items.Sum(item => item.Quantity) > carried, "something in the pack");
            Assert.That(inside.Items.Sum(item => item.Quantity) + World.PlayerInventory.Items.Sum(item => item.Quantity), Is.EqualTo(there + carried), "nothing is there twice");
            while (!Free) { yield return Tap(Keys.escapeKey); yield return Frames(4); }

            // The cat, wherever it sits now.
            var cat = Object.FindObjectsByType<RuntimeAnimal>(FindObjectsSortMode.None).First(animal => animal.Kind == "cat");
            var critter = World.Critters.First(animal => animal.Id == cat.AnimalId);
            int trust = critter.Trust;
            long shy = critter.ShyUntil;
            for (int step = 0; step < 6 && critter.Trust == trust && critter.ShyUntil == shy; step++)
            {
                yield return WalkTo(Beside(cat.transform.position, 1.4f), 0.35f);
                yield return LookAt(cat.transform.position + Vector3.up * 0.15f);
                if (!EmberPlayerInteractRaycaster.Prompt.Contains("cat")) continue;
                PlayerRoutes.Picture("cat");
                yield return Tap(Keys.eKey);
                yield return Frames(6);
                if (Shows("DO IT")) yield return Click("DO IT");
                yield return Frames(6);
            }
            Assert.That(critter.Trust != trust || critter.ShyUntil != shy, Is.True, "the hand counted, well or badly. " + Everything);
        }

        /// <summary>LIFE3-02 and LIFE3-03: by day and by night, there and back, and after a load the bodies one sees are exactly the
        /// animals of the world. Coming back again and again leaves nothing behind. A cat that was frightened keeps away for a while.</summary>
        [UnityTest]
        public IEnumerator TheAnimalsOfTwoPlaces_AreTheWorldsOwn_AndLeaveNothingBehind()
        {
            yield return NewAdventure(shortAdventure: false);
            Game.WaitHours(1);
            var farmers = World.NpcSeeds.Where(seed => seed.Role == NpcRole.Farmer).Select(seed => seed.Home).Distinct().Take(2).ToList();
            yield return JourneyTests.SetDownInFor(farmers[0]);
            Game.WaitHours(1);
            yield return SameAnimals("by day");
            var site = Residents.SiteOf(Game.Town.Town);
            for (int hour = 0; hour < 24 && AnimalRules.TraceOf(World, site) == null; hour++) Game.WaitHours(1); // the rats see to it themselves
            Assert.That(AnimalRules.TraceOf(World, site), Is.Not.Null, "within a day something is gone from the store");
            yield return Until(() => Object.FindFirstObjectByType<RuntimeGnawedSack>() != null, "the torn sack that tells of it");
            yield return SameAnimals("a day on");
            var kept = Kept();
            var meshes = new System.Collections.Generic.List<int>();
            for (int round = 0; round < 3; round++)
            {
                yield return JourneyTests.SetDownInFor(farmers[1]);
                yield return SameAnimals("elsewhere");
                yield return JourneyTests.SetDownInFor(farmers[0]);
                yield return SameAnimals("back again");
                yield return Resources.UnloadUnusedAssets();
                meshes.Add(Resources.FindObjectsOfTypeAll<Mesh>().Length);
            }
            Note($"{Shown().Count} animals in the scene; meshes in memory after each return: {string.Join(", ", meshes)}");
            Assert.That(Kept(), Is.EqualTo(kept));
            Assert.That(meshes[2], Is.LessThanOrEqualTo(meshes[0] + 20), "another visit costs nothing that stays");

            Game.WaitHours(26 - World.Time.Hour);
            yield return SameAnimals("by night");
            kept = Kept();
            yield return Tap(Keys.f5Key);
            var rig = Rig;
            yield return Tap(Keys.f9Key);
            yield return Until(() => Rig != rig && Rig != null, "the load");
            yield return TheWorldStands();
            yield return Until(() => Free, "the first free step");
            yield return SameAnimals("after a load");
            Assert.That(Kept(), Is.EqualTo(kept));

            var cat = Object.FindObjectsByType<RuntimeAnimal>(FindObjectsSortMode.None).First(animal => animal.Kind == "cat");
            var critter = World.Critters.First(animal => animal.Id == cat.AnimalId);
            critter.ShyUntil = World.Time.TotalMinutes + 120;
            yield return WalkTo(Beside(cat.transform.position, 1.6f), 0.5f);
            yield return Until(() => Apart(cat.transform.position, Rig.position) > 2.6f, "a shy cat to be gone from the hand");
            Assert.That(cat.Obstacle, Does.Contain("keeps its distance"));
            Game.WaitHours(3);
            Assert.That(cat.Obstacle, Is.Null, "it has forgotten");
        }

        private static System.Collections.Generic.List<ulong> Shown()
            => Object.FindObjectsByType<RuntimeAnimal>(FindObjectsSortMode.None).Select(animal => animal.AnimalId).OrderBy(id => id).ToList();

        private static System.Collections.Generic.List<ulong> Living()
            => World.Critters.Where(animal => animal.SiteId.Equals(Residents.SiteOf(Game.Town.Town)) && BeastTurn.Knows(animal.Kind)).Select(animal => animal.Id).OrderBy(id => id).ToList();

        // Rats are caught and others come. A goat, a deer and the cat are somebody.
        private static string Kept() => string.Join(", ", World.Critters.Where(animal => animal.SiteId.Equals(Residents.SiteOf(Game.Town.Town)) && animal.Kind != "rat")
            .OrderBy(animal => animal.Id).Select(animal => $"{animal.Kind} {animal.Id} trust {animal.Trust}"));

        private static IEnumerator SameAnimals(string when)
        {
            yield return Until(() => Living().Count > 0 && Shown().SequenceEqual(Living()), $"the world's animals {when}");
            Assert.That(Shown(), Is.Unique);
        }

        /// <summary>Priest, innkeeper and trader: an arm's length away with a wall between, by key and by word, nothing is had and
        /// nothing is paid. Inside it is.</summary>
        [UnityTest]
        public IEnumerator WhatIsServedInside_IsNotServedThroughTheWall([Values("temple", "inn", "shop")] string where)
        {
            yield return NewAdventure();
            Game.WaitHours(3);
            yield return Frames(60);
            World.PlayerGold = 100;
            Hero.ApplyVitals(Hero.Vitals.WithHealth(new VitalStat(Hero.Vitals.Health.Max / 2, Hero.Vitals.Health.Max)));
            int house = where == "temple" ? Plan.Temple : where == "inn" ? Plan.Tavern : Plan.Shop;
            var placed = Plan.Buildings[house];
            string word = where == "temple" ? "I pay 8 gold to have my wounds mended" : where == "inn" ? "I pay 5 gold and sleep eight hours" : "I buy a candle for 1 gold";
            (int Gold, int Health, long Hour) Now() => (World.PlayerGold, Hero.Vitals.Health.Current, World.Time.TotalMinutes / 60);

            // Outside, as near to the one who serves as the wall lets a body.
            var middle = new Vector3(placed.OriginX, 0f, placed.OriginZ);
            var outside = Enumerable.Range(-9, 19).SelectMany(x => Enumerable.Range(-9, 19).Select(z => new Vector3(Mathf.Round(middle.x) + x, 0f, Mathf.Round(middle.z) + z)))
                .Where(spot => Plan.HouseAt((int)spot.x, (int)spot.z) != house && Touching(spot + Vector3.up * 0.1f) == "nothing" && ((IWorldNavigability)World).IsWalkable(Game.Town.CellAt(spot.x, spot.z)))
                .OrderBy(spot => Apart(spot, middle)).First();
            yield return WalkTo(outside, 0.3f);
            yield return Face(middle);
            yield return Frames(30);
            var before = Now();
            Assert.That(EmberPlayerInteractRaycaster.Prompt, Does.Not.Contain("gold").And.Not.Contain("gp"), "nothing is offered through a wall");
            yield return Tap(Keys.eKey);
            yield return Frames(20);
            Assert.That(Free || !Shows("in stock"), Is.True, Everything);
            while (!Free) { yield return Tap(Keys.escapeKey); yield return Frames(4); }
            yield return Tap(Keys.rKey);
            yield return Until(() => !Free, "the table");
            yield return Write(word);
            yield return Click("SEND");
            yield return Until(() => !Shows("The DM considers your words"), "the answer", 1800);
            while (!Free) { yield return Tap(Keys.escapeKey); yield return Frames(4); }
            Assert.That((Now().Gold, Now().Health), Is.EqualTo((before.Gold, before.Health)), $"{Apart(Rig.position, middle):0.0} m from the middle of the {where}, outside");

            yield return Into(house);
            var host = Game.HostOf(house, out var refusal);
            Assert.That(host, Is.Not.Null, refusal);
            before = Now();
            if (where == "shop")
            {
                Game.ChooseTrader(host.Id.Value);
                yield return WalkTo(Beside(ActorView.Of(host.Id.Value).position, 2.4f), 0.4f);
                var row = Game.ReadTradeState().MerchantItems.Where(item => item.UnitPrice > 0).OrderBy(item => item.UnitPrice).First();
                var result = Game.ExecuteTrade(new Presentation.Ember.UI.TradeActionRequest(Presentation.Ember.UI.TradeActionKind.Buy, row.TemplateId, row.ItemId, 1, row.UnitPrice));
                Assert.That((result.Success, before.Gold - World.PlayerGold), Is.EqualTo((true, row.UnitPrice)), result.Message);
                yield break;
            }
            yield return WalkTo(new Vector3(middle.x, 0f, middle.z), 0.9f, () => EmberPlayerInteractRaycaster.Prompt.Contains("gold"));
            // Whoever stands before one is spoken to. For what the room offers one turns to where nobody stands.
            var room = Object.FindObjectsByType<RuntimeServiceRoom>(FindObjectsSortMode.None).First(service => service.House == house);
            for (int turn = 0; turn < 32 && !EmberPlayerInteractRaycaster.Prompt.Contains("gold"); turn++)
            {
                if (turn % 8 == 7) // whoever stands at one's elbow is there whichever way one turns
                    yield return WalkTo(Plan.Room(house).Select(Spot).Where(spot => room.InReach(spot) && Touching(spot + Vector3.up * 0.1f) == "nothing")
                        .OrderByDescending(spot => ActorView.Shown.Min(view => Apart(view.transform.position, spot))).First(), 0.3f);
                yield return Face(Rig.position + Quaternion.Euler(0f, turn * 45f, 0f) * Vector3.forward);
                yield return Frames(12);
            }
            yield return Until(() => EmberPlayerInteractRaycaster.Prompt.Contains("gold"), "the offer, not " + EmberPlayerInteractRaycaster.Prompt);
            yield return Tap(Keys.eKey);
            if (where == "inn") // a night is offered first, with its price
            {
                yield return Until(() => Shows("RENT FOR ONE NIGHT"), "the offer of the room");
                Assert.That(World.PlayerGold, Is.EqualTo(before.Gold), "nothing is paid by asking");
                yield return Click("RENT FOR ONE NIGHT");
            }
            yield return Until(() => World.PlayerGold < before.Gold, "the coin to change hands");
            yield return Frames(30);
            Assert.That(before.Gold - World.PlayerGold, Is.EqualTo(where == "temple" ? 8 : 5));
            Assert.That(Hero.Vitals.Health.Current, Is.EqualTo(Hero.Vitals.Health.Max));
            Assert.That(Now().Hour - before.Hour, Is.InRange(where == "inn" ? 8 : 0, where == "inn" ? 9 : 1));
        }

        private static Transform Eye => Rig.GetComponentInChildren<UnityEngine.Camera>().transform;
    }
}
