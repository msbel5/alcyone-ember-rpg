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
            var journey = new Journey { Rules = RoadNetwork.Rules, From = from, To = to.Value, Start = start };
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
        public static string Walk(WorldState world, RoadNetwork roads, int minutes)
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
                journey.Waiting = journey.Coming;
                journey.Coming = null;
                journey.Status = JourneyStatus.Event;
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

        /// <summary>Whether a night ended between two minutes of the clock.</summary>
        public static bool IsDawnBetween(long before, long now)
            => (before - PlayerRestService.DawnHour * 60) / RoadNetwork.DayMinutes != (now - PlayerRestService.DawnHour * 60) / RoadNetwork.DayMinutes;

        private const int NightHours = 8;

        /// <summary>At the quay: the ship leaves on its day, and the fare is paid once, for the way that was agreed to.</summary>
        public static string Board(WorldState world, RoadNetwork roads)
        {
            var journey = world.Journey;
            var leg = journey.Now;
            if (leg == null || leg.Fare == 0 || journey.PaidLeg >= journey.Leg) return null;
            if (world.PlayerGold < leg.Fare)
            {
                journey.Status = JourneyStatus.Halted;
                return $"The passage costs {leg.Fare} gold and you have {world.PlayerGold}. The party waits on the quay.";
            }
            var quay = journey.Spot(world.Overland);
            var line = roads?.LineFrom(quay.X, quay.Y, journey.Legs, journey.Leg);
            if (line != null) leg.Wait = RoadNetwork.WaitFor(line, world.Time.TotalMinutes); // later than planned is another ship
            world.PlayerGold -= leg.Fare;
            journey.PaidLeg = journey.Leg;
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
