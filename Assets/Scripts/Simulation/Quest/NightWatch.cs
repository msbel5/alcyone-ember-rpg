using System;
using System.Collections.Generic;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Interaction;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>
    /// The nights of watch the player owes for the lives that came back: who hands the watch over and when, the round with the
    /// lantern, the night one stands through, and the gold for which somebody else stands it. One evening is one night, however
    /// it is kept, and nothing is counted before it is over.
    /// </summary>
    public static class NightWatch
    {
        public const int PriceInWages = 3;
        private const float PostReach = 4f;

        public static bool IsOwed(WorldState world) => world?.MainQuest is { ReturnedHome: true, NightsOwed: > 0 } && world.IsShortAdventure;

        /// <summary>The evening a minute belongs to. After midnight it is still the watch of the evening before.</summary>
        public static long NightOf(GameTime now) => now.TotalMinutes / GameTime.MinutesPerDay - (now.Hour < Homecoming.WatchEndHour ? 1 : 0);

        /// <summary>The next evening that can still pay for a night.</summary>
        public static long NextNight(WorldState world) => Math.Max(NightOf(world.Time), world.MainQuest.LastNight + 1);

        /// <summary>Minutes until the watch can be taken over. 0 when that is now.</summary>
        public static long MinutesToTheWatch(WorldState world)
        {
            long night = NextNight(world);
            return night == NightOf(world.Time) && Homecoming.IsWatchHour(world.Time) ? 0L
                : night * GameTime.MinutesPerDay + Homecoming.DuskHour * GameTime.MinutesPerHour - world.Time.TotalMinutes;
        }

        /// <summary>Which of the town's guards has the watch of that night. They take turns, and whoever is dead, on the road
        /// with the player or no friend of the town any more has none.</summary>
        public static ActorRecord KeeperOf(WorldState world, SettlementId town, long night)
        {
            var guards = new List<ActorRecord>();
            foreach (var seed in world.NpcSeeds)
                if (seed != null && seed.Role == NpcRole.Guard && seed.Home.Equals(town) && world.Actors.TryGet(Residents.BodyOf(seed.Id), out var guard)
                    && guard.IsAlive && guard.Role == ActorRole.Guard && !CompanionService.IsCompanion(world, guard.Id)) guards.Add(guard);
            guards.Sort((a, b) => a.Id.Value.CompareTo(b.Id.Value));
            return guards.Count == 0 ? null : guards[(int)(Math.Max(0L, night) % guards.Count)];
        }

        /// <summary>One guard of each town stays up while it sleeps, until the watch ends. Whoever has handed it to the player
        /// waits for it until the morning.</summary>
        public static bool IsOnDuty(WorldState world, ActorRecord actor, GameTime now)
        {
            if (world == null || actor.Role != ActorRole.Guard || ScheduleSystem.IsWorkHour(now)) return false;
            long night = now.TotalMinutes / GameTime.MinutesPerDay - (now.Hour < ScheduleSystem.WorkStartHour ? 1 : 0);
            if (!Homecoming.IsWatchHour(now) && world.MainQuest?.Round?.Night != night) return false;
            return Residents.SeedOf(world, actor.Id) is { } seed && KeeperOf(world, seed.Home, night) == actor;
        }

        /// <summary>Whoever goes their rounds after dusk has a light with them.</summary>
        public static bool HasLantern(WorldState world, ActorRecord guard, GameTime now)
            => IsOnDuty(world, guard, now) || Homecoming.IsWatchHour(now) && ScheduleSystem.IsWorkHour(now) && guard.Role == ActorRole.Guard && guard.ActionState.CurrentAction == ActorActionType.OnWatch;

        /// <summary>The two ends of a town, as numbers of its houses. The light has to have been in front of both.</summary>
        public static int[] Ends(TownPlan plan)
        {
            int Farthest(float x, float z)
            {
                int best = 0;
                float most = -1f;
                for (int i = 0; i < plan.Buildings.Count; i++)
                {
                    float east = plan.Buildings[i].OriginX - x, north = plan.Buildings[i].OriginZ - z, far = east * east + north * north;
                    if (far > most) (best, most) = (i, far);
                }
                return best;
            }
            int first = Farthest(0f, 0f);
            return new[] { first, Farthest(plan.Buildings[first].OriginX, plan.Buildings[first].OriginZ) };
        }

        /// <summary>"the north-east end of the town", as seen from its square.</summary>
        public static string NameOfEnd(TownPlan plan, int house)
        {
            float east = plan.Buildings[house].OriginX, north = plan.Buildings[house].OriginZ;
            string up = Math.Abs(north) * 2.4f < Math.Abs(east) ? string.Empty : north > 0f ? "north" : "south";
            string side = Math.Abs(east) * 2.4f < Math.Abs(north) ? string.Empty : east > 0f ? "east" : "west";
            return $"the {up}{(up.Length > 0 && side.Length > 0 ? "-" : string.Empty)}{side} end of the town";
        }

        /// <summary>The player takes the watch over. A round that was begun goes on where it was left, on whatever evening.</summary>
        public static WatchRound Begin(WorldState world, TownScene town)
        {
            var quest = world.MainQuest;
            long night = NightOf(world.Time);
            if (quest.Round == null)
            {
                // One door was forgotten that evening. It has no keeper awake to shut it, so it stands open until somebody does.
                var door = TownThings.DoorOf(town, Ends(town.Plan)[(int)(night & 1L)]);
                quest.Round = new WatchRound { Door = door.Value };
                var state = world.Fixtures.Touch(door);
                (state.Open, state.Keeper, state.ChangedBy, state.ChangedAt) = (true, default, default, world.Time.TotalMinutes);
            }
            quest.Round.Night = night;
            return quest.Round;
        }

        public static bool DoorStandsOpen(WorldState world, WatchRound round) => world.Fixtures.Find(new FixtureId(round.Door))?.Open == true;

        /// <summary>Which end of the town is still dark, or -1.</summary>
        public static int NextEnd(WatchRound round) => (round.Seen & 1) == 0 ? 0 : (round.Seen & 2) == 0 ? 1 : -1;

        /// <summary>One step with the lantern. Says what is there when it comes to an end of the town, and nothing otherwise.</summary>
        public static string Walk(WorldState world, TownScene town, float x, float z)
        {
            var round = world.MainQuest.Round;
            if (round == null || round.IsDone || !LanternRules.Burns(world) || ScheduleSystem.IsWorkHour(world.Time) && !Homecoming.IsWatchHour(world.Time)) return null;
            var ends = Ends(town.Plan);
            string said = null;
            for (int i = 0; i < 2; i++)
            {
                if ((round.Seen >> i & 1) != 0) continue;
                var spot = town.Plan.Doorstep(ends[i]);
                if ((spot.X - x) * (spot.X - x) + (spot.Y - z) * (spot.Y - z) > PostReach * PostReach) continue;
                round.Seen |= 1 << i;
                bool open = TownThings.DoorOf(town, ends[i]).Value == round.Door && DoorStandsOpen(world, round);
                string door = Household.NameOf(world, town, ends[i], "door");
                said = open ? $"{char.ToUpperInvariant(door[0])}{door.Substring(1)} stands open in the dark. Shut it, or tell the guard." : $"You hold the light up at {NameOfEnd(town.Plan, ends[i])}. All is quiet.";
                Say(world, $"post={i} door_open={open}");
            }
            return said;
        }

        /// <summary>The watch goes back to the guard, and that was one night.</summary>
        public static string HandBack(WorldState world, TownScene town, ActorRecord guard)
        {
            var round = world.MainQuest.Round;
            if (round == null || !round.IsDone) return "You are not through yet. Bring it back when you have been at both ends of the town.";
            string door = ShutTheDoor(world, town, round, guard);
            Count(world, Homecoming.IsWatchHour(world.Time) ? NightOf(world.Time) : round.Night);
            world.MainQuest.NightsWalked++;
            MissingStory.Remember(world, guard.Id, "you walked round the town with a light so that I could sleep", shared: true);
            return (round.ShutIt ? $"So it was you who shut {door}." : $"{char.ToUpperInvariant(door[0])}{door.Substring(1)} stood open? I will see to it.") + " That is one night. " + Left(world);
        }

        /// <summary>Dawn after a night that was stood through.</summary>
        public static string Stood(WorldState world, TownScene town, ActorRecord guard)
        {
            var round = world.MainQuest.Round;
            if (round == null) return "Day breaks.";
            round.ShutIt = true;
            string door = ShutTheDoor(world, town, round, CompanionService.FindPlayer(world));
            Count(world, round.Night);
            world.MainQuest.NightsWalked++;
            if (guard != null) MissingStory.Remember(world, guard.Id, "you stood the watch until dawn so that I could sleep", shared: true);
            return $"You kept the watch until dawn. Toward midnight you found {door} open and shut it. The bells below stayed quiet. " + Left(world);
        }

        // Whoever lives there hears in the morning who it was.
        private static string ShutTheDoor(WorldState world, TownScene town, WatchRound round, ActorRecord by)
        {
            var id = new FixtureId(round.Door);
            int house = town.HouseOf(id);
            if (world.Fixtures.Find(id) is { Open: true } state)
                (state.Open, state.Locked, state.ChangedBy, state.ChangedAt) = (false, null, by?.Id ?? default, world.Time.TotalMinutes);
            if (house < 0) return "the last door";
            if (round.ShutIt && Household.KeeperOf(world, town, house) is { } host) MissingStory.Remember(world, host.Id, "you shut our door when it stood open at night");
            return Household.NameOf(world, town, house, "door");
        }

        private static void Count(WorldState world, long night)
        {
            var quest = world.MainQuest;
            quest.Round = null;
            quest.NightsOwed--;
            quest.LastNight = Math.Max(quest.LastNight, night);
            Say(world, $"kept night={night} left={quest.NightsOwed}");
        }

        /// <summary>Nights gold can still buy. The one that was begun is not among them.</summary>
        public static int ForSale(WorldState world) => IsOwed(world) ? world.MainQuest.NightsOwed - (world.MainQuest.Round != null ? 1 : 0) : 0;

        /// <summary>What somebody takes who stands a night for the player: the wage of three days in this town.</summary>
        public static int PriceOfNight(int dayWage) => PriceInWages * Math.Max(1, dayWage);

        /// <summary>Gold for nights, from hand to hand. All of it or nothing, at the price that was agreed to.</summary>
        public static bool TryPay(WorldState world, ActorRecord guard, int nights, int agreed, int price, out string line)
        {
            int left = ForSale(world), sum = nights * price;
            line = left < 1 ? (IsOwed(world) ? "You have begun the last one yourself. Finish your round." : "You owe nobody a night of watch.")
                : nights < 1 || nights > left ? $"There is gold to be taken for {Nights(left)}, not for {nights}."
                : agreed != price ? $"It is {price} gold a night now, not {agreed}. Think again."
                : world.PlayerGold < sum ? $"That is {sum} gold, and you have {world.PlayerGold}."
                : null;
            if (line != null) return false;
            var quest = world.MainQuest;
            world.PlayerGold -= sum;
            quest.WatchGold += sum;
            quest.NightsOwed -= nights;
            quest.NightsPaid += nights;
            MissingStory.Remember(world, guard.Id, $"you paid {sum} gold, and others stood {Nights(nights)} for you", shared: true);
            Say(world, $"paid nights={nights} gold={sum} left={quest.NightsOwed}");
            line = $"{sum} gold ({world.PlayerGold + sum} → {world.PlayerGold}) into the watch chest. We stand {Nights(nights)} for you. " + Left(world);
            return true;
        }

        public static string Nights(int count) => count == 1 ? "one night" : count == 2 ? "two nights" : count == 3 ? "three nights" : count + " nights";

        private static string Left(WorldState world) => world.MainQuest.NightsOwed > 0 ? $"You still owe {Nights(world.MainQuest.NightsOwed)}." : "You owe us nothing more.";

        /// <summary>How the debt was paid, for the last page of the story.</summary>
        public static string HowItWasPaid(MainQuestState quest) => quest.NightsPaid == 0 ? "You kept every night of it yourself."
            : quest.NightsWalked == 0 ? $"You kept none of it yourself: {quest.WatchGold} gold lie in the watch chest for it."
            : $"You kept {Nights(quest.NightsWalked)} yourself and paid {quest.WatchGold} gold for {Nights(quest.NightsPaid)}.";

        private static readonly Diagnostics.EmberLogger Log = Diagnostics.EmberLog.For("watch");
        private static void Say(WorldState world, string what) => Log.Info($"{what} tick={world.Time.TotalMinutes}");
    }
}
