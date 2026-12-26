#if UNITY_EDITOR
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Actors.Actions;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Living.Actions;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Interaction.DeedStage;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Interaction
{
    /// <summary>The owner's finding of 26 December: one stood in the wheat and could do nothing with it.</summary>
    public sealed class CropRulesTests
    {
        // A step beside a bed of the town, with this much grown in it.
        private static (SoilComponent Bed, FixtureId Id) AtABed(DomainSimulationAdapter adapter, string stage)
        {
            var world = adapter.World;
            var site = Residents.SiteOf(adapter.Town.Town);
            var bed = world.Soils.Rows.Select(row => row.Value).First(soil => soil.SiteId.Equals(site) && soil.HasPlant);
            world.Plants.TryGet(bed.PlantId, out var plant);
            world.Plants.Replace(plant.Id, plant.WithStage(new PlantStageId(stage)));
            adapter.StandAt(bed.Position.X - adapter.Town.Centre.X, bed.Position.Y - adapter.Town.Centre.Y + 1.4f);
            return (bed, CropRules.IdOf(adapter.Town.Town.Value, bed.Id));
        }

        private static int InStore(WorldState world, SoilComponent bed) => world.Stockpiles.Where(pile => pile.SiteId.Equals(bed.SiteId)).Sum(pile => pile.Get("wheat"));

        private static ActorRecord FarmerBeside(DomainSimulationAdapter adapter, SoilComponent bed)
        {
            var farmer = adapter.World.Actors.Records.First(actor => actor.IsAlive && actor.Role != ActorRole.Player && FarmOperations.IsFarmer(actor) && adapter.Town.HouseOf(actor.Home) >= 0);
            farmer.ApplyActionState(default);
            farmer.MoveTo(bed.Position.Translate(1, 0));
            return farmer;
        }

        [Test]
        public void ReapedForTheTown_ItIsInTheStore_AndATenthIsTheReapers()
        {
            var adapter = Begin(out var world);
            var (bed, id) = AtABed(adapter, "ripe");
            var farmer = FarmerBeside(adapter, bed);
            var offer = adapter.OfferOf(id);
            Assert.That((offer.Verb, offer.Prompt, offer.Obstacle, offer.HasMore), Is.EqualTo((Deed.Reap, "Reap the wheat for the town", (string)null, true)));
            int whole = FarmOperations.YieldOf(bed), before = InStore(world, bed), mine = (whole + 9) / 10;
            var done = adapter.Do(new DeedCommand(Deed.Reap, id));
            Assert.That((done.Done, done.Crime), Is.EqualTo((true, CrimeOutcome.NoCrime)), done.Text);
            Assert.That((InStore(world, bed) - before, CountOf(world, "wheat")), Is.EqualTo((whole - mine, mine)), "not one measure more than grew there");
            Assert.That(world.PlayerInventory.Items.Single(item => item.TemplateId == "wheat").Owner.IsEmpty, Is.True, "the share is one's own");
            Assert.That(world.Plants.TryGet(bed.PlantId, out _), Is.False);
            Assert.That(world.NpcMemory.GetOrCreate(farmer.Id).Events.Count(fact => fact.SubjectId == "you helped us bring in the wheat"), Is.EqualTo(1));

            Assert.That(adapter.OfferOf(id).Prompt, Is.Null, "a bare bed offers nothing");
            var again = adapter.Do(new DeedCommand(Deed.Reap, id));
            Assert.That((again.Done, again.Reason, InStore(world, bed) - before), Is.EqualTo((false, "bare", whole - mine)));
        }

        [Test]
        public void CutForOneself_ItIsTheft_AndToldBefore()
        {
            var adapter = Begin(out var world);
            var (bed, id) = AtABed(adapter, "ripe");
            var farmer = FarmerBeside(adapter, bed);
            int whole = FarmOperations.YieldOf(bed), before = InStore(world, bed);
            var asked = adapter.Do(new DeedCommand(Deed.Take, id));
            Assert.That((asked.Done, asked.Reason, CountOf(world, "wheat")), Is.EqualTo((false, "consent", 0)));
            Assert.That(asked.Text, Does.Contain("theft"));

            var done = Do(adapter, Deed.Take, id);
            Assert.That(done.Crime, Is.EqualTo(CrimeOutcome.Seen), "the farmer stood beside it");
            var stolen = world.PlayerInventory.Items.Single(item => item.TemplateId == "wheat");
            Assert.That((stolen.Quantity, stolen.Owner.IsEmpty, InStore(world, bed)), Is.EqualTo((whole, false, before)));
            Assert.That(world.NpcMemory.GetOrCreate(farmer.Id).Events.Any(PropertyCrimeRules.Is), Is.True);
        }

        [TestCase("seed", "in 2 days")]
        [TestCase("sprout", "by tomorrow")]
        public void WhatIsGreen_IsLookedAt_AndSaysWhenItIsRipe(string stage, string when)
        {
            var adapter = Begin(out var world);
            var (bed, id) = AtABed(adapter, stage);
            Assert.That((adapter.OfferOf(id).Prompt, adapter.OfferOf(id).HasMore), Is.EqualTo(("Look at the wheat", false)));
            Assert.That(adapter.Do(new DeedCommand(Deed.Look, id)).Text, Does.Contain("ripe " + when));
            foreach (var verb in new[] { Deed.Reap, Deed.Take })
            {
                var refused = Do(adapter, verb, id);
                Assert.That((refused.Done, refused.Reason), Is.EqualTo((false, "green")));
                Assert.That(refused.Text, Does.Contain(when));
            }
            Assert.That(world.Plants.TryGet(bed.PlantId, out _), Is.True);
            adapter.StandAt(bed.Position.X - adapter.Town.Centre.X, bed.Position.Y - adapter.Town.Centre.Y + 6f);
            Assert.That((adapter.Reaches(id), adapter.Do(new DeedCommand(Deed.Look, id)).Reason), Is.EqualTo((false, "far")));
        }

        [TestCase("I harvest the wheat", "You reap the wheat")]
        [TestCase("I help with the harvest", "You reap the wheat")]
        [TestCase("I reap the field", "You reap the wheat")]
        [TestCase("I look at the crops", "Ripe wheat")]
        [TestCase("I take the wheat", "theft")]
        [TestCase("I pick the crops", "theft")]
        public void ASentence_DoesWhatTheKeyDoes(string words, string told)
        {
            var adapter = Begin(out var world);
            var (bed, _) = AtABed(adapter, "ripe");
            string line = adapter.ConsultFate(words);
            Assert.That(line, Does.Contain(told));
            Assert.That(world.Plants.TryGet(bed.PlantId, out _), Is.EqualTo(!told.StartsWith("You reap")));
            if (told != "theft") return;
            Assert.That(adapter.ConsultFate("I take the wheat anyway"), Does.Contain("all for you"));
            Assert.That(CountOf(world, "wheat"), Is.EqualTo(FarmOperations.YieldOf(bed)));
        }

        [TestCase("I harvest the souls of the wicked")]
        [TestCase("Do they harvest the wheat here?")]
        [TestCase("I do not cut the wheat")]
        public void OtherSentences_CutNothing(string words)
        {
            var adapter = Begin(out var world);
            var (bed, _) = AtABed(adapter, "ripe");
            adapter.ConsultFate(words);
            Assert.That((world.Plants.TryGet(bed.PlantId, out _), CountOf(world, "wheat")), Is.EqualTo((true, 0)));
        }

        /// <summary>A farmer who was on the way to that very bed finds it bare, and goes to other work.</summary>
        [Test]
        public void TheFarmerWhoComesTooLate_IsNotStuck()
        {
            var adapter = Begin(out var world);
            var site = Residents.SiteOf(adapter.Town.Town);
            foreach (var row in world.Plants.Rows.ToList()) world.Plants.Replace(row.Key, row.Value.WithStage(new PlantStageId("ripe")));
            ActorRecord farmer = null;
            for (int minute = 0; minute < 600 && farmer == null; minute++)
            {
                adapter.AdvanceTick(adapter.TickIndex + 1);
                farmer = world.Actors.Records.FirstOrDefault(actor => actor.ActionState.CurrentAction == ActorActionType.MoveToPlot && actor.ActionState.TargetSiteId.Equals(site));
            }
            Assert.That(farmer, Is.Not.Null, "somebody goes to the harvest");
            world.Reservations.TryGetByActor(farmer.Id.Value, out var claim);
            Assert.That(FarmOperations.TryParsePlotKey(claim.ItemTag, out var plot) && world.Soils.TryGet(plot, out var bed) && bed.HasPlant, Is.True);
            world.Soils.TryGet(plot, out bed);
            adapter.StandAt(bed.Position.X - adapter.Town.Centre.X + 1f, bed.Position.Y - adapter.Town.Centre.Y);
            Assert.That(adapter.Do(new DeedCommand(Deed.Reap, CropRules.IdOf(adapter.Town.Town.Value, plot))).Done, Is.True);
            for (int minute = 0; minute < 40; minute++) adapter.AdvanceTick(adapter.TickIndex + 1);
            Assert.That(world.Reservations.TryGetByActor(farmer.Id.Value, out var later) && later.ItemTag == claim.ItemTag && later.Id == claim.Id, Is.False, "the claim to a bare bed is given up");
        }
    }
}
#endif
