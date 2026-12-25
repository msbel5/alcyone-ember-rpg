using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.Rng;
using BiomeKind = EmberCrpg.Domain.Overland.BiomeKind;

namespace EmberCrpg.Simulation.Overland
{
    public sealed class RoadChoice
    {
        public string Id, Label;
    }

    /// <summary>What the player sees when something waits on the road, and what can be done about it.</summary>
    public sealed class RoadScene
    {
        public string Title, Text;
        public readonly List<RoadChoice> Choices = new List<RoadChoice>();
        /// <summary>Who it is about, or empty.</summary>
        public ActorId Person;
        internal void Offer(string id, string label) => Choices.Add(new RoadChoice { Id = id, Label = label });
    }

    /// <summary>
    /// What happens on a road between two places: a rider without a horse, water over the road, a fire beside it and a face
    /// one knows in a harbour. Whether and when is settled when the party sets foot on a stretch, from the world's own
    /// number, the place and the day, so the same road brings the same. Each kind comes at most once on a journey, days
    /// apart, and every one of them can be passed by. Who one meets is somebody of this world and remembers it afterwards.
    /// </summary>
    public static class RoadEvents
    {
        public const string Rider = "rider", Water = "water", Fire = "fire", Face = "face";
        public const string Look = "look", Pass = "pass", Fight = "fight";
        private const string Seen = "+";

        private const int Apart = 4 * RoadNetwork.DayMinutes; // from one to the next
        private static readonly (string Kind, int Chance)[] Kinds = { (Fire, 30), (Rider, 30), (Water, 35), (Face, 80) };

        /// <summary>The party begins a stretch. Settles what it will meet on it.</summary>
        public static void Prepare(WorldState world)
        {
            var journey = world.Journey;
            (journey.Coming, journey.ComingAt, journey.ComingWho) = (null, 0, 0UL);
            var leg = journey.Now;
            // The road between two neighbours stays as quiet as it always was.
            if (leg == null || world.IsShortAdventure || journey.Legs.Count < 2) return;
            if (journey.Events.Count > 0 && journey.Spent - Row(journey.Events[journey.Events.Count - 1]).Spent < Apart) return;
            long begins = world.Time.TotalMinutes - journey.Minutes;
            foreach (var (kind, chance) in Kinds)
            {
                if (journey.Events.Any(row => Row(row).Kind == kind) || Dice(world, leg, begins, kind).RollPercent() > chance) continue;
                int at = Minute(world, journey, leg, begins, kind);
                var who = at < 0 || kind == Water ? null : Who(world, kind);
                if (at < 0 || kind != Water && who == null) continue;
                (journey.Coming, journey.ComingAt, journey.ComingWho) = (kind, at, who?.Id.Value ?? 0UL);
                return;
            }
        }

        /// <summary>Time has passed since the halt. What was still to come comes all the same, to the same person, and at the
        /// next hour that suits it. Only when that is gone the road is looked at anew.</summary>
        public static void Reconsider(WorldState world)
        {
            var journey = world.Journey;
            if (journey.Coming != null && journey.Now != null)
            {
                string kind = journey.Coming;
                var who = kind == Water ? null : journey.ComingWho == 0UL ? Who(world, kind) : world.Actors.TryGet(new ActorId(journey.ComingWho), out var known) && IsFree(world, known) ? known : null;
                long begins = world.Time.TotalMinutes - journey.Minutes;
                int at = kind != Water && who == null ? -1 : journey.ComingAt > journey.Minutes && Suits(kind, begins + journey.ComingAt) ? journey.ComingAt : Minute(world, journey, journey.Now, begins, kind);
                if (at >= 0)
                {
                    (journey.ComingAt, journey.ComingWho) = (at, who?.Id.Value ?? 0UL);
                    return;
                }
            }
            Prepare(world);
        }

