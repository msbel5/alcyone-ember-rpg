using System;
using System.Collections.Generic;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Quest;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>
    /// The shut door of the last room, for whoever has the copper read. One looks at it, turns a key in it or leaves in its stone what
    /// the copper asks for. Every other seal opens for its key alone and has no page. What it costs is told before, by the rule that
    /// takes it, and only a yes to that takes it.
    /// </summary>
    public static class SealRules
    {
        private const float Reach = 3f;
        private static readonly Deed[] Ways = { Deed.Look, Deed.Unlock, Deed.Give };

        public static FixtureId IdOf(ulong delve) => new FixtureId(delve, FixtureId.NoHouse, FixtureKind.Seal, 0);

        public static bool IsInReach(DeedScene at)
        {
            var ground = DelveGround.For(at.Town.Plan.Seed);
            foreach (var passage in ground.Passages)
            {
                if (!passage.Sealed) continue;
                var (x, z) = ground.ToTown((passage.X, passage.Z));
                if ((x - at.X) * (x - at.X) + (z - at.Z) * (z - at.Z) < Reach * Reach) return true;
            }
            return false;
        }

        public static IReadOnlyList<Deed> Deeds(DeedScene at) => LastWatch.Waits(at.World, at.Town.Town.Value) ? Ways : Array.Empty<Deed>();

        public static DeedVerdict Judge(DeedScene at, DeedCommand wish)
        {
            if (!LastWatch.Waits(at.World, at.Town.Town.Value) || !wish.Target.Equals(IdOf(at.Town.Town.Value))) return DeedVerdict.Refuse("elsewhere", "That is not here.");
            if (!IsInReach(at)) return DeedVerdict.Refuse("far", "Get closer first.");
            switch (wish.Verb)
            {
                case Deed.Look: return DeedVerdict.Fine;
                case Deed.Unlock:
                    return at.World.PlayerInventory.Contains(WorldItemCatalog.TarnishedKeyTemplateId) ? DeedVerdict.Warn("The door opens, and the Warden comes. You can still fall back through this door: it does not follow.")
                        : DeedVerdict.Refuse("no_key", "You have no key for it. It lies somewhere in these halls.");
                case Deed.Give:
                    return at.World.MainQuest.HeardWitness ? DeedVerdict.Warn(LastWatch.PriceInWords(at.Actor))
                        : DeedVerdict.Refuse("untold", LastWatch.Missing + " Whoever reads old script may know what it said, and tell it to somebody they have reason to trust.");
                default: return DeedVerdict.Refuse("unknown", "The stone does not give way to that.");
            }
        }

        public static DeedResult Do(DeedScene at, DeedCommand wish)
        {
            ulong site = at.Town.Town.Value;
            switch (wish.Verb)
            {
                case Deed.Look: return new DeedResult(true, "ok", LastWatch.BeforeTheSeal(at.World, site));
                case Deed.Give: return LastWatch.TryLayToRest(at.World, site, at.Actor) ? new DeedResult(true, "ok", "The stone takes it.") : new DeedResult(false, "refused", "The stone stays as it is.");
                default: return DelveSiteRules.TryOpenDoor(at.World, site, out string line) ? new DeedResult(true, "ok", line ?? "It is open.") : new DeedResult(false, "locked", "It stays shut.");
            }
        }
    }
}
