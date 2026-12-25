using System;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Inventory;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>
    /// The one way in which a journey goes on. The screen, a test, a night in camp and a loaded save all use it: first
    /// the clock runs for a stretch that ends where something is to be decided, then the party is moved by exactly that
    /// stretch. Whoever stops asking for stretches stands still where the party is.
    /// </summary>
    public static class JourneyRules
    {
        /// <summary>A stretch the screen can take between two pictures.</summary>
        public const int StretchMinutes = 10;

        public static Journey Begin(WorldState world, RoutePlan plan, ulong from, SettlementId to, WorldSpot start)
        {
            RoadEvents.Leave(world); // what waited on another way
            var journey = new Journey { Rules = RoadNetwork.Rules, From = from, To = to.Value, Start = start, Travellers = PartyOf(world) };
            foreach (var leg in plan.Legs) journey.Legs.Add(leg.Copy());
            world.Journey = journey;
            RoadEvents.Prepare(world);
            return journey;
        }

        /// <summary>Whether every leg leads to a neighbour on this map. A damaged save, or another world, does not.</summary>
        public static bool IsSound(Journey journey, OverlandMap map)
        {
            if (journey == null || map == null || !map.TryGetSettlement(new SettlementId(journey.To), out _) || journey.Leg > journey.Legs.Count) return false;
            int x = journey.Start.X, y = journey.Start.Y;
            foreach (var leg in journey.Legs)
            {
                int side = Math.Abs(WorldSpot.Wrap(leg.X - x + 1, map.Width) - 1);
                if (leg.X < 0 || leg.X >= map.Width || leg.Y < 0 || leg.Y >= map.Height || side > 1 || Math.Abs(leg.Y - y) > 1 || leg.Minutes < 0 || leg.Wait < 0) return false;
                (x, y) = (leg.X, leg.Y);
            }
            return true;
        }

        /// <summary>Minutes the clock may run before the party reaches a border, a quay or the goal.</summary>
        public static int NextStretch(Journey journey)
        {
            var leg = journey.Now;
            if (leg == null || journey.Status != JourneyStatus.Underway) return 0;
            if (journey.Delay > 0) return Math.Min(StretchMinutes, journey.Delay);
            int left = journey.Coming != null && journey.ComingAt > journey.Minutes ? journey.ComingAt - journey.Minutes : journey.Minutes < leg.Wait ? leg.Wait - journey.Minutes : leg.Wait + leg.Minutes - journey.Minutes;
            return Math.Min(StretchMinutes, Math.Max(0, left));
        }

        /// <summary>The party has come that far while the clock ran. Returns why it had to halt, or null.</summary>
        /// <param name="ground">The land beside the road, where there is one.</param>
        public static string Walk(WorldState world, RoadNetwork roads, int minutes, WorldDirector.WorldGround ground = null)
        {
            var journey = world.Journey;
            journey.Spent += minutes;
            if (journey.Delay > 0) // time goes by, the road does not
            {
                journey.Delay -= minutes;
                return null;
            }
            journey.Minutes += minutes;
            if (journey.Coming != null && journey.Minutes >= journey.ComingAt)
            {
                RoadEvents.Begin(world, ground);
                return null;
            }
            var leg = journey.Now;
            if (leg == null || journey.Minutes < leg.Wait + leg.Minutes) return null;
            journey.Minutes = 0;
            journey.Leg++;
            string halted = Board(world, roads);
            RoadEvents.Prepare(world);
            return halted;
        }

        /// <summary>Meals in the pack. One for each traveller is eaten every morning on the road.</summary>
        public static int Meals(WorldState world)
        {
            int meals = 0;
            foreach (var item in world.PlayerInventory.Items) if (item != null && PackConsumable.For(item.TemplateId).IsFood) meals += item.Quantity;
            return meals;
        }

        /// <summary>One meal out of the pack. False when there is none.</summary>
        public static bool EatOne(WorldState world)
        {
            foreach (var item in world.PlayerInventory.Items)
                if (item != null && PackConsumable.For(item.TemplateId).IsFood) return world.PlayerInventory.TryRemoveStackable(item.TemplateId, 1);
            return false;
        }

        /// <summary>
        /// A night between two places is over, in a camp or in a day's journey that has its night in it. Whoever has eaten
        /// is rested. Without a meal one is up again, but no wound has closed and the stomach is empty.
        /// </summary>
        public static void Dawn(WorldState world)
        {
            foreach (var actor in world.Actors.Records)
            {
                if (actor == null || !actor.IsAlive || actor.Role != ActorRole.Player && !world.CompanionIds.Contains(actor.Id)) continue;
                bool fed = EatOne(world);
                actor.ApplyVitals(fed ? PlayerRestService.RestedVitals(actor.Vitals, NightHours) : actor.Vitals.WithFatigue(actor.Vitals.Fatigue.Refill()));
                var needs = actor.Needs.WithFatigue(new NeedValue(0));
                actor.ApplyNeeds(fed ? needs.WithHunger(new NeedValue(0)).WithThirst(new NeedValue(0)) : needs);
            }
        }

        /// <summary>
        /// The end of a night by the fire. Everybody has eaten what there was, and every friend kept one of the watches
        /// and can tell of it.
        /// </summary>
        /// <param name="place">Where the camp was, in words.</param>
        /// <param name="seen">What the watch saw, a sentence without its full stop.</param>
        public static void CampNight(WorldState world, string place, string seen)
        {
            Dawn(world);
            if (!world.Actors.TryFirstByRole(ActorRole.Player, out var player)) return;
            int watch = 0;
            foreach (var id in world.CompanionIds)
                if (world.Actors.TryGet(id, out var friend) && friend.IsAlive)
                    world.NpcMemory.GetOrCreate(id).RecordEvent(new InteractionEvent(world.Time, "witnessed", player.Id,
                        $"we camped {place} and I kept the {(watch++ == 0 ? "first" : watch == 2 ? "second" : "last")} watch. {seen}", NpcLocalVoice.Together, 0, friend.Position));
            Note(world, "camp_broken place:" + place);
        }

        /// <summary>How many mornings come between two minutes of the clock, the first not counted and the last counted. The map
        /// foretells the meals of a road by it, and on the road they are eaten by it.</summary>
        public static int DawnsBetween(long before, long now) => (int)(Mornings(now) - Mornings(before));

        // Rounded down also before the first morning of the world.
        private static long Mornings(long minute)
        {
            long since = minute - PlayerRestService.DawnHour * 60;
            return since >= 0 ? since / RoadNetwork.DayMinutes : -1L - (-since - 1L) / RoadNetwork.DayMinutes;
        }

        private const int NightHours = 8;

        /// <summary>The player and every friend who is alive.</summary>
        public static int PartyOf(WorldState world)
        {
            int party = 1;
            foreach (var id in world.CompanionIds) if (world.Actors.TryGet(id, out var friend) && friend.IsAlive) party++;
            return party;
        }

        /// <summary>The party stays where it is. The minute is kept, to know later whether anything can have changed.</summary>
        public static void Halt(WorldState world)
        {
            world.Journey.Status = JourneyStatus.Halted;
            world.Journey.HaltedAt = world.Time.TotalMinutes;
        }

        /// <summary>
        /// The party goes on after a halt. While no minute has passed and nobody has joined or left, everything that was
        /// settled stays: what is still to come, whom it is about, and the ship. Else only that is looked at again which no
        /// longer holds.
        /// </summary>
        /// <param name="agreed">The player has read that the passage costs more now, and pays it.</param>
        /// <param name="word">What has become of the passage meanwhile, or null.</param>
        /// <returns>Why the party stays, or null. Then nothing has changed.</returns>
        public static string Resume(WorldState world, RoadNetwork roads, bool agreed, out string word)
        {
            var journey = world.Journey;
            word = null;
            if (AtTheQuay(world, roads, agreed, ref word) is { } refusal) return refusal;
            bool later = journey.HaltedAt == 0L || world.Time.TotalMinutes != journey.HaltedAt;
            long halted = journey.HaltedAt;
            RoadEvents.Lapse(world);
            journey.Status = journey.Waiting != null ? JourneyStatus.Event : JourneyStatus.Underway;
            journey.HaltedAt = 0L;
            if (journey.Waiting == null && later) RoadEvents.Reconsider(world);
            if (Board(world, roads, agreed) is not { } unpaid) return null;
            journey.HaltedAt = halted == 0L ? world.Time.TotalMinutes : halted;
            return unpaid;
        }

        /// <summary>Gold beyond the agreed fare that the next word of going on will cost, because more people want a seat.</summary>
        public static int MoreForThePassage(WorldState world)
        {
            var journey = world.Journey;
            if (journey?.Now is not { } leg || leg.Fare == 0 || journey.OnBoard) return 0;
            return Math.Max(0, SeatOf(world, leg) * (PartyOf(world) - PaidFor(world)));
        }

        // An older save does not say for how many the fares are. They are for those who are there.
        private static int PaidFor(WorldState world) => world.Journey.Travellers > 0 ? world.Journey.Travellers : PartyOf(world);
        private static int SeatOf(WorldState world, JourneyLeg leg) => leg.Fare / PaidFor(world);

        // A paid passage before the ship has left. It is good for the next one, and for as many as paid.
        private static string AtTheQuay(WorldState world, RoadNetwork roads, bool agreed, ref string word)
        {
            var journey = world.Journey;
            var leg = journey.Now;
            if (leg == null || leg.Fare == 0 || journey.PaidLeg != journey.Leg || journey.Minutes >= leg.Wait) return null;
            int more = SeatOf(world, leg) * (PartyOf(world) - PaidFor(world));
            if (more > 0 && !agreed) return $"You paid for {PaidFor(world)} and are {PartyOf(world)} now. The other seats cost {more} gold more.";
            if (more > world.PlayerGold) return $"The other seats cost {more} gold more and you have {world.PlayerGold}. The party waits on the quay.";
            if (more != 0)
            {
                world.PlayerGold -= more;
                word = more > 0 ? $"You pay {more} gold for the other seats." : $"The harbourmaster gives {-more} gold back for the empty seats.";
                Note(world, $"passage_changed gold:{more} travellers:{PartyOf(world)}");
            }
            Reprice(world);
            long now = world.Time.TotalMinutes;
            if (journey.SailsAt == 0L) journey.SailsAt = now + leg.Wait - journey.Minutes; // an older save did not write it down
            if (now > journey.SailsAt)
            {
                var quay = journey.Spot(world.Overland);
                var line = roads?.LineFrom(quay.X, quay.Y, journey.Legs, journey.Leg);
                int wait = line == null ? 0 : RoadNetwork.WaitFor(line, now);
                journey.SailsAt = now + wait;
                word = (word == null ? string.Empty : word + " ") + $"The ship left without you. The next one leaves in {InWords(wait)}, and your passage is still good.";
                Note(world, $"ship_missed wait:{wait}");
            }
            leg.Wait = journey.Minutes + (int)(journey.SailsAt - now);
            return null;
        }

        private static string InWords(int minutes) => minutes < 120 ? minutes + " minutes" : minutes < 2 * RoadNetwork.DayMinutes ? (minutes + 30) / 60 + " hours" : (minutes + RoadNetwork.DayMinutes / 2) / RoadNetwork.DayMinutes + " days";

        private static void Reprice(WorldState world)
        {
            var journey = world.Journey;
            for (int i = journey.Leg; i < journey.Legs.Count; i++) if (journey.Legs[i].Fare > 0) journey.Legs[i].Fare = SeatOf(world, journey.Legs[i]) * PartyOf(world);
            journey.Travellers = PartyOf(world);
        }

        /// <summary>At the quay: the ship leaves on its day, and the fare is paid once, for those who are there. More than was
        /// agreed to is only paid when the player has said so.</summary>
        public static string Board(WorldState world, RoadNetwork roads, bool agreed = false)
        {
            var journey = world.Journey;
            var leg = journey.Now;
            if (leg == null || leg.Fare == 0 || journey.PaidLeg >= journey.Leg) return null;
            int more = MoreForThePassage(world), fare = SeatOf(world, leg) * PartyOf(world);
            if (more > 0 && !agreed)
            {
                Halt(world);
                return $"You agreed to a passage for {PaidFor(world)} and are {PartyOf(world)} now. It costs {fare} gold, {more} more. The party waits on the quay.";
            }
            if (world.PlayerGold < fare)
            {
                Halt(world);
                return $"The passage costs {fare} gold and you have {world.PlayerGold}. The party waits on the quay.";
            }
            Reprice(world);
            var quay = journey.Spot(world.Overland);
            var line = roads?.LineFrom(quay.X, quay.Y, journey.Legs, journey.Leg);
            if (line != null) leg.Wait = RoadNetwork.WaitFor(line, world.Time.TotalMinutes); // later than planned is another ship
            world.PlayerGold -= leg.Fare;
            journey.PaidLeg = journey.Leg;
            journey.SailsAt = world.Time.TotalMinutes + leg.Wait;
            Note(world, $"passage_paid gold:{leg.Fare} wait:{leg.Wait}");
            return null;
        }

        /// <summary>What happened between two places belongs to the traveller. There is no site to write it down for.</summary>
        public static void Note(WorldState world, string what)
        {
            if (world.Actors.TryFirstByRole(ActorRole.Player, out var player)) world.Events?.Append(new WorldEvent(world.Time, WorldEventKind.ChronicleEvent, player.Id, default, what));
        }
    }
}
