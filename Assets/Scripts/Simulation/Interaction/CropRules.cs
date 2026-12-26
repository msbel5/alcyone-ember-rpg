using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Composition;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Living.Actions;

namespace EmberCrpg.Simulation.Interaction
{
    /// <summary>What grows in the beds of a town. Whoever reaps it does what the farmers do: it goes to the store all of them
    /// eat from, and one measure in ten is the reaper's. Whoever cuts it for themselves takes the bread of the town.</summary>
    public static class CropRules
    {
        private const float Reach = 2.4f;
        private const int ReapersShare = 10, Sack = 8;
        private static readonly Deed[] Growing = { Deed.Look }, Ripe = { Deed.Reap, Deed.Take, Deed.Look }, Nobodys = { Deed.Take, Deed.Look };

        public static FixtureId IdOf(ulong town, WorldComponentId soil) => new FixtureId(town, FixtureId.NoHouse, FixtureKind.Crop, (int)(soil.Value & 0xFFF));

        /// <summary>What stands in the bed with this address, or null when it is bare.</summary>
        public static PlantComponent Find(DeedScene at, FixtureId id, out SoilComponent bed)
        {
            bed = id.Town != at.Town.Town.Value ? null : Beds(at).FirstOrDefault(soil => IdOf(id.Town, soil.Id).Equals(id));
            return PlantIn(at, bed);
        }

        private static IEnumerable<SoilComponent> Beds(DeedScene at)
        {
            var site = Residents.SiteOf(at.Town.Town);
            return at.World.Soils.Rows.Select(row => row.Value).Where(soil => soil.SiteId.Equals(site));
        }

        private static PlantComponent PlantIn(DeedScene at, SoilComponent bed) => bed != null && bed.HasPlant && at.World.Plants.TryGet(bed.PlantId, out var plant) ? plant : null;

        private static bool IsRipe(PlantComponent plant) => FarmOperations.IsHarvestable(WorldTickComposer.PlantSpecies, plant);

        private static float Far(DeedScene at, SoilComponent bed)
        {
            float x = bed.Position.X - at.Town.Centre.X - at.X, z = bed.Position.Y - at.Town.Centre.Y - at.Z;
            return (float)Math.Sqrt(x * x + z * z);
        }

        public static bool IsInReach(DeedScene at, FixtureId id) => Find(at, id, out var bed) != null && at.House < 0 && Far(at, bed) < Reach;

        /// <summary>The nearest bed in reach with something in it, and where it matters with something ripe. Empty for none.</summary>
        public static FixtureId Near(DeedScene at, bool ripe)
            => at.House >= 0 ? default : Beds(at).Where(bed => Far(at, bed) < Reach && PlantIn(at, bed) is { } plant && (!ripe || IsRipe(plant)))
                .OrderBy(bed => Far(at, bed)).Select(bed => IdOf(at.Town.Town.Value, bed.Id)).FirstOrDefault();

        public static string NameOf(DeedScene at, FixtureId id) => "the " + (Find(at, id, out _)?.SpeciesId ?? "field");

        public static IReadOnlyList<Deed> Deeds(DeedScene at, FixtureId id)
            => Find(at, id, out _) is not { } plant ? Array.Empty<Deed>() : !IsRipe(plant) ? Growing : EaterOf(at) != null ? Ripe : Nobodys;

        // Who speaks for the fields: a farmer of the town, else anybody who lives by them.
        private static ActorRecord EaterOf(DeedScene at)
        {
            var people = at.World.NpcSeeds.Where(seed => seed != null && seed.Home.Equals(at.Town.Town))
                .Select(seed => at.World.Actors.TryGet(Residents.BodyOf(seed.Id), out var person) && person.IsAlive ? person : null).Where(person => person != null).ToList();
            return people.Find(FarmOperations.IsFarmer) ?? people.FirstOrDefault();
        }

        public static DeedVerdict Judge(DeedScene at, DeedCommand wish)
        {
            var plant = Find(at, wish.Target, out var bed);
            if (bed == null) return DeedVerdict.Refuse("elsewhere", "That is not here.");
            if (at.House >= 0 || Far(at, bed) >= Reach) return DeedVerdict.Refuse("far", "Get closer first.");
            if (plant == null) return DeedVerdict.Refuse("bare", "The bed is bare. The farmers sow it again.");
            if (wish.Verb == Deed.Look) return DeedVerdict.Fine;
            if (wish.Verb != Deed.Reap && wish.Verb != Deed.Take) return DeedVerdict.Refuse("unknown", "One can reap it, or look at it.");
            if (!IsRipe(plant)) return DeedVerdict.Refuse("green", "It is not ripe yet. " + WhenRipe(plant));
            if (wish.Verb == Deed.Reap) return DeedVerdict.Fine;
            var owner = EaterOf(at);
            if (!at.World.PlayerInventory.HasRoomFor(Grain(plant, 1, default, owner))) return DeedVerdict.Refuse("full", "Your pack has no room for that.");
            return owner == null ? DeedVerdict.Fine : DeedVerdict.Warn($"The {plant.SpeciesId} is the bread of the town. Cutting it for yourself is theft.");
        }