        private static bool Suits(string kind, long minute)
        {
            int hour = (int)(minute / 60 % 24);
            return kind == Face || (kind == Rider ? hour >= 7 && hour < 18 : hour >= 20 || hour < 4);
        }

        /// <summary>The minute of this stretch at which it happens, or -1 when the hours or the land do not fit.</summary>
        private static int Minute(WorldState world, Journey journey, JourneyLeg leg, long begins, string kind)
        {
            if (kind == Face) return leg.Wait >= 120 && journey.Minutes < 60 ? 60 : -1;
            if (leg.Kind == WayKind.Ship) return -1;
            var biome = world.Overland.TryGetTile(leg.X, leg.Y, out var tile) ? tile.Biome : BiomeKind.Plains;
            if (kind == Water && (leg.Kind != WayKind.Road || biome == BiomeKind.Desert || biome == BiomeKind.Mountain || biome == BiomeKind.Ash)) return -1;
            int from = Math.Max(journey.Minutes + 30, 30), until = leg.Minutes - 30;
            // Resuming near the end must not schedule a meeting at or beyond the next tile.
            if (from > until) return -1;
            for (int tries = 0, at = from + Dice(world, leg, begins, kind + "at").NextInt(Math.Max(1, until - from)); tries < 24; tries++, at += 60)
            {
                if (at >= until) at = from + (at - until) % Math.Max(1, until - from);
                if (Suits(kind, begins + at)) return at;
            }
            return -1;
        }

        private static XorShiftRng Dice(WorldState world, JourneyLeg leg, long minute, string what)
        {
            uint seed = 2166136261u;
            foreach (char letter in what) seed = (seed ^ letter) * 16777619u;
            unchecked
            {
                seed ^= (uint)(world.WorldProfile?.Seed ?? (uint)world.RoomSeed) * 2654435761u ^ (uint)leg.X * 2246822519u ^ (uint)leg.Y * 3266489917u ^ (uint)(minute / RoadNetwork.DayMinutes) * 668265263u;
                seed = (seed ^ (seed >> 15)) * 2246822519u;
                seed = (seed ^ (seed >> 13)) * 3266489917u;
            }
            return new XorShiftRng(seed == 0u ? 1u : seed);
        }

        private static (int Spent, string Kind, string Outcome) Row(string row)
        {
            var parts = row.Split('|');
            return parts.Length == 3 && int.TryParse(parts[0], out int spent) ? (spent, parts[1], parts[2]) : (0, string.Empty, string.Empty);
        }

        /// <summary>
        /// Somebody of this world who can be there: for a rider one of the place the party is bound for, for a fire the
        /// outlaw who roams nearest, for a face the one the player met last. The same for the same state of the world.
        /// </summary>
        private static ActorRecord Who(WorldState world, string kind)
        {
            var journey = world.Journey;
            bool Free(ActorRecord actor) => IsFree(world, actor);
            if (kind == Rider)
            {
                var home = new SettlementId(journey.To);
                var there = world.Actors.Records.Where(actor => Free(actor) && actor.Role == ActorRole.Talker && Residents.SeedOf(world, actor.Id)?.Home.Equals(home) == true).ToList();
                return there.Count == 0 ? null : there[Dice(world, journey.Now, (long)journey.To, kind).NextInt(there.Count)];
            }
            if (kind == Fire)
            {
                ActorRecord nearest = null;
                double least = Roams;
                var here = journey.Spot(world.Overland);
                foreach (var outlaw in world.Actors.RecordsByRole(ActorRole.Enemy))
                {
                    if (!Free(outlaw) || Residents.SeedOf(world, outlaw.Id)?.Role != NpcRole.Outlaw || outlaw.Home.Equals(outlaw.DayAnchor)) continue; // the ones with a lair stay in it
                    double away = WorldSpot.At(outlaw.Position).MetresTo(here, world.Overland);
                    if (away < least) (nearest, least) = (outlaw, away);
                }
                return nearest;
            }
            ActorRecord known = null;
            long met = -1;
            foreach (var memory in world.NpcMemory.Memories)
                foreach (var fact in memory.Events)
                    if (fact.EventType == "met_player" && fact.Timestamp.TotalMinutes > met && world.Actors.TryGet(memory.ActorId, out var actor) && Free(actor) && actor.Role != ActorRole.Enemy)
                        (known, met) = (actor, fact.Timestamp.TotalMinutes);
            return known;
        }

