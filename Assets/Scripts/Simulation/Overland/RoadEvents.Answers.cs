using System;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Rng;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.WorldDirector;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>
    /// The player's turn. The page of the road, a word said to somebody beside it and a typed sentence all give the same
    /// answers, and each counts once. A party that has stopped meets the same person in the flesh, with the same matter
    /// open between them, until it is settled or somebody goes away.
    /// </summary>
    public static partial class RoadEvents
    {
        public const string Look = "look", Pass = "pass", Fight = "fight", Meet = "meet";
        private const string Seen = "+";
        private const string OnTheRoad = "on_the_road";
        private const int OutOfSight = 200;

        /// <summary>
        /// The player has chosen. Every answer counts once: it is written down, and after it the road goes on, except when
        /// steel was drawn or the party has stopped. Returns what came of it, or null when that choice is not there.
        /// </summary>
        /// <param name="ground">The land beside the road, for a save from before somebody stood there.</param>
        public static string Answer(WorldState world, string choice, out bool fight, WorldGround ground = null)
        {
            fight = false;
            var journey = world.Journey;
            var scene = Read(world);
            if (scene == null || scene.Choices.All(offered => offered.Id != choice)) return null;
            string kind = KindOf(journey);
            if (choice == Look)
            {
                journey.Waiting = kind + Seen;
                return Read(world).Text;
            }
            if (kind != Water && !Wayfarers.IsAway(world, scene.Person)) PutThem(world, ground);
            if (choice == Meet)
            {
                journey.Waiting = kind + Seen;
                JourneyRules.Halt(world);
                return "The party stops.";
            }
            var who = Met(world);
            string name = who?.Name ?? "someone", roll;
            var dice = Dice(world, journey.Now, journey.Spent + 7L * RoadNetwork.DayMinutes * journey.Legs.Count, kind + choice);
            int gold = 0;
            string outcome = choice, said;
            switch (kind + " " + choice)
            {
                case Rider + " dress":
                    journey.Delay += 60;
                    // The same try as in any other place, so that nobody treats this wound twice.
                    string tended = PlayerActionRules.Resolve(world, PlayerAttempt.FirstAid, who, who.Position, false, false, out bool held);
                    roll = tended.Substring(Math.Max(0, tended.LastIndexOf('[')));
                    if (!held)
                    {
                        outcome = "slipped";
                        said = $"The dressing slips. {name} thanks you all the same and limps on. {roll}";
                        Remember(world, who, "you tried to bind my wound on the road. It was kindly meant");
                        break;
                    }
                    world.PlayerReputation++;
                    said = $"The bleeding stops. {name} gets up, tries a step and then another. “{HomeOf(world, who)} will hear of this.” {roll}";
                    Remember(world, who, "you bound my wound on the road. I would not have come home without you");
                    break;
                case Rider + " share":
                    JourneyRules.EatOne(world);
                    Living.Actions.FoodOperations.Feed(who);
                    world.PlayerReputation++;
                    said = $"{name} eats like somebody who has not since yesterday, and gets up a little straighter.";
                    Remember(world, who, "you shared your food with me on the road");
                    break;
                case Rider + " " + Pass:
                    said = "You leave the rider to the road.";
                    Remember(world, who, "you walked past me when I sat hurt at the road");
                    break;
                case Water + " wait":
                    journey.Delay += UntilMorning(world);
                    said = "You sit down where it is dry and wait for the light.";
                    break;
                case Water + " bridge":
                    journey.Delay += 360;
                    said = "The bridge is where it always was, half a night away and half a night back.";
                    break;
                case Water + " ford":
                    if (Succeeds(world, PlayerAttempt.Sneak, dice, out roll)) said = $"One step, and the next. You come out on the other side, wet to the chest. {roll}";
                    else
                    {
                        outcome = "swept";
                        int lost = 0;
                        while (lost < 3 && JourneyRules.EatOne(world)) lost++;
                        if (lost == 0 && world.Actors.TryFirstByRole(ActorRole.Player, out var player))
                            player.ApplyVitals(player.Vitals.WithHealth(new VitalStat(Math.Max(1, player.Vitals.Health.Current - player.Vitals.Health.Max / 5), player.Vitals.Health.Max)));
                        said = (lost > 0 ? $"The water takes your feet and {(lost == 1 ? "a meal" : lost + " meals")} from your pack before you find ground again. " : "The water throws you against the stones. You find ground again, bruised. ") + roll;
                    }
                    break;
                case Fire + " pay":
                    gold = -Toll(world);
                    said = $"The coins change hands ({world.PlayerGold} → {world.PlayerGold + gold}). {name} steps aside.";
                    Remember(world, who, "you paid me for a quiet road");
                    break;
                case Fire + " talk":
                    if (Succeeds(world, PlayerAttempt.Bluff, dice, out roll))
                    {
                        said = $"{name} laughs, spits into the fire and waves you through. {roll}";
                        Remember(world, who, "you talked your way past my fire");
                        break;
                    }
                    fight = true;
                    outcome = "seen through";
                    said = $"{name} has heard better. The blade comes up. {roll}";
                    break;
                case Fire + " " + Fight:
                    fight = true;
                    said = $"{name} was waiting for that.";
                    break;
                case Fire + " " + Pass:
                    journey.Delay += 180;
                    said = "You leave the road, and it costs you three hours in the dark to find it again.";
                    break;
                case Trader + " news":
                    said = $"“{Tidings(world, who)}”";
                    Remember(world, who, "you asked me for news on the open road");
                    break;
                case Trader + " " + Pass:
                    said = "The bells go by, and for a while you still hear them.";
                    break;
                case Face + " sit":
                    said = $"You share a crate and what there is to tell. {NpcLocalVoice.Recall(world, who.Id)}";
                    Remember(world, who, "we sat on the quay together and waited for the ship");
                    break;
                case Face + " captain":
                    if (Succeeds(world, PlayerAttempt.Recruit, dice, out roll))
                    {
                        gold = Math.Max(1, journey.Now.Fare / 3);
                        said = $"{name} knows the captain. {gold} gold of the fare come back ({world.PlayerGold} → {world.PlayerGold + gold}). {roll}";
                    }
                    else
                    {
                        outcome = "refused";
                        said = $"{name} asks. The captain shakes his head. {roll}";
                    }
                    Remember(world, who, "I spoke to the captain for you");
                    break;
                default:
                    said = "You nod to each other. The ship is not here yet.";
                    break;
            }
            world.PlayerGold += gold;
            Close(world, outcome, gold);
            if (fight) Draw(world, who);
            else if (who != null) Wayfarers.GoOn(world, who, kind == Rider && (choice == Pass || outcome == "slipped") ? RoadNetwork.DayMinutes / 2 : 0); // with an open wound one is slower
            return said;
        }

        // Written down once, with the person and the stretch it belongs to. A party that has stopped stays where it is.
        private static void Close(WorldState world, string outcome, int gold)
        {
            var journey = world.Journey;
            string kind = KindOf(journey);
            var who = Met(world);
            (journey.Waiting, journey.WaitingWho, journey.Coming, journey.ComingWho) = (null, 0UL, null, 0UL);
            if (journey.Status == JourneyStatus.Event) journey.Status = JourneyStatus.Underway;
            journey.Events.Add($"{journey.Spent}|{kind}|{outcome}|{journey.Leg}|{who?.Id.Value ?? 0UL}");
            if (world.Actors.TryFirstByRole(ActorRole.Player, out var traveller))
                world.NpcMemory.GetOrCreate(traveller.Id).RecordEvent(new InteractionEvent(world.Time, OnTheRoad, who?.Id ?? default, kind, outcome, gold, traveller.Position));
            JourneyRules.Note(world, $"road_event {kind}:{outcome} gold:{gold}");
        }

        // The truce is over. Whoever loses them from here finds them here again.
        private static void Draw(WorldState world, ActorRecord foe)
        {
            if (world.Journey.Status != JourneyStatus.Halted) JourneyRules.Halt(world);
            world.Wayfarers.RemoveAll(row => row.Who.Equals(foe.Id));
            foe.Rehome(foe.Position, foe.Position);
        }

        /// <summary>The player raises a hand against somebody of the road. That settles whatever was open between them. An outlaw
        /// draws, and everybody else runs, away from the wagon if they had one.</summary>
        public static void Struck(WorldState world, ActorRecord who)
        {
            if (Wayfarers.Find(world, who.Id) is not { } row) return;
            if (IsOpenWith(world, who.Id)) Close(world, Fight, 0);
            if (who.Role == ActorRole.Enemy)
            {
                Draw(world, who);
                return;
            }
            WagonDrivers.Lose(world, who);
            if (row.Flees) return;
            row.Flees = true;
            Wayfarers.GoOn(world, who);
        }

        /// <summary>The two have traded, and that was what they stopped for.</summary>
        public static void Traded(WorldState world, ActorId with)
        {
            if (IsOpenWith(world, with)) Close(world, "traded", 0);
        }

        /// <summary>Whoever it was about is dead, has gone on with the wagon or comes along with the party. Then there is nobody
        /// left to answer, and no dice are thrown for it.</summary>
        public static void Lapse(WorldState world)
        {
            if (world.Journey?.Waiting == null || KindOf(world.Journey) == Water) return;
            var who = Met(world);
            var row = who == null ? null : Wayfarers.Find(world, who.Id);
            string outcome = who == null ? "gone" : !who.IsAlive ? "dead" : CompanionService.IsCompanion(world, who.Id) ? "joined"
                : row is { Town: 0UL } && who.Position.ChebyshevDistanceTo(world.Journey.Spot(world.Overland).Cell) > OutOfSight ? "gone" : null;
            if (outcome != null) Close(world, outcome, 0);
        }

        /// <summary>The party goes another way than the one it was on. Whoever still waits there is left behind.</summary>
        public static void Leave(WorldState world)
        {
            Lapse(world);
            if (world.Journey?.Waiting != null) Answer(world, Read(world).Choices.Last().Id, out _);
        }

        private static void Remember(WorldState world, ActorRecord who, string what)
        {
            if (who != null && world.Actors.TryFirstByRole(ActorRole.Player, out var player))
                world.NpcMemory.GetOrCreate(who.Id).RecordEvent(new InteractionEvent(world.Time, "witnessed", player.Id, what, NpcLocalVoice.Together, 0, who.Position));
        }

        private static bool Succeeds(WorldState world, PlayerAttempt action, XorShiftRng dice, out string roll)
        {
            world.Actors.TryFirstByRole(ActorRole.Player, out var player);
            var (skill, attribute, threshold) = PlayerActionRules.OddsOf(world, player, action);
            int rolled = dice.RollPercent();
            roll = $"[{skill} · {attribute} · d100 {rolled} vs {threshold} · {(rolled <= threshold ? "success" : "failure")}]";
            return rolled <= threshold;
        }
    }
}
