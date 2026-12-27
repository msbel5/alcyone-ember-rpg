using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>Coming near an animal. A tame one may be touched when it trusts, and what one does stays with it. The wild
    /// ones let nobody near.</summary>
    public static class AnimalRules
    {
        private const float Reach = 3.5f; // an arm and a step, and the animal shifts about its spot by a metre
        private const int Trusting = 3, Follows = 1, MostTrust = 5, ShyMinutes = 120;

        public static FixtureId IdOf(TownScene town, AmbientCritter animal) => new FixtureId(town.Town.Value, FixtureId.NoHouse, FixtureKind.Animal, TownAnimals.NumberOf(animal));

        public static bool IsTame(AmbientCritter animal) => animal.Kind == "cat" || animal.Kind == "goat";

        public static AmbientCritter Find(DeedScene at, FixtureId id)
        {
            var site = Residents.SiteOf(at.Town.Town);
            return id.Town != at.Town.Town.Value ? null : at.World.Critters.Find(animal => animal.SiteId.Equals(site) && TownAnimals.NumberOf(animal) == id.Number);
        }

        public static bool IsInReach(DeedScene at, AmbientCritter animal)
        {
            float x = animal.Cell.X - at.Town.Centre.X - at.X, z = animal.Cell.Y - at.Town.Centre.Y - at.Z;
            return x * x + z * z < Reach * Reach && at.Town.HouseOf(animal.Cell) == at.House;
        }

        /// <summary>The nearest one a sentence speaks of: "the cat", "the animal".</summary>
        public static AmbientCritter Named(DeedScene at, string words)
        {
            var site = Residents.SiteOf(at.Town.Town);
            foreach (var animal in at.World.Critters)
                if (animal.SiteId.Equals(site) && IsInReach(at, animal) && Regex.IsMatch(words, $@"\b(?:{animal.Kind}|animal|beast{(animal.Kind == "cat" ? "|kitty|kitten" : "")})\b")) return animal;
            return null;
        }

        public static DeedVerdict Judge(DeedScene at, DeedCommand wish)
        {
            var animal = Find(at, wish.Target);
            if (animal == null) return DeedVerdict.Refuse("gone", "It is not here any more.");
            if (!IsInReach(at, animal)) return DeedVerdict.Refuse("far", "Get closer first.");
            if (wish.Verb == Deed.Look) return DeedVerdict.Fine;
            if (wish.Verb != Deed.Pet && wish.Verb != Deed.Lead) return DeedVerdict.Refuse("unknown", "It would not understand.");
            if (!IsTame(animal)) return DeedVerdict.Refuse("wild", animal.Kind == "rat" ? "It is gone before your hand is near." : "It lets nobody come near.");
            if (wish.Verb == Deed.Lead && animal.StrayedAt == 0L) return DeedVerdict.Refuse("home", $"The {animal.Kind} is where it belongs.");
            if (wish.Verb == Deed.Lead && animal.Led) return DeedVerdict.Refuse("led", "It is coming along already.");
            if (animal.ShyUntil > at.World.Time.TotalMinutes) return DeedVerdict.Refuse("shy", $"The {animal.Kind} keeps its distance from you.");
            if (wish.Verb == Deed.Lead)
                return animal.Trust >= Follows ? DeedVerdict.Fine : BaitOf(at) is { } bait ? DeedVerdict.Warn($"It does not know you, but it has smelled your {bait.DisplayName.ToLowerInvariant()}. One piece of it, and it follows you.")
                    : DeedVerdict.Refuse("strange", $"The {animal.Kind} does not know you. Win its trust, or hold out something it likes to eat.");
            return animal.Trust >= Trusting ? DeedVerdict.Fine : DeedVerdict.Dice(DeedRules.Odds(at, "animal_handling", "INS", at.Actor.Stats.Ins, 10 + animal.Trust * 12));
        }

        private static readonly string[] Baits = { "wheat", "apple", "carrot", "cabbage", "potato", "rye_bread", "bread" };

        // What the player has that is theirs, the cheapest first.
        private static EmberCrpg.Domain.Inventory.InventoryItem BaitOf(DeedScene at)
        {
            foreach (string food in Baits)
                foreach (var item in at.World.PlayerInventory.Items)
                    if (item.TemplateId == food && item.Owner.IsEmpty) return item;
            return null;
        }

        /// <summary>What the key does with this one: a stray that would come along is led, every other one is petted.</summary>
        public static Deed Offered(DeedScene at, AmbientCritter animal)
            => animal.StrayedAt != 0L && Judge(at, new DeedCommand(Deed.Lead, IdOf(at.Town, animal))).Possible ? Deed.Lead : Deed.Pet;

        /// <summary>One approach a day for as much trust as there is.</summary>
        public static string Situation(DeedScene at, DeedCommand wish)
            => $"deed/{wish.Verb}/{wish.Target.Value}/{at.World.Time.TotalMinutes / GameTime.MinutesPerDay}/trust{Find(at, wish.Target)?.Trust}";

        public static DeedResult Do(DeedScene at, DeedCommand wish, bool success)
        {
            var animal = Find(at, wish.Target);
            if (wish.Verb == Deed.Look) return new DeedResult(true, "ok", $"A {animal.Kind}. " + (animal.Trust >= Trusting ? "It knows you." : IsTame(animal) ? "It watches your hands." : "It is ready to run."));
            if (wish.Verb == Deed.Lead)
            {
                if (animal.Trust < Follows) at.World.PlayerInventory.TryRemove(BaitOf(at).Id, 1);
                animal.Led = true;
                return new DeedResult(true, "ok", $"The {animal.Kind} trots after you. Do not leave it behind.");
            }
            if (success)
            {
                animal.Trust = Math.Min(MostTrust, animal.Trust + 1);
                return new DeedResult(true, "ok", animal.Kind == "cat" ? animal.Trust >= Trusting ? "The cat walks round your legs and purrs." : "The cat sniffs at your hand and lets you scratch its head."
                    : animal.Trust >= Trusting ? "The goat leans against you." : "The goat holds still and chews.");
            }
            animal.Trust = Math.Max(-3, animal.Trust - 1);
            animal.ShyUntil = at.World.Time.TotalMinutes + ShyMinutes;
            for (int i = 0; i < 5; i++) // away from the hand
                animal.Cell = MovementService.StepToward(animal.Cell, animal.Cell.Translate(Math.Sign(animal.Cell.X - at.Cell.X) * 5 + 1, Math.Sign(animal.Cell.Y - at.Cell.Y) * 5), at.World.NavView);
            return new DeedResult(true, "failed", animal.Kind == "cat" ? "It hisses, strikes at your hand and is gone." : "The goat starts and trots off.");
        }

        /// <summary>What the last theft from the town store left behind, for a day: a gnawed sack, or null.</summary>
        public static WorldEvent TraceOf(WorldState world, SiteId site)
        {
            for (int i = world.Events.Events.Count - 1; i >= 0; i--)
            {
                var known = world.Events.Events[i];
                if (world.Time.TotalMinutes - known.Tick.TotalMinutes > GameTime.MinutesPerDay) return null;
                if (known.Kind == WorldEventKind.VerminTheft && known.SiteId.Equals(site)) return known;
            }
            return null;
        }
    }
}