        public static DeedResult Do(DeedScene at, DeedCommand wish)
        {
            var plant = Find(at, wish.Target, out var bed);
            if (wish.Verb == Deed.Look) return new DeedResult(true, "ok", Describe(plant, bed));
            var owner = wish.Verb == Deed.Take ? EaterOf(at) : null;
            int whole = FarmOperations.Reap(at.World, plant, bed, at.Actor.Id, at.World.Time);
            int mine = wish.Verb == Deed.Take ? whole : (whole + ReapersShare - 1) / ReapersShare;
            if (!at.World.PlayerInventory.HasRoomFor(Grain(plant, mine, default, owner))) mine = 0; // then all of it is for the town
            var grain = mine > 0 ? Grain(plant, mine, at.World.MintItem(), owner) : null;
            if (grain != null) at.World.PlayerInventory.TryAdd(grain);
            if (wish.Verb == Deed.Take)
                return new DeedResult(true, "ok", $"You cut the {plant.SpeciesId}: {whole} measures, all for you.", LooseItemRules.Steal(at, at.Town.Town.Value, owner, grain, (whole + Sack - 1) / Sack));
            FarmOperations.FindOrCreatePile(at.World, bed.SiteId).Add(plant.SpeciesId, whole - mine);
            RememberTheHelp(at, plant.SpeciesId);
            return new DeedResult(true, "ok", $"You reap the {plant.SpeciesId}: {whole} measures. "
                + (mine == 0 ? "Your pack is full, so all of it goes to the store of the town." : $"{whole - mine} go to the store of the town, {mine} {(mine == 1 ? "is" : "are")} your share."));
        }

        private static InventoryItem Grain(PlantComponent plant, int quantity, ItemId id, ActorRecord owner)
            => new InventoryItem(id, plant.SpeciesId, char.ToUpperInvariant(plant.SpeciesId[0]) + plant.SpeciesId.Substring(1), quantity, EquipmentSlot.None, 0, 0, owner?.Id ?? default);

        // The farmers who saw it speak of it later, once for each day.
        private static void RememberTheHelp(DeedScene at, string crop)
        {
            string words = $"you helped us bring in the {crop}";
            foreach (var person in at.World.Actors.Records)
            {
                if (!FarmOperations.IsFarmer(person) || !PlayerCrimeRules.CanBearWitness(person) || at.Present != null && !at.Present(person) || !PlayerCrimeRules.Sees(at.World, person, at.Cell)) continue;
                var memory = (at.World.NpcMemory ??= new NpcMemoryStore()).GetOrCreate(person.Id);
                if (memory.Events.Any(fact => fact.SubjectId == words && fact.Timestamp.TotalMinutes / GameTime.MinutesPerDay == at.World.Time.TotalMinutes / GameTime.MinutesPerDay)) continue;
                memory.RecordEvent(new InteractionEvent(at.World.Time, "witnessed", at.Actor.Id, words, NpcLocalVoice.Together, 0, person.Position));
            }
        }

        private static string Describe(PlantComponent plant, SoilComponent bed)
            => IsRipe(plant) ? $"Ripe {plant.SpeciesId}, some {FarmOperations.YieldOf(bed)} measures. The town lives on it."
                : (plant.StageId.Value == "seed" ? $"The {plant.SpeciesId} here is just sown. " : $"Green {plant.SpeciesId}, up to the knee. ") + WhenRipe(plant);

        private static string WhenRipe(PlantComponent plant)
        {
            var species = FarmOperations.SpeciesFor(WorldTickComposer.PlantSpecies, plant.SpeciesId);
            int days = -plant.DaysInStage;
            var stage = plant.StageId;
            while (species != null && species.TryGetStage(stage, out var now) && !now.IsHarvestable && species.TryGetNextStage(stage, out var next))
            {
                days += now.DaysToNextStage;
                stage = next.Id;
            }
            return days <= 1 ? "It will be ripe by tomorrow." : $"It will be ripe in {days} days.";
        }
    }
}
