using EmberCrpg.Domain.Worldgen;

namespace EmberCrpg.Domain.Quest
{
    /// <summary>What somebody pays for. The numbers are written into saves.</summary>
    public enum WorldQuestTemplate
    {
        /// <summary>A named outlaw or beast is felled by the party.</summary>
        Kill = 1,
        /// <summary>Grain for the store of the town, which is short of it.</summary>
        Stores = 2,
        /// <summary>The giver is hurt and gets well with the help of the party.</summary>
        Care = 3,
        /// <summary>An animal that did not come home is led back.</summary>
        Stray = 4,
    }

    /// <summary>Work ends once, in one of three ways.</summary>
    public enum WorkState { Open = 0, Done = 1, Late = 2, CalledOff = 3 }

    /// <summary>
    /// One piece of paid work as it was agreed. Whoever gives it is the one it is for, who hears that it is done and who pays:
    /// the same person in the talk, in the journal and at the till. The price is settled with the agreement and laid aside.
    /// </summary>
    public sealed class WorldQuestRecord
    {
        public QuestId Id;
        public WorldQuestTemplate Template;
        public string Title = string.Empty;
        public NpcId GiverNpcId;
        public string GiverName = string.Empty;
        /// <summary>Where the giver lives and has their till.</summary>
        public SettlementId GiverSettlementId;

        /// <summary>Where the work is, and whom or what it is about: a person, so many measures of grain, or an animal by its number.</summary>
        public SettlementId TargetSettlementId;
        public string TargetSettlementName = string.Empty;
        public NpcId TargetNpcId;
        public string TargetNpcName = string.Empty;
        public int Quantity;
        public ulong AnimalId;
        /// <summary>What the giver could say of the place, for work whose target nobody can point at.</summary>
        public string Hint = string.Empty;

        /// <summary>What the price is made of: goods and fares in gold, days on the road there and back, and how dangerous it is, 0 to 3.</summary>
        public int Goods, Fares, Days, Danger;
        public int RewardGold;
        /// <summary>The last day of the world on which it counts.</summary>
        public int DeadlineDay;

        public WorkState State;
        /// <summary>The party did it itself, after it was agreed. That somebody is dead or gone proves nothing.</summary>
        public bool Proven;
        /// <summary>The party has done a part of it, and the rest may come by itself.</summary>
        public bool Begun;
        /// <summary>Why it was too late or called off, in words for the player.</summary>
        public string Ended = string.Empty;
        /// <summary>The player has been told how it ended.</summary>
        public bool Told;
    }
}
