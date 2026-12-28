using System;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;

namespace EmberCrpg.Simulation.Quest
{
    /// <summary>
    /// The Warden of the large world, once the copper is read. It stands behind its shut seal, stronger than anything before. There
    /// are two ways past it: the key and the blade, or the last line of the copper. That line is scratched out. Whoever reads old
    /// script knows what it said, and tells it to somebody their town has reason to trust. It names a price, and the price is paid
    /// at the seal, once, after a yes to exactly that.
    /// </summary>
    public static class LastWatch
    {
        private const int Share = 5; // of the health one can ever have

        /// <summary>The third act of the large world, in the delve it ends in.</summary>
        public static bool IsAt(WorldState world, ulong site)
            => world?.MainQuest is { Act: 3 } quest && !world.IsShortAdventure && site != 0UL && site == quest.FinalDelveId;

        /// <summary>One stands before the shut seal, and everything is still open.</summary>
        public static bool Waits(WorldState world, ulong site) => IsAt(world, site) && !DelveSiteRules.Read(world, site).DoorOpen;

        /// <summary>The copper is read, or an older game is opened that had read it: the Warden stands in its full strength behind
        /// a shut seal, and the key lies where it lay. It alone is touched, and only once. Whoever lives there stays who they are.</summary>
        /// <returns>What there is to tell about it, or null when it already stands so.</returns>
        public static string Rouse(WorldState world)
        {
            ulong site = world.MainQuest.FinalDelveId;
            if (!IsAt(world, site)) return null;
            var warden = DelveDwellers.At(site, DelveDwellers.WardenSlot);
            bool known = world.Actors.TryGet(Residents.BodyOf(warden), out var body);
            if (known && body.IsAlive && body.Vitals.Health.Max >= DelveSiteRules.LastWardenHealth) return null; // the fight is on, or was
            bool opened = DelveSiteRules.Read(world, site).DoorOpen;
            if (!known && !opened) return null; // nobody has been there: it is made as it should be
            bool fell = known && !body.IsAlive;
            if (known) DelveDwellers.TakeAway(world, warden);
            if (opened) DelveSiteRules.ShutAgain(world, site);
            return (fell ? "You struck its Warden down before you knew that. It has risen again." : "Its Warden is awake now.")
                + " It is stronger than anything you have met" + (opened ? ", its seal is shut, and the key hangs where it hung." : ".");
        }

        /// <summary>What a careful eye finds before the seal, and every word of it is so: how it comes, when it is weak, where it
        /// cannot follow, and what stands in its way.</summary>
        public const string Signs = "Something large turns over behind the stone. Long straight tracks run through the dust under the door, from wall to wall: it goes for people in one rush, "
            + "and where it missed it needed time to find its feet. Round the pillar in the middle there are none. None leads past this door.";

        /// <summary>The same with what is still open to the player.</summary>
        public static string BeforeTheSeal(WorldState world, ulong site)
            => Signs + (world.PlayerInventory.Contains(Inventory.WorldItemCatalog.TarnishedKeyTemplateId) ? " Your key fits the lock." : " The seal is locked, and its key lies somewhere in these halls.");

        // ----- the last line

        public const string Missing = "The last line is scratched out.";

        /// <summary>What the scratched line said.</summary>
        public const string Line = "The last line says that the Warden was a living thing once, and was set there against its will. It may lie down when somebody living "
            + "leaves a part of their own life in the stone of its door. It takes no gold and no promise, and it gives nothing back.";

        /// <summary>The player asks a reader for the line. A town trusts whoever has done something for one of its people and owes its
        /// watch nothing, and only then it is told. To ask costs nothing, and one may ask again.</summary>
        public static string Ask(WorldState world, NpcSeedRecord reader)
        {
            var quest = world.MainQuest;
            if (quest.HeardWitness) return Line;
            if (world.PlayerBountyGold > 0) return $"I know what it said. But the watch wants {world.PlayerBountyGold} gold from you, and I will not put such a thing into those hands. Settle that first.";
            if (!Trusts(world, reader, out string says, out string because))
            {
                string town = world.Overland != null && world.Overland.TryGetSettlement(reader.Home, out var place) ? place.Name : "this town";
                return $"I know what it said, but I do not know you. It is no light thing to put on a stranger. Do something for somebody here in {town}, and ask me again.";
            }
            quest.HeardWitness = true;
            quest.Reason = $"{reader.Name} told you of it, because {because}.";
            return $"{says} So I will tell you. {Line}";
        }

        private static bool Trusts(WorldState world, NpcSeedRecord reader, out string says, out string because)
        {
            (says, because) = ("I have walked beside you.", "you had walked side by side");
            if (world.CompanionIds.Contains(Residents.BodyOf(reader.Id))) return true;
            foreach (var person in world.NpcSeeds)
            {
                if (person == null || !person.Home.Equals(reader.Home) || !world.NpcMemory.TryGet(Residents.BodyOf(person.Id), out var memory)) continue;
                foreach (var known in memory.Events)
                {
                    if (known.EventType != PaidWork.Memory) continue;
                    string deed = "you " + known.SubjectId, told = deed.Replace(" my ", " their ");
                    (says, because) = person.Id.Equals(reader.Id) ? ($"I have not forgotten that {deed}.", told) : ($"{person.Name} told me that {told}.", $"{person.Name} had said that {told}");
                    return true;
                }
            }
            return false;
        }

