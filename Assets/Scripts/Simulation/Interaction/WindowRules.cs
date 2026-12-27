using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>A window is for looking, for air and for being broken. It is too small and too high to climb through.</summary>
    internal static class WindowRules
    {
        private const int GlassIsHeard = 12;

        public static IReadOnlyList<Deed> Deeds(DeedScene at, TownThing window)
        {
            var state = at.StateOf(window);
            if (state?.Damage == FixtureDamage.Broken) return new[] { Deed.Look };
            if (at.House != window.House) return state?.Open == true ? new[] { Deed.Look } : new[] { Deed.Look, Deed.Break };
            return new[] { state?.Open == true ? Deed.Shut : Deed.Open, Deed.Look, Deed.Break };
        }

        public static DeedVerdict Judge(DeedScene at, TownThing window, DeedCommand wish)
        {
            var state = at.StateOf(window);
            bool inside = at.House == window.House, open = state?.Open == true;
            if (wish.Verb == Deed.Look) return DeedVerdict.Fine;
            if (state?.Damage == FixtureDamage.Broken) return DeedVerdict.Refuse("broken", "There is no glass left in it.");
            switch (wish.Verb)
            {
                case Deed.Open:
                    if (open) return DeedVerdict.Refuse("open", "It is open.");
                    return inside ? DeedVerdict.Fine : DeedVerdict.Refuse("latched", "It is latched on the inside.");
                case Deed.Shut:
                    return open ? DeedVerdict.Fine : DeedVerdict.Refuse("shut", "It is shut.");
                case Deed.Break:
                    if (inside && !HasSomethingHard(at, wish)) return DeedVerdict.Refuse("no_tool", "You would only cut your hand. Find something hard.");
                    return Household.KeeperOf(at.World, at.Town, window.House) == null ? DeedVerdict.Fine
                        : DeedVerdict.Warn($"This is {Household.NameOf(at.World, at.Town, window.House, "window")}. Breaking it is a crime, and it will be loud.");
                default: return DeedVerdict.Refuse("too_small", "A window is too small and too high for that.");
            }
        }

        // In the street a stone is always at hand.
        private static bool HasSomethingHard(DeedScene at, DeedCommand wish)
        {
            bool Hard(InventoryItem item) => item.IsEquipment || item.TemplateId == "whetstone" || item.TemplateId.EndsWith("_ingot");
            var chosen = at.World.PlayerInventory?.FindById(wish.Item);
            return chosen != null ? Hard(chosen) : at.World.PlayerInventory?.Items.Any(Hard) == true;
        }

        public static DeedResult Do(DeedScene at, TownThing window, DeedCommand wish)
        {
            switch (wish.Verb)
            {
                case Deed.Look: return new DeedResult(true, "ok", View(at, window));
                case Deed.Open:
                case Deed.Shut:
                    DeedRules.Change(at, window).Open = wish.Verb == Deed.Open;
                    return new DeedResult(true, "ok", wish.Verb == Deed.Open ? "You push the window open." : "You shut the window.");
                default:
                    var state = DeedRules.Change(at, window);
                    state.Open = false;
                    state.Damage = FixtureDamage.Broken;
                    string whose = Household.NameOf(at.World, at.Town, window.House, "window");
                    return new DeedResult(true, "ok", "The glass bursts and falls into the room.",
                        DeedRules.Commit(at, window, PropertyCrime.Damage, $"smash {whose}", PropertyCrimeRules.DamageFine, $"glass breaking at {Household.NameOf(at.World, at.Town, window.House)}", GlassIsHeard, Behind(at, window)));
            }
        }

        /// <summary>The spot on the other side of it, seen from where one stands.</summary>
        internal static GridPosition Behind(DeedScene at, TownThing window)
        {
            var wall = HouseShape.Walls(at.Town.Plan.Buildings[window.House]).Find(known => known.Number == window.Id.Number);
            bool inside = at.House == window.House;
            return at.Town.CellAt(window.X + (inside ? wall.OutX : -wall.OutX), window.Z + (inside ? wall.OutZ : -wall.OutZ), inside ? 0 : at.Floor);
        }

        /// <summary>Who and what one sees through it from the side one is on. Only what lies in the room behind it, and
        /// nothing in a dark one.</summary>
        private static string View(DeedScene at, TownThing window)
        {
            if (at.House == window.House)
            {
                var outside = at.World.Actors.Records.Where(person => IsPerson(at, person) && at.Town.HouseOf(person.Position) < 0
                    && person.Position.ChebyshevDistanceTo(at.Cell.On(0)) <= PlayerCrimeRules.SightCells).Take(3).Select(person => Name(at, person)).ToList();
                return outside.Count == 0 ? "The street is empty." : "Outside: " + string.Join(", ", outside) + ".";
            }
            var house = at.Town.Plan.Buildings[window.House];
            int hour = at.World.Time.Hour;
            if ((hour < 6 || hour >= 20) && !HouseLights.Lit(at.World, at.Town.Plan, at.Town.Centre, at.Town.Town).Contains(window.House)) return "It is dark in there.";
            var wall = HouseShape.Walls(house).Find(known => known.Number == window.Id.Number);
            float behindX = wall.GapX - wall.OutX * 0.6f, behindZ = wall.GapZ - wall.OutZ * 0.6f;
            bool InView(float x, float z) => HouseShape.IsInside(house, x, z, 0f) && HouseShape.IsOpenBetween(house, behindX, behindZ, x, z);
            var seen = at.World.Actors.Records.Where(person => IsPerson(at, person) && person.Position.Floor == house.Floor && InView(person.Position.X - at.Town.Centre.X - house.OriginX, person.Position.Y - at.Town.Centre.Y - house.OriginZ))
                .Select(person => Name(at, person) + (person.ActionState.CurrentAction == ActorActionType.Sleep ? ", asleep" : "")).ToList();
            var things = at.Town.Plan.Things(window.House).Where(piece => InView(piece.X, piece.Z)).Select(piece => piece.Thing == HouseThing.Crate ? "a chest" : piece.Thing == HouseThing.Bed ? "a bed" : piece.Thing == HouseThing.Stair ? "a stair" : "a table")
                .Distinct().ToList();
            return "You look inside. " + (seen.Count == 0 ? "Nobody is there" : string.Join("; ", seen)) + (things.Count == 0 ? "." : ". You make out " + string.Join(", ", things) + ".");
        }

        private static bool IsPerson(DeedScene at, ActorRecord person) => person.IsAlive && person.Role != ActorRole.Player && (at.Present == null || at.Present(person));

        private static string Name(DeedScene at, ActorRecord person) => Household.KnowsVisitor(at.World, person.Id) ? person.Name : "somebody you do not know";
    }
}
