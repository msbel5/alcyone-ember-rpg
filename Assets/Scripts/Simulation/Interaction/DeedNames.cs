using System;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>Things and deeds in words, for the line under the crosshair, the buttons of a page and the answers of the DM.</summary>
    public static class DeedNames
    {
        /// <summary>"the tavern door", "Mira's chest", "the well". Only names the player has learned.</summary>
        public static string Of(DeedScene at, TownThing thing)
        {
            switch (thing.Id.Kind)
            {
                case FixtureKind.Seat: return "the bench";
                case FixtureKind.Well: return "the well";
                case FixtureKind.Table when thing.House < 0: return "the long table";
                default: return Household.NameOf(at.World, at.Town, thing.House, thing.Id.Kind.ToString().ToLowerInvariant());
            }
        }

        /// <summary>The same by its address.</summary>
        public static string Of(DeedScene at, FixtureId id)
            => id.Kind == FixtureKind.Animal ? "the " + AnimalRules.Find(at, id)?.Kind : id.Kind == FixtureKind.Crop ? CropRules.NameOf(at, id) : id.Kind == FixtureKind.Seal ? "the sealed door"
                : TownThings.TryFind(at.Town, id, out var thing) ? Of(at, thing) : "it";

        public static string Phrase(Deed verb, string thing)
        {
            switch (verb)
            {
                case Deed.Look: return (thing.EndsWith("window", StringComparison.Ordinal) ? "Look through " : thing.EndsWith("chest", StringComparison.Ordinal) ? "Look into " : "Look at ") + thing;
                case Deed.Knock: return "Knock on " + thing;
                case Deed.AskIn: return "Ask to come in";
                case Deed.Shut: return "Shut " + thing;
                case Deed.Unlock: return "Unlock " + thing + " with a key";
                case Deed.Pick: return "Pick the lock of " + thing;
                case Deed.Force: return "Force " + thing;
                case Deed.Put: return "Put something on " + thing;
                case Deed.Sit: return "Sit down on " + thing;
                case Deed.Rise: return "Get up";
                case Deed.Sleep: return "Lie down in " + thing;
                case Deed.Drink: return "Drink from " + thing;
                case Deed.Pet: return "Pet " + thing;
                case Deed.Give: return "Leave a part of your life in its stone";
                case Deed.Lead: return "Lead " + thing + " along";
                case Deed.Reap: return "Reap " + thing + " for the town";
                default: return verb + " " + thing;
            }
        }
    }
}
