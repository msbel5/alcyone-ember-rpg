using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Rng;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>
    /// The one way anything is done to a door, a chest or a loose thing. The key, typed words and a page all end here, so
    /// the same wish meets the same reach, owner, price and dice. <see cref="Judge"/> says what would happen and changes
    /// nothing. <see cref="Do"/> asks it again and only then acts, all of it or nothing.
    /// </summary>
    public static class DeedRules
    {
        public static DeedVerdict Judge(DeedScene at, DeedCommand wish)
        {
            if (at?.Actor == null || !at.Actor.IsAlive) return DeedVerdict.Refuse("nobody", "There is no one to do that.");
            if (wish.Target.IsEmpty) return LooseItemRules.Judge(at, wish);
            DeedVerdict verdict;
            if (wish.Target.Kind == FixtureKind.Animal) verdict = AnimalRules.Judge(at, wish);
            else if (wish.Target.Kind == FixtureKind.Crop) verdict = CropRules.Judge(at, wish);
            else if (wish.Target.Kind == FixtureKind.Seal) verdict = SealRules.Judge(at, wish);
            else
            {
                if (!TownThings.TryFind(at.Town, wish.Target, out var thing)) return DeedVerdict.Refuse("elsewhere", "That is not here.");
                if (wish.Verb != Deed.Rise && !at.Reaches(thing)) return DeedVerdict.Refuse("far", "Get closer first.");
                verdict = JudgeThing(at, thing, wish);
            }
            return verdict.Possible && verdict.Chance > 0 && Tried(at, wish) is { } before
                ? DeedVerdict.Refuse("tried", $"You already tried this. {before}") : verdict;
        }

        private static DeedVerdict JudgeThing(DeedScene at, TownThing thing, DeedCommand wish)
        {
            switch (thing.Id.Kind)
            {
                case FixtureKind.Door: return DoorRules.Judge(at, thing, wish);
                case FixtureKind.Window: return WindowRules.Judge(at, thing, wish);
                case FixtureKind.Chest: return ChestRules.Judge(at, thing, wish);
                case FixtureKind.Table: return LooseItemRules.JudgeTable(at, thing, wish);
                case FixtureKind.Shelf: return ShelfRules.Judge(at, thing, wish);
                default: return ComfortRules.Judge(at, thing, wish);
            }
        }

        public static DeedResult Do(DeedScene at, DeedCommand wish)
        {
            var verdict = Judge(at, wish);
            if (!verdict.Possible) return new DeedResult(false, verdict.Reason, verdict.Refusal);
            if (verdict.NeedsConsent && !wish.Agreed) return new DeedResult(false, "consent", verdict.Stakes);
            if (wish.Target.IsEmpty) return LooseItemRules.Do(at, wish);

            TownThings.TryFind(at.Town, wish.Target, out var thing);
            bool success = true;
            string check = null;
            if (verdict.Chance > 0)
            {
                int roll = Roll(at, wish);
                success = roll <= verdict.Chance;
                check = $"  [{verdict.Skill} · {verdict.Attribute} · d100 {roll} vs {verdict.Chance} · {(success ? "success" : "failure")}]";
            }
            string situation = Situation(at, wish); // as it was before
            var result = wish.Target.Kind == FixtureKind.Animal ? AnimalRules.Do(at, wish, success)
                : wish.Target.Kind == FixtureKind.Crop ? CropRules.Do(at, wish) : wish.Target.Kind == FixtureKind.Seal ? SealRules.Do(at, wish) : DoThing(at, thing, wish, success);
            if (verdict.Chance > 0) Ledger(at).MarkDialogueSeen(situation + "=" + result.Text);
            return new DeedResult(result.Done, success ? result.Reason : "failed", result.Text + check, result.Crime);
        }

        private static DeedResult DoThing(DeedScene at, TownThing thing, DeedCommand wish, bool success)
        {
            switch (thing.Id.Kind)
            {
                case FixtureKind.Door: return DoorRules.Do(at, thing, wish, success);
                case FixtureKind.Window: return WindowRules.Do(at, thing, wish);
                case FixtureKind.Chest: return ChestRules.Do(at, thing, wish, success);
                case FixtureKind.Table: return LooseItemRules.PutOn(at, thing, wish);
                case FixtureKind.Shelf: return ShelfRules.Do(at, thing, wish);
                default: return ComfortRules.Do(at, thing, wish);
            }
        }

        // ── one check for one situation. Saying it differently, waiting or loading is not a new one. Another tool, a
        // mended lock or a new act of the story is. The dialogue set is saved whole, so it keeps "situation=what happened".

        private static Domain.Memory.ActorMemory Ledger(DeedScene at) => (at.World.NpcMemory ??= new Domain.Memory.NpcMemoryStore()).GetOrCreate(at.Actor.Id);

        private static string Situation(DeedScene at, DeedCommand wish)
        {
            if (wish.Target.Kind == FixtureKind.Animal) return AnimalRules.Situation(at, wish);
            string of = wish.Verb == Deed.AskIn ? "act" + at.World.MainQuest.Act
                : at.World.PlayerInventory?.FindById(wish.Item)?.TemplateId ?? (wish.Verb == Deed.Pick ? DoorRules.PicksOf(at)?.TemplateId : null) ?? "hands";
            return $"deed/{wish.Verb}/{wish.Target.Value}/{at.World.Fixtures.Find(wish.Target)?.Mended ?? 0}/{of}";
        }

        private static string Tried(DeedScene at, DeedCommand wish)
        {
            string key = Situation(at, wish) + "=";
            return Ledger(at).DialogueSeen.FirstOrDefault(entry => entry.StartsWith(key, StringComparison.Ordinal))?.Substring(key.Length);
        }

        private static int Roll(DeedScene at, DeedCommand wish)
            => new XorShiftRng(unchecked((uint)at.World.RoomSeed ^ Fnv1a.Fold32(Fnv1a.OffsetBasis32, Situation(at, wish)))).RollPercent();

        /// <summary>The body and what it has learned, in a hundred.</summary>
        internal static (string Skill, string Attribute, int Chance) Odds(DeedScene at, string skill, string attribute, int value, int more = 0)
            => (skill.Replace('_', ' '), attribute, Math.Max(5, Math.Min(95, value + more
                + (Array.IndexOf(at.World.PlayerProfile?.SkillIds ?? Array.Empty<string>(), skill) >= 0 ? 10 : 0))));

        /// <summary>The record of a thing that is about to change, with the one of the house who will look after it.</summary>
        internal static FixtureState Change(DeedScene at, TownThing thing)
        {
            var state = at.World.Fixtures.Touch(thing.Id);
            state.ChangedAt = at.World.Time.TotalMinutes;
            state.ChangedBy = at.Actor.Id;
            state.Keeper = Household.KeeperOf(at.World, at.Town, thing.House)?.Id ?? default;
            return state;
        }

        internal static CrimeOutcome Commit(DeedScene at, TownThing thing, PropertyCrime kind, string deed, int fine, string sound = null, int earshot = 0,
            GridPosition? through = null)
        {
            ulong house = at.Town.KeyOf(thing.House);
            string matter = PropertyCrimeRules.MatterOf(at.World, kind, house, deed, at.World.Time);
            var outcome = PropertyCrimeRules.Commit(at.World, kind, house, Household.KeeperOf(at.World, at.Town, thing.House), deed, fine, at.Cell, at.World.Time, at.Present, sound, earshot, through);
            if (outcome == CrimeOutcome.NoCrime) return outcome;
            var state = at.World.Fixtures.Touch(thing.Id);
            if (state.Damage != FixtureDamage.None || state.Open || state.Locked == false) // a lock that held shows nothing
                state.Trace = new CrimeTrace { Matter = matter, Deed = deed, Fine = fine, At = at.World.Time.TotalMinutes, By = at.Actor.Id };
            FirstReaction.Startle(at, thing.House, kind, matter);
            return outcome;
        }

        /// <summary>The same by its address. Empty for what is not here.</summary>
        public static IReadOnlyList<Deed> DeedsFor(DeedScene at, FixtureId id)
            => id.Kind == FixtureKind.Crop ? CropRules.Deeds(at, id) : id.Kind == FixtureKind.Seal ? SealRules.Deeds(at) : TownThings.TryFind(at.Town, id, out var thing) ? DeedsFor(at, thing) : Array.Empty<Deed>();

        /// <summary>What to offer for the thing at hand: the plain deed first, then every other one it knows.</summary>
        public static IReadOnlyList<Deed> DeedsFor(DeedScene at, TownThing thing)
        {
            switch (thing.Id.Kind)
            {
                case FixtureKind.Door: return DoorRules.Deeds(at, thing);
                case FixtureKind.Window: return WindowRules.Deeds(at, thing);
                case FixtureKind.Chest: return ChestRules.Deeds(at, thing);
                case FixtureKind.Table: return new[] { Deed.Put };
                case FixtureKind.Shelf: return new[] { Deed.Look };
                default: return ComfortRules.Deeds(at, thing);
            }
        }
    }
}