        private static bool IsFree(WorldState world, ActorRecord actor) => actor.IsAlive && actor.Role != ActorRole.Player && !CompanionService.IsCompanion(world, actor.Id);

        /// <summary>Whom the event that waits is about. It is the one it was settled for, also when the player has met somebody
        /// else since or another outlaw has come nearer.</summary>
        private static ActorRecord Met(WorldState world, string kind)
            => kind == Water ? null : world.Journey.WaitingWho != 0UL && world.Actors.TryGet(new ActorId(world.Journey.WaitingWho), out var who) ? who : Who(world, kind);

        private const double Roams = 5d * WorldSpot.TileMetres;

        // ----- the player's turn

        /// <summary>What waits, in words, with everything that can be done about it. Reading changes nothing.</summary>
        public static RoadScene Read(WorldState world)
        {
            var journey = world.Journey;
            if (journey?.Waiting == null) return null;
            bool looked = journey.Waiting.EndsWith(Seen, StringComparison.Ordinal);
            string kind = journey.Waiting.TrimEnd('+');
            var scene = new RoadScene();
            var who = Met(world, kind);
            if (who != null) scene.Person = who.Id;
            string name = who?.Name ?? "someone", town = HomeOf(world, who);
            if (!looked) scene.Offer(Look, "LOOK CLOSER");
            switch (kind)
            {
                case Rider:
                    scene.Title = "A rider without a horse";
                    scene.Text = looked ? $"{name} of {town}, with an arrow's cut in the side and a long way still to walk. {Odds(world, PlayerAttempt.FirstAid)}"
                        : "Somebody sits at the edge of the road and holds one side. The hoofmarks lead on without a rider.";
                    scene.Offer("dress", "DRESS THE WOUND · AN HOUR");
                    if (JourneyRules.Meals(world) > 0) scene.Offer("share", "SHARE A MEAL");
                    scene.Offer(Pass, "GO ON");
                    break;
                case Water:
                    int hours = UntilMorning(world) / 60;
                    scene.Title = "Water over the road";
                    scene.Text = looked ? $"It is waist deep and pulls. By morning it will have run off, in {hours} hours. An old bridge lies half a night to the side. {Odds(world, PlayerAttempt.Sneak)}"
                        : "The road goes down into the dark and does not come up again. Water, and a lot of it.";
                    scene.Offer("wait", $"WAIT FOR MORNING · {hours} HOURS");
                    scene.Offer("ford", "WADE THROUGH");
                    scene.Offer("bridge", "TAKE THE BRIDGE · 6 HOURS");
                    break;
                case Fire:
                    int toll = Toll(world);
                    scene.Title = "A fire beside the road";
                    scene.Text = looked ? $"{name}, and not for the first time here. {toll} gold and you were never seen.{(Paid(world) ? " It is known that you pay." : string.Empty)} {Odds(world, PlayerAttempt.Bluff)}"
                        : "Someone stands in front of it, with the light behind and something long in one hand.";
                    if (world.PlayerGold >= toll) scene.Offer("pay", $"PAY {toll} GOLD");
                    scene.Offer("talk", "TALK YOUR WAY PAST");
                    scene.Offer(Fight, "DRAW YOUR WEAPON");
                    scene.Offer(Pass, "GO ROUND THEM · 3 HOURS");
                    break;
                default:
                    scene.Title = "A face you know";
                    scene.Text = looked ? $"{name} of {town}. {NpcLocalVoice.Recall(world, who?.Id ?? default) ?? "We met, some time ago."} {Odds(world, PlayerAttempt.Recruit)}"
                        : "Between the crates on the quay somebody raises a hand, and means you.";
                    scene.Offer("sit", "SIT DOWN TOGETHER");
                    scene.Offer("captain", "ASK FOR A WORD WITH THE CAPTAIN");
                    scene.Offer(Pass, "NOD AND LET IT BE");
                    break;
            }
            return scene;
        }

