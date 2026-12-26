using System;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Living.Actions;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>What the town gains on the day the three come home, and what the player owes or is paid for it.</summary>
    public static class Homecoming
    {
        public const int Reward = 35, Nights = 3;
        public const string NightsSaid = "three";
        /// <summary>The watch is taken over from the first of these hours on and before the second.</summary>
        public const int DuskHour = 18, WatchEndHour = 2;
        /// <summary>Public news: that they are home. How it was done stays with those who know.</summary>
        public const string News = "homecoming";
        public const string NewsLine = "The three who went below with the last caravan are home again.";
        private const int LoadOfWheat = 60, LoadOfOre = 20, LoadOfFuel = 10;
        private const ulong FirstPerson = 9_600_000UL; // above the haunters and the watch, below the migrants

        /// <summary>Slot 0 is the one the player went to find.</summary>
        public static ActorId BodyOf(SettlementId home, int slot)
            => Residents.BodyOf(new NpcId(FirstPerson + home.Value * 4UL + (ulong)slot));

        /// <summary>First arrival at home after the captives went free. Everything here happens once per game.</summary>
        public static bool TryReturn(WorldState world, SettlementId here, SettlementId home)
        {
            var quest = world.MainQuest;
            if (!world.IsShortAdventure || !quest.TryReturnHome(here.Value, home.Value)) return false;
            var story = new MissingStory(world);
            MoveIn(world, home);
            if (quest.KeptPact)
            {
                quest.NightsOwed = Nights;
                TryHandOverLantern(world); // with a full pack it waits for the player
                if (!quest.WatchPassages.Contains(home.Value)) quest.WatchPassages.Add(home.Value); // one of the watch now
            }
            else world.PlayerGold += Reward;

            // The caravan's load stood at the stair the whole time. The forge and the kitchen wait for it.
            var site = Residents.SiteOf(home);
            var pile = FarmOperations.FindOrCreatePile(world, site);
            pile.Add("wheat", LoadOfWheat);
            pile.Add("iron_ore", LoadOfOre);
            pile.Add("fuel", LoadOfFuel);
            world.Events.Append(new WorldEvent(world.Time, WorldEventKind.CaravanArrived, default, site,
                $"history_caravan_arrived item:wheat qty:{LoadOfWheat}"));
            world.Events.Append(new WorldEvent(world.Time, WorldEventKind.ChronicleEvent, default, site, News));

            MissingStory.Remember(world, BodyOf(home, 0), quest.KeptPact
                ? "you took the watch in my place. I know what that costs" : "you came down for me, and the Warden fell", shared: true);
            for (int slot = 1; slot < 3; slot++)
                MissingStory.Remember(world, BodyOf(home, slot), quest.KeptPact
                    ? "you spoke for me at the sealed door" : "you opened that door and I walked out", shared: true);
            Tell(NpcRole.Sage, quest.KeptPact ? "you kept the oath I taught you" : "you brought back the names I read to you");
            Tell(story.WitnessRole, $"you brought {story.Lost} home. I had stopped hoping");
            foreach (var friend in world.CompanionIds)
                MissingStory.Remember(world, friend, $"we brought {story.Lost} home together", shared: true);
            return true;

            void Tell(NpcRole role, string words)
            {
                var npc = MissingStory.Living(world, home, role);
                if (npc != null) MissingStory.Remember(world, Residents.BodyOf(npc.Id), words, shared: true);
            }
        }

        /// <summary>The three live in the town from now on. Repeating it changes nothing: whoever is on the town's
        /// list already, alive or dead, stays as they are.</summary>
        public static void MoveIn(WorldState world, SettlementId home)
        {
            if (world?.Overland == null || !world.Overland.TryGetSettlement(home, out _)
                || !NeedConsumptionSystem.TryGetSiteCentre(world, Residents.SiteOf(home), out var centre)) return;
            var story = new MissingStory(world);
            var plan = TownPlan.Of(world.Overland, home);
            for (int slot = 0; slot < 3; slot++)
            {
                var id = BodyOf(home, slot);
                if (world.Actors.Contains(id)) continue;
                var (name, _, role) = slot == 0 ? (story.Lost, string.Empty, NpcRole.Farmer) : slot == 1 ? story.First : story.Second;
                var table = centre;
                if (plan.Buildings.Count > 0)
                {
                    // The table at the inn that stood empty. The keeper has the first places.
                    var inn = plan.Room(System.Math.Max(0, plan.Tavern));
                    var seat = inn[Math.Min(2 + slot, inn.Count - 1)];
                    table = centre.Translate(seat.X, seat.Y);
                }
                if (!TownHousing.SpareBed(world, home, out var bed)) bed = table;
                var person = new WorldActorLoadoutFactory()
                    .Create(id, name, ActorRole.Talker, ScheduleSystem.IsWorkHour(world.Time) ? table : bed)
                    .WithHomeAndAnchor(bed, table);
                var job = NpcRoleJobMapper.ToJobKind(role);
                if (job.HasValue) person.ApplyJobPreferences(new[] { new ActorJobPreference(job.Value, JobPriority.Active(1)) });
                world.Actors.Add(person);
                world.NpcSeeds.Add(new NpcSeedRecord(Residents.PersonOf(id), home,
                    world.NpcSeeds.Count > 0 ? world.NpcSeeds[0].Faction : new FactionId(1UL), name, 970, role));
            }
            TownWorkplaces.OnePlotEach(world, home);
        }

        public static bool IsWatchHour(GameTime time) => time.Hour >= DuskHour || time.Hour < WatchEndHour;

        /// <summary>Whether the lantern of the oath was never handed over: the pack was full, or the game is from before it was one.</summary>
        public static bool LanternWaits(WorldState world) => world?.MainQuest is { KeptPact: true, ReturnedHome: true, LanternId: 0UL } && world.IsShortAdventure;

        /// <summary>The lantern of the oath, once per game. It comes as a thing with a number, or not at all.</summary>
        public static bool TryHandOverLantern(WorldState world)
        {
            if (!LanternWaits(world) || !world.PlayerInventory.HasRoomFor(WorldItemCatalog.CreateLantern(default))) return false;
            var lantern = WorldItemCatalog.CreateLantern(world.MintItem());
            world.PlayerInventory.TryAdd(lantern);
            world.MainQuest.LanternId = lantern.Id.Value;
            return true;
        }

        /// <summary>The ending as it really went. A narrator may add to it and never replaces it.</summary>
        public static string Closing(WorldState world, SettlementId home, string town, string delve)
        {
            var quest = world.MainQuest;
            var story = new MissingStory(world);
            string text = quest.KeptPact
                ? $"The Warden of {delve} took your word and laid down its watch. {story.Others} walk through the gate of {town}. "
                    + $"Your {story.Kin} {story.Lost} " + (LanternWaits(world) ? "has a lantern for you, and will keep it until your pack has room." : "hands you a lantern. It is in your pack.")
                    + $" You owe the town {NightsSaid} nights of watch."
                : $"The Warden of {delve} is dead. {story.Others} walk through the gate of {town}. "
                    + $"Your {story.Kin} {story.Lost} sets a fourth bowl on the table at the inn. The town pays you {Reward} gold.";
            string party = string.Join(" and ", world.CompanionIds.ConvertAll(id =>
                world.Actors.TryGet(id, out var friend) && friend.IsAlive ? friend.Name : null).FindAll(name => name != null));
            if (party.Length > 0) text += $" {party} walked the whole road with you.";
            if (!quest.HeardWitness) text += " You never learned who had sent them below.";
            if (MissingStory.Living(world, home, story.WitnessRole) == null) text += $" The {story.WitnessTitle} did not live to see it.";
            if (MissingStory.Living(world, home, NpcRole.Sage) == null) text += " The sage did not live to see it.";
            return text;
        }
    }
}
