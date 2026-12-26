#if UNITY_EDITOR
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Living;
using NUnit.Framework;
using static EmberCrpg.Tests.EditMode.Presentation.AdventureStage;

namespace EmberCrpg.Tests.EditMode.Presentation
{
    /// <summary>FRP-17 through the live adapter. How long a fight takes is measured in LiveFightRulesTests.</summary>
    public sealed class FightTests
    {
        [Test]
        public void TheSword_ReachesTheOneUnderTheCrosshair_AndNobodyElse()
        {
            var adapter = Begin(out var world);
            EnterTheDelve(adapter, world);
            var foe = Dweller(adapter, world);
            var at = Body(adapter, world);
            int health = foe.Vitals.Health.Current;

            foe.MoveTo(at.Translate(1, 0));
            Assert.That(adapter.StrikeAimed(default, 10), Is.False);
            Assert.That(WorldCombatFeedbackFeed.MyBlow, Is.EqualTo(Blow.Miss), "a swing at air says so, also beside an enemy");
            Assert.That(adapter.StrikeAimed(new ActorId(123456UL), 10), Is.False);

            foe.MoveTo(at.Translate(4, 0));
            Assert.That(adapter.StrikeAimed(foe.Id, 10), Is.False);
            Assert.That(WorldCombatFeedbackFeed.MyBlow, Is.EqualTo(Blow.OutOfReach));

            foe.MoveTo(at.Translate(2, 0));
            for (int y = -3; y <= 3; y++) world.Blocked.Add(at.Translate(1, y));
            Assert.That(adapter.StrikeAimed(foe.Id, 10), Is.False);
            Assert.That(WorldCombatFeedbackFeed.MyBlow, Is.EqualTo(Blow.OutOfReach), "a door between them stops the blade");
            Assert.That(foe.Vitals.Health.Current, Is.EqualTo(health));
        }

        [Test]
        public void ANeighbour_IsSparedOnce_AndTheSecondBlowIsACrime()
        {
            var adapter = Begin(out var world);
            var victim = Resident(adapter, world, NpcRole.Merchant);
            Walk(adapter, (0f, 0f));
            victim.MoveTo(Body(adapter, world).Translate(1, 0));
            int health = victim.Vitals.Health.Current;

            Assert.That(adapter.StrikeAimed(victim.Id, 10), Is.False);
            Assert.That(victim.Vitals.Health.Current, Is.EqualTo(health));
            Assert.That(world.PlayerBountyGold, Is.Zero, "a slip of the hand is no crime");
            adapter.StrikeAimed(victim.Id, 10);
            Assert.That(world.PlayerBountyGold, Is.GreaterThan(0));
        }

        // LAND-03: a miss, a blow the armour takes and a wound are three things to read, and the numbers are those of the world.
        [Test]
        public void ArmourThatTakesABlow_IsToldApartFromAMiss_AndLeavesAWayOut()
        {
            var adapter = Begin(out var world, classId: "diplomat");
            Walk(adapter, (0f, 6f));
            var guard = Resident(adapter, world, NpcRole.Guard);
            var bare = Resident(adapter, world, NpcRole.Merchant);
            world.PlayerGold = 500;
            int misses = 0, absorbed = 0, wounds = 0, offers = 0;
            foreach (var target in new[] { guard, bare })
                for (int swing = 0; swing < 60; swing++)
                {
                    target.MoveTo(Body(adapter, world).Translate(1, 0));
                    Hurt(target, target.Vitals.Health.Max);
                    adapter.StrikeAimed(target.Id, 6);
                    string line = adapter.CombatHud.LastEventLine;
                    int lost = target.Vitals.Health.Max - target.Vitals.Health.Current;
                    if (WorldCombatFeedbackFeed.MyBlow == Blow.Blocked && target.IsAlive && lost == 0)
                    {
                        absorbed++;
                        Assert.That((target, WorldCombatFeedbackFeed.MyBlowDamage), Is.EqualTo((guard, 0)), "only armour does that");
                        if (line.Contains("gold would still end this")) offers++;
                    }
                    else if (WorldCombatFeedbackFeed.MyBlow == Blow.Miss) { misses++; Assert.That(lost, Is.Zero); }
                    else if (WorldCombatFeedbackFeed.MyBlow == Blow.Hit) { wounds++; Assert.That(lost, Is.EqualTo(WorldCombatFeedbackFeed.MyBlowDamage).And.GreaterThan(0)); }
                }
            TestContext.WriteLine($"misses {misses}, taken by the armour {absorbed}, wounds {wounds}, offers {offers}");
            Assert.That(misses > 0 && absorbed > 5 && wounds > 5, Is.True, "all three happen");
            Assert.That(offers, Is.InRange(1, 3), "said when it is new, and not with every blow");
            Assert.That(guard.Armor, Is.EqualTo(12), "the armour of the watch stays what it is");

            // What was offered is open: the fine ends it, once.
            int fine = world.PlayerBountyGold, gold = world.PlayerGold;
            Assert.That(fine, Is.GreaterThan(0));
            var talk = adapter.GetDialogSource(guard.Id);
            string pay = talk.GetTopics().First(id => talk.GetTopicLabel(id).StartsWith("Here is your fine"));
            talk.SelectTopic(pay);
            talk.SelectTopic(pay);
            Assert.That((world.PlayerBountyGold, world.PlayerGold), Is.EqualTo((0, gold - fine)));
        }

