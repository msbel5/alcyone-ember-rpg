using System;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Overland;
using EmberCrpg.Domain.World;
using EmberCrpg.Simulation.AiDm;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Simulation.Overland
{
    /// <summary>What waits on the road, in words: for the page of the road, and out of the mouth of the one who stands there.</summary>
    public static partial class RoadEvents
    {
        private static string KindOf(Journey journey) => journey.Waiting.TrimEnd('+');

        /// <summary>Whom the event that waits is about. It is the one it was settled for, also when the player has met somebody
        /// else since or another outlaw has come nearer.</summary>
        private static ActorRecord Met(WorldState world)
        {
            var journey = world.Journey;
            string kind = KindOf(journey);
            if (kind == Water) return null;
            return journey.WaitingWho != 0UL ? world.Actors.TryGet(new ActorId(journey.WaitingWho), out var who) ? who : null : Somebody(world, kind);
        }

        /// <summary>True while this person waits for an answer of the player beside the road.</summary>
        public static bool IsOpenWith(WorldState world, ActorId who) => world?.Journey?.Waiting != null && !who.IsEmpty && world.Journey.WaitingWho == who.Value;

        /// <summary>Whoever stands with a blade in the way wants to be answered before anybody lies down to sleep.</summary>
        public static bool IsDemand(WorldState world) => world?.Journey?.Waiting != null && KindOf(world.Journey) == Fire;

        /// <summary>What waits, in words, with everything that can be done about it. Reading changes nothing. The last choice
        /// always passes by.</summary>
        public static RoadScene Read(WorldState world)
        {
            var journey = world.Journey;
            if (journey?.Waiting == null) return null;
            bool standing = journey.Status == JourneyStatus.Halted, looked = standing || journey.Waiting.EndsWith(Seen, StringComparison.Ordinal);
            string kind = KindOf(journey);
            var scene = new RoadScene();
            var who = Met(world);
            if (who != null) scene.Person = who.Id;
            string name = who?.Name ?? "someone", town = HomeOf(world, who);
            if (!looked) scene.Offer(Look, "LOOK CLOSER");
            switch (kind)
            {
                case Rider:
                    scene.Title = "A rider without a horse";
                    scene.Text = looked ? $"{name} of {town}, with an arrow's cut in the side and a long way still to walk. {Odds(world, PlayerAttempt.FirstAid)}"
                        : "Somebody stands bent at the edge of the road and holds one side. The hoofmarks lead on without a rider.";
                    scene.Says = $"An arrow, out of the trees. The horse ran on with everything I had. It is a long way to {town} on foot. {Odds(world, PlayerAttempt.FirstAid)}";
                    scene.Offer("dress", "DRESS THE WOUND · AN HOUR", "Hold still. I will dress that wound, it takes an hour.");
                    if (JourneyRules.Meals(world) > 0) scene.Offer("share", "SHARE A MEAL", "Here, eat something.");
                    scene.Offer(Pass, "GO ON", "I cannot stay. Good luck to you.");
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
                    string known = Paid(world) ? " It is known that you pay." : string.Empty;
                    scene.Title = "A fire beside the road";
                    scene.Text = looked ? $"{name}, and not for the first time here. {toll} gold and you were never seen.{known} {Odds(world, PlayerAttempt.Bluff)}"
                        : "Someone stands in front of it, with the light behind and something long in one hand.";
                    scene.Says = $"This is my road tonight. {toll} gold and you were never seen.{known} {Odds(world, PlayerAttempt.Bluff)}";
                    if (world.PlayerGold >= toll) scene.Offer("pay", $"PAY {toll} GOLD", $"Here are your {toll} gold.");
                    scene.Offer("talk", "TALK YOUR WAY PAST", "There is nothing on us that is worth your trouble.");
                    scene.Offer(Fight, "DRAW YOUR WEAPON", "Then draw.");
                    scene.Offer(Pass, "GO ROUND THEM · 3 HOURS", "Keep your road. We go round it, if it costs us three hours.");
                    break;
                case Trader:
                    var wagon = who == null ? null : WagonDrivers.WagonOf(world, who.Id);
                    var line = wagon == null ? null : world.FindTradeRoute(wagon.RouteId);
                    string load = line == null ? "an empty wagon" : $"{wagon.PayloadRemaining} loads of {line.ItemTag.Replace('_', ' ')} for {NameOf(world, line.DestinationSiteId)}";
                    scene.Title = "A wagon on the road";
                    scene.Text = looked ? $"{name} of {town}, with {load} and a box of small wares under the seat." : "First there are bells, then a wagon with its cover laced down. Whoever drives it lifts a hand.";
                    scene.Says = $"Well met. I have {load}, and that is promised. The box under the seat is mine to sell.";
                    scene.Offer("news", "ASK WHAT THE ROADS TELL", "What do the roads tell?");
                    scene.Offer(Pass, "WAVE AND GO ON", "Safe roads to you.");
                    break;
                default:
                    scene.Title = "A face you know";
                    scene.Text = looked ? $"{name} of {town}. {Past(world, who)} {Odds(world, PlayerAttempt.Recruit)}"
                        : "Between the crates on the quay somebody raises a hand, and means you.";
                    scene.Says = $"You, here! {Past(world, who)} I know the captain of this ship, if that is any use to you. {Odds(world, PlayerAttempt.Recruit)}";
                    scene.Offer("sit", "SIT DOWN TOGETHER", "Sit down with me until the ship is here.");
                    scene.Offer("captain", "ASK FOR A WORD WITH THE CAPTAIN", "Would you speak to the captain for me?");
                    scene.Offer(Pass, "NOD AND LET IT BE", "Another time.");
                    break;
            }
            if (who != null && !standing)
                scene.Choices.Insert(scene.Choices.Count - 1, new RoadChoice { Id = Meet, Label = kind == Trader ? "STOP AND TRADE" : kind == Fire ? "STOP AND STEP UP TO THEM" : "STOP AND MEET THEM" });
            return scene;
        }

        private static string Past(WorldState world, ActorRecord who) => NpcLocalVoice.Recall(world, who?.Id ?? default) ?? "We met, some time ago.";

        /// <summary>What somebody says when they are asked for news and have come a long way.</summary>
        private static string Tidings(WorldState world, ActorRecord who)
        {
            var line = WagonDrivers.WagonOf(world, who.Id) is { } wagon ? world.FindTradeRoute(wagon.RouteId) : null;
            var from = line?.OriginSiteId ?? default;
            string heard = line == null ? null : world.Rumors.FindLast(rumor => rumor.SiteId.Equals(from))?.Text;
            if (heard != null) return $"In {NameOf(world, from)} they say this. {heard}";
            return line != null && Residents.TryTownOf(line.DestinationSiteId, out var to) && LocalPast.Tell(world, to, Residents.SeedOf(world, who.Id)) is { } past ? past : "The roads are quiet. I like them quiet.";
        }

        private static bool Paid(WorldState world) => world.Actors.TryFirstByRole(ActorRole.Player, out var player) && world.NpcMemory.TryGet(player.Id, out var memory)
            && memory.Events.Any(fact => fact.EventType == OnTheRoad && fact.SubjectId == Fire && fact.ItemTemplateId == "pay");

        private static int Toll(WorldState world) => 15 + (Paid(world) ? 10 : 0);

        private static int UntilMorning(WorldState world) => (int)((6 * 60 - world.Time.TotalMinutes % 1440 + 1440) % 1440);

        private static string HomeOf(WorldState world, ActorRecord actor) => actor != null && Residents.SeedOf(world, actor.Id) is { } seed
            && world.Overland.TryGetSettlement(seed.Home, out var home) ? home.Name : "somewhere";

        private static string NameOf(WorldState world, SiteId site) => Residents.TryTownOf(site, out var town) && world.Overland.TryGetSettlement(town, out var place) ? place.Name : "somewhere";

        private static string Odds(WorldState world, PlayerAttempt action)
        {
            if (!world.Actors.TryFirstByRole(ActorRole.Player, out var player)) return string.Empty;
            var (skill, _, threshold) = PlayerActionRules.OddsOf(world, player, action);
            return $"[{skill} {threshold}%]";
        }
    }
}