        /// <summary>What the player knows of it in the third act, for the journal and the Dungeon Master.</summary>
        public static string WhatIsKnown(WorldState world, string delve)
            => $"The copper names the Warden of {delve}, who keeps the ember's name. It waits behind a shut seal, stronger than anything you have met. "
                + (world.MainQuest.HeardWitness ? "You know two ways past it: the key and the blade, or a part of your own life left in the stone of its door."
                    : Missing + " Whoever reads old script may know what it said.");

        // ----- the price

        /// <summary>What it costs: a fifth of all the health one can have, for good.</summary>
        public static int PriceFor(ActorRecord player) => Math.Max(1, player.Vitals.Health.Max / Share);

        public static string PriceInWords(ActorRecord player)
        {
            int price = PriceFor(player), most = player.Vitals.Health.Max;
            return $"You leave {price} of your {most} health in the stone. You can never again have more than {most - price}, and nobody can give it back. "
                + "The Warden lies down for good, and there is nobody left to fight.";
        }

        /// <summary>One deed: the price is paid, the Warden is gone, the seal is open and the story has its end. Nothing of it
        /// happens without the rest, and it cannot happen twice.</summary>
        public static bool TryLayToRest(WorldState world, ulong site, ActorRecord player)
        {
            if (player == null || !player.IsAlive || !Waits(world, site) || !world.MainQuest.TryLeaveLife(site, PriceFor(player))) return false;
            var health = player.Vitals.Health;
            int most = health.Max - world.MainQuest.LifeGiven;
            player.ApplyVitals(player.Vitals.WithHealth(new VitalStat(Math.Min(health.Current, most), most)));
            DelveDwellers.TakeAway(world, DelveDwellers.At(site, DelveDwellers.WardenSlot));
            DelveSiteRules.OpenForGood(world, site);
            return true;
        }

        // ----- how it went, for everybody who has a right to know

        /// <summary>The last page, and no more than is so.</summary>
        public static string Closing(WorldState world, string delve)
        {
            var quest = world.MainQuest;
            string text = quest.KeptPact
                ? $"You lay your hand on the stone, and it takes what you give. Behind it something heavy lies down and does not get up again. The Warden of {delve} has its rest, and {quest.LifeGiven} of your health stay with it. The ember's name is yours."
                : $"The Warden of {delve} falls, and the old stones go quiet. The ember's name is yours, taken with your own hands.";
            return text + " " + (quest.KeptPact ? quest.Reason : quest.HeardWitness ? "You knew of another way, and you chose this one." : "You never learned what the last line of the copper said.");
        }

        /// <summary>The same for whoever stood beside the player.</summary>
        public static string ForTheParty(MainQuestState quest) => quest.KeptPact ? "you left a part of your own life in that stone so that nobody had to fight" : "we faced the Warden together, and it fell";

        /// <summary>What goes round in the town where it was told first, by the way it went.</summary>
        public const string NewsOfRest = "warden_rests", NewsOfDeath = "warden_fell";
        public static string NewsLine(string reason) => reason == NewsOfRest ? "The Warden of the old halls has lain down, they say, and somebody gave a part of their own life for that."
            : reason == NewsOfDeath ? "Somebody went down into the old halls and struck the Warden dead. Nobody hears anything from below now." : null;

        /// <summary>The player tells a reader how it ended. They keep it, and their town talks about it.</summary>
        public static string Tell(WorldState world, NpcSeedRecord reader)
        {
            var quest = world.MainQuest;
            MissingStory.Remember(world, Residents.BodyOf(reader.Id), ForTheReader(quest), shared: true);
            world.Events.Append(new WorldEvent(world.Time, WorldEventKind.ChronicleEvent, default, Residents.SiteOf(reader.Home), quest.KeptPact ? NewsOfRest : NewsOfDeath));
            return Answer(quest);
        }

        /// <summary>Whether this reader has been told already.</summary>
        public static bool Knows(WorldState world, NpcSeedRecord reader)
            => world.NpcMemory.TryGet(Residents.BodyOf(reader.Id), out var memory) && System.Linq.Enumerable.Any(memory.Events, known => known.SubjectId == ForTheReader(world.MainQuest));

        /// <summary>What a reader hears from the player afterwards, and keeps.</summary>
        public static string ForTheReader(MainQuestState quest) => quest.KeptPact ? "you gave a part of your own life so that the Warden could rest" : "you struck the Warden down";

        /// <summary>What a reader says to it.</summary>
        public static string Answer(MainQuestState quest) => quest.KeptPact
                ? "So it was true, what the line said. You look paler than when you left. Nobody here will forget what you gave."
            : quest.HeardWitness ? "You had the line, and still you took the blade. Well. It is quiet down there now, and that is what we wanted."
            : "Then it is over. There was a line on that copper that you never asked me about. It makes no difference now.";    }
}