        [Test]
        public void AFoe_LandsOneBlowPerBeat_AndNoneOnAPlayerWhoSteppedBack()
        {
            var adapter = Begin(out var world);
            EnterTheDelve(adapter, world);
            var player = Player(world);
            var foe = Dweller(adapter, world);
            var at = Body(adapter, world);
            foe.MoveTo(at.Translate(1, 0));
            float now = 50f;
            adapter.TickHostileAi(now);
            Assert.That(((ICombatScreenSource)adapter).ReadCombatScreenState().HasEncounter, Is.True, "coming close starts the fight");

            int strikes = WorldCombatFeedbackFeed.EnemyStrikeStamp, blows = WorldCombatFeedbackFeed.FoeBlowStamp;
            for (int i = 0; i < 300; i++)
            {
                Hurt(player, player.Vitals.Health.Max);
                adapter.TickWorldEncounter(now += 0.05f);
            }
            int landed = WorldCombatFeedbackFeed.EnemyStrikeStamp - strikes;
            Assert.That(landed, Is.InRange(5, 7), "fifteen seconds of one blow every 2.4 s");
            Assert.That(WorldCombatFeedbackFeed.FoeBlowStamp - blows, Is.EqualTo(landed));

            int windup = WorldCombatFeedbackFeed.WindupStamp;
            while (WorldCombatFeedbackFeed.WindupStamp == windup) adapter.TickWorldEncounter(now += 0.05f);
            strikes = WorldCombatFeedbackFeed.EnemyStrikeStamp;
            foe.MoveTo(at.Translate(4, 0)); // the player stepped away while the arm was drawn back
            Hurt(player, 20);
            while (WorldCombatFeedbackFeed.EnemyStrikeStamp == strikes) adapter.TickWorldEncounter(now += 0.05f);
            Assert.That(WorldCombatFeedbackFeed.FoeBlow, Is.EqualTo(Blow.OutOfReach));
            Assert.That(player.Vitals.Health.Current, Is.EqualTo(20));
        }

        [Test]
        public void SomeoneWithAFoeAtTheirHeels_TakesNoRoadAndNoBed_AndPaysForNeither()
        {
            var adapter = Begin(out var world);
            ulong home = adapter.CurrentSettlementKey;
            EnterTheDelve(adapter, world);
            var foe = Dweller(adapter, world);
            foe.MoveTo(Body(adapter, world).Translate(1, 0));
            Assert.That(adapter.IsPursued(out var why), Is.False, why);
            adapter.TickHostileAi(50f);
            ulong here = adapter.CurrentSettlementKey;
            var before = (world.PlayerGold, world.Time.TotalMinutes, world.IsShortAdventure);

            Assert.That(adapter.IsPursued(out why), Is.True);
            Assert.That(adapter.TryBeginTravel(home, out _, out var road), Is.False);
            Assert.That((road, adapter.TrySleepAtTavern()), Is.EqualTo((why, why)));
            Assert.That(why, Does.StartWith(foe.Name));
            Assert.That((world.PlayerGold, world.Time.TotalMinutes, world.IsShortAdventure), Is.EqualTo(before));
            Assert.That(adapter.CurrentSettlementKey, Is.EqualTo(here));

            Hurt(foe, 0);
            Assert.That(adapter.IsPursued(out _), Is.False);
            Assert.That(adapter.TryBeginTravel(home, out _, out road), Is.True, road);
        }