        /// <summary>
        /// The player has chosen. Every answer counts once: it is written down, and after it the road goes on, except when
        /// steel was drawn. Returns what came of it, or null when that choice is not there.
        /// </summary>
        public static string Answer(WorldState world, string choice, out bool fight)
        {
            fight = false;
            var journey = world.Journey;
            var scene = Read(world);
            if (scene == null || scene.Choices.All(offered => offered.Id != choice)) return null;
            string kind = journey.Waiting.TrimEnd('+');
            if (choice == Look)
            {
                journey.Waiting = kind + Seen;
                return Read(world).Text;
            }
            var who = Met(world, kind);
            string name = who?.Name ?? "someone";
            var dice = Dice(world, journey.Now, journey.Spent + 7L * RoadNetwork.DayMinutes * journey.Legs.Count, kind + choice);
            int gold = 0;
            string outcome = choice, said;
            switch (kind + " " + choice)
            {
                case Rider + " dress":
                    journey.Delay += 60;
                    if (!Succeeds(world, PlayerAttempt.FirstAid, dice, out string roll))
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
            (journey.Waiting, journey.WaitingWho) = (null, 0UL);
            (journey.Coming, journey.ComingWho) = (null, 0UL);
            if (fight) JourneyRules.Halt(world);
            else journey.Status = JourneyStatus.Underway;
            journey.Events.Add($"{journey.Spent}|{kind}|{outcome}");
            if (world.Actors.TryFirstByRole(ActorRole.Player, out var traveller))
                world.NpcMemory.GetOrCreate(traveller.Id).RecordEvent(new InteractionEvent(world.Time, OnTheRoad, who?.Id ?? default, kind, outcome, gold, traveller.Position));
            JourneyRules.Note(world, $"road_event {kind}:{outcome} gold:{gold}");
            return said;
        }

        private const string OnTheRoad = "on_the_road";

        /// <summary>The one behind the fire, for the one who puts him into the scene.</summary>
        public static ActorRecord Foe(WorldState world) => Met(world, Fire);

        private static bool Paid(WorldState world) => world.Actors.TryFirstByRole(ActorRole.Player, out var player) && world.NpcMemory.TryGet(player.Id, out var memory)
            && memory.Events.Any(fact => fact.EventType == OnTheRoad && fact.SubjectId == Fire && fact.ItemTemplateId == "pay");

        private static int Toll(WorldState world) => 15 + (Paid(world) ? 10 : 0);

        private static int UntilMorning(WorldState world) => (int)((6 * 60 - world.Time.TotalMinutes % 1440 + 1440) % 1440);

        private static string HomeOf(WorldState world, ActorRecord actor) => actor != null && Residents.SeedOf(world, actor.Id) is { } seed
            && world.Overland.TryGetSettlement(seed.Home, out var home) ? home.Name : "somewhere";

        private static void Remember(WorldState world, ActorRecord who, string what)
        {
            if (who != null && world.Actors.TryFirstByRole(ActorRole.Player, out var player))
                world.NpcMemory.GetOrCreate(who.Id).RecordEvent(new InteractionEvent(world.Time, "witnessed", player.Id, what, NpcLocalVoice.Together, 0, who.Position));
        }

        private static string Odds(WorldState world, PlayerAttempt action)
        {
            if (!world.Actors.TryFirstByRole(ActorRole.Player, out var player)) return string.Empty;
            var (skill, _, threshold) = PlayerActionRules.OddsOf(world, player, action);
            return $"[{skill} {threshold}%]";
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