        [Test]
        public void Spoils_ArePaidOnce_ByBlade_BySpell_AndByACompanion()
        {
            var adapter = Begin(out var world);
            var friend = Resident(adapter, world, NpcRole.Guard);
            friend.MoveTo(Player(world).Position.Translate(1, 0));
            Assert.That(CompanionService.TryRecruit(world, friend.Id, null, out var reason), Is.True, reason);
            EnterTheDelve(adapter, world);
            var at = Body(adapter, world);
            var player = Player(world);

            foreach (string how in new[] { "blade", "spell", "companion" })
            {
                var here = new SettlementId(adapter.CurrentSettlementKey);
                var foe = world.NpcSeeds.Where(n => n.Role == NpcRole.Outlaw && n.Home.Equals(here))
                    .Select(n => world.Actors.Get(Residents.BodyOf(n.Id))).FirstOrDefault(a => a.IsAlive);
                if (foe == null) // this delve rolled fewer dwellers than ways to die
                {
                    foe = Dweller(adapter, world);
                    Hurt(foe, foe.Vitals.Health.Max);
                }
                foe.MoveTo(at.Translate(1, 0));
                Hurt(foe, 1);
                int gold = world.PlayerGold, xp = world.PlayerXp, felled = WorldCombatFeedbackFeed.FelledStamp;
                float now = 1000f;
                for (int i = 0; i < 200 && foe.IsAlive; i++)
                {
                    Hurt(player, player.Vitals.Health.Max);
                    if (how == "blade") adapter.StrikeAimed(foe.Id, 10);
                    else if (how == "spell") { Refill(world, player); adapter.TryCastSpell(0, foe.Id); }
                    else { friend.MoveTo(at.Translate(0, 1)); adapter.TickHostileAi(now += 0.5f); }
                }
                Assert.That(foe.IsAlive, Is.False, how);
                int paid = world.PlayerGold - gold;
                Assert.That(paid, Is.EqualTo(25).Or.EqualTo(75), how + ": 25 for the foe, and 50 once for the bounty on outlaws");
                Assert.That(world.PlayerXp - xp, Is.GreaterThanOrEqualTo(40), how);
                Assert.That(WorldCombatFeedbackFeed.FelledStamp, Is.EqualTo(felled + 1), how);

                xp = world.PlayerXp;
                adapter.StrikeAimed(foe.Id, 10);
                ((ICombatScreenSource)adapter).ReadCombatScreenState();
                adapter.TickHostileAi(now + 10f);
                Assert.That((world.PlayerGold - gold, world.PlayerXp), Is.EqualTo((paid, xp)), how + ": a corpse pays nothing");
            }
        }

        private static void Refill(WorldState world, ActorRecord player)
        {
            player.ApplyVitals(player.Vitals.WithMana(player.Vitals.Mana.Refill()));
            foreach (var id in world.PlayerKnownSpellIds) world.PlayerSpellCooldowns.SetRemainingTicks(id, 0);
        }

        [Test]
        public void TheWarden_MovesTheStoryOn_WhoeverStruckLast_AndOnlyOnce()
        {
            var adapter = Begin(out var world);
            EnterTheDelve(adapter, world);
            world.MainQuest.Act = 3;
            Assert.That(adapter.TryPickUpDelveKey(out var line), Is.True, line);
            Assert.That(adapter.TryOpenDelveDoor(), Is.True);
            var warden = world.Actors.Records.Single(a => a.Name.StartsWith("Warden of"));
            Hurt(warden, 0); // a companion's own errand ends inside the tick, without a blow of the player
            adapter.TickHostileAi(10f);
            Assert.That(world.MainQuest.Act, Is.EqualTo(4));
            Assert.That(Told(world), Is.EqualTo(1));
            adapter.TickHostileAi(11f);
            Assert.That(Told(world), Is.EqualTo(1));
        }

        private static int Told(WorldState world) => world.MainQuest.Story.Count(entry => entry.Text.StartsWith("The Warden falls."));

        [Test]
        public void ALoad_BringsNoOldFight_AndTheSameSaveRollsTheSame()
        {
            var adapter = Begin(out var world);
            EnterTheDelve(adapter, world);
            var foe = Dweller(adapter, world);
            foe.MoveTo(Player(world).Position.Translate(1, 0));
            string save = adapter.ExportStateJson();

            string Fight()
            {
                adapter.RestoreStateJson(save);
                Assert.That(((ICombatScreenSource)adapter).ReadCombatScreenState().HasEncounter, Is.False);
                var again = world.Actors.Get(foe.Id);
                string log = string.Empty;
                for (int i = 0; i < 6; i++)
                {
                    adapter.StrikeAimed(again.Id, 10);
                    log += WorldCombatFeedbackFeed.MyBlow + ":" + again.Vitals.Health.Current + " ";
                }
                Assert.That(adapter.TryBeginTravel(world.Overland.Settlements.First(s => s.Id.Value != adapter.CurrentSettlementKey).Id.Value,
                    out _, out var why), Is.EqualTo(!again.IsAlive), "nobody walks away from a fight: " + why);
                return log;
            }

            string first = Fight();
            Assert.That(Fight(), Is.EqualTo(first));
        }

        [Test]
        public void AfterDeath_TheOldFoeStaysInItsHalls_AndGrowthIsSaved()
        {
            var adapter = Begin(out var world);
            EnterTheDelve(adapter, world);
            var player = Player(world);
            var foe = Dweller(adapter, world);
            var lair = foe.Home;
            foe.MoveTo(Body(adapter, world).Translate(1, 0));
            float now = 10f;
            adapter.TickHostileAi(now);
            Hurt(player, 1);
            for (int i = 0; i < 4000 && player.IsAlive; i++) adapter.TickWorldEncounter(now += 0.05f);
            Assert.That(player.IsAlive, Is.False, "standing still loses");
            Assert.That(adapter.StrikeAimed(foe.Id, 10), Is.False, "the dead do not strike");

            int gold = world.PlayerGold;
            Assert.That(adapter.RespawnTerms, Does.Contain((gold / 5).ToString()).And.Contain("8 hours"), "the price is told first");
            adapter.RespawnAfterDeath();
            Assert.That(world.PlayerGold, Is.EqualTo(gold - gold / 5));
            Assert.That(foe.Position.ChebyshevDistanceTo(lair), Is.LessThanOrEqualTo(1));
            Travel(adapter, world, world.Overland.Settlements.First(s => s.Id.Value != adapter.CurrentSettlementKey).Id.Value);
            int health = player.Vitals.Health.Current;
            for (int i = 0; i < 400; i++) { adapter.TickHostileAi(now += 0.05f); adapter.TickWorldEncounter(now); }
            Assert.That(player.Vitals.Health.Current, Is.EqualTo(health), "nobody strikes from another place");

            world.PlayerXp = 100;
            Assert.That(adapter.LevelUpReady, Is.True);
            int might = player.Stats.Mig;
            var grown = ((ILevelUpCommandSink)adapter).ApplyLevelUp(new LevelUpSelection(5, 0, 0, 0, 0, 0, "frost_lance"));
            Assert.That(grown.Success, Is.True, grown.Message);
            var later = Reload(adapter, out var loaded);
            Assert.That((loaded.PlayerLevel, loaded.PlayerXp, Player(loaded).Stats.Mig, loaded.PlayerKnownSpellIds.Contains("frost_lance")),
                Is.EqualTo((2, world.PlayerXp, might + 5, true)));
            Assert.That(later.LevelUpReady, Is.False);
        }
    }
}
#endif
