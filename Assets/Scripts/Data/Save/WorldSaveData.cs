using System;

// Design note:
// WorldSaveData is the Unity-serializable DTO tree for slice JSON persistence.
// Inputs: pure world-state values copied by the mapper.
// Outputs: JsonUtility-friendly fields with no behavior.
// Bible reference: MASTER_MECHANICS_BIBLE.md §48, PRD Sprint 1 FR-06, Sprint 2 FR-02 through FR-04.
//
// Codex audit (sixth pass D-P3 #D3): the playerRoomId/talkerRoomId/merchantRoomId/
// guardRoomId/enemyRoomId fields below mirror the deprecated WorldState
// named role views. They are kept for backward-compatible save migration —
// WorldSaveMapper writes BOTH the legacy named ids AND the new actors[]
// list so a player on an old save can load. New code that adds save data
// should write into actors[] / world stores only; do not expand the legacy
// named-id surface. Removal lines up with the WorldState role-view
// removal after the Phase 13 cleanup sprint.
namespace EmberCrpg.Data.Save
{
    [Serializable]
    public sealed class PlayerProfileSaveData
    {
        public string classId, birthsignId, alignmentId, backgroundId;
        public string[] skillIds, attributeRolls, answers;
        public uint worldSeed, portraitSeed;
        public string portraitJson, portraitPngBase64;
    }

    [Serializable]
    public sealed partial class WorldSaveData
    {
        // EMB-012: explicit save schema version. Bump WorldSaveMapper.CurrentSchemaVersion when the
        // on-disk shape changes incompatibly and add a migration branch in ToWorld. Legacy saves
        // written before this field existed deserialize it to 0, which ToWorld treats as the v1 baseline.
        public int schemaVersion;
        public long totalMinutes;
        public long roomSeed;
        public long currentRoomId;
        public long dungeonStartRoomId;
        public long playerRoomId;
        public long talkerRoomId;
        public long merchantRoomId;
        public long guardRoomId;
        public long enemyRoomId;
        public long pickupRoomId;
public DungeonRoomSaveData[] dungeonRooms;
        public DungeonDoorSaveData[] dungeonDoors;
        public DungeonSpawnSaveData[] dungeonSpawns;
        public DungeonRoomStateSaveData[] dungeonRoomStates;
        public DungeonDoorStateSaveData[] dungeonDoorStates;
        public ActorSaveData player;
        public ActorSaveData talker;
        public ActorSaveData merchant;
        public ActorSaveData guard;
        public ActorSaveData enemy;
        public ActorSaveData[] actors;
        public ItemRecordSaveData[] itemRecords;
        public SiteRecordSaveData[] sites;
        public FactionRecordSaveData[] factions;
        public FactionReputationSaveData[] factionReputations;
        public PriceLedgerSaveData[] prices;
        public StockpileSaveData[] stockpiles;
        public TradeRouteSaveData[] tradeRoutes;
        public CaravanSaveData[] caravans;
        public WorldEventSaveData[] worldEvents;
        // PRD-07: retained window bounds for the bounded event log. Old saves deserialize both
        // fields to 0; the mapper then rebuilds a safe monotone range from the retained rows.
        public long worldEventFirstRetainedSeq;
        public long worldEventNextSequence;
        public ToolCallTraceSaveData[] toolCallTrace;
        public LlmProposalLogSaveData[] llmProposalLog;
        public NpcSeedSaveData[] npcSeeds;
        public WorldProfileSaveData worldProfile;
        public WorksiteSaveData[] worksites;
        public RecipeWorkOrderSaveData[] recipeWorkOrders;
        public JobRequestSaveData[] jobs;
        public int jobClaimsMade;
        public SoilComponentSaveData[] soils;
        public PlantComponentSaveData[] plants;
        public InventorySaveData inventory;
        public EquipmentSaveData playerEquipment;
        public InventorySaveData merchantInventory;
        public int playerLevel;
        public int playerXp;
        public string playerClassName;
        public PlayerProfileSaveData playerProfile;
        public bool isShortAdventure;
        public int playerReputation; // F23
        public int playerBountyGold; // F23
        public ulong[] companionIds; // V3 YOLDAŞ: the party survives save/load
        // P0 pursuit: parallel arrays - an active chase survives save/load.
        public ulong[] pursuitGuardIds;
        public ulong[] pursuitTargetIds;
        public long[] pursuitUntilMinutes;
        // PRD-03 / W36: enemy hunt ledger. Append-only parallel triple; null in old saves
        // means an empty ledger, matching the existing GuardPursuits compatibility rule.
        public ulong[] huntHunterIds;
        public ulong[] huntTargetIds;
        public long[] huntUntilMinutes;
        // W32 EAT: reservation ledger as parallel arrays (null on pre-W32 saves -> empty ledger).
        public ulong[] reservationIds;
        public ulong[] reservationSiteIds;
        public string[] reservationItemTags;
        public ulong[] reservationActorIds;
        public long[] reservationUntilMinutes;
        // The counter must persist: without it a load reassigns ids from 1 and collides (determinism break).
        public ulong reservationNextId;
        // W32 EAT: bounded action phase-trace ring, oldest-to-newest (null on pre-W32 saves ->
        // empty ring). Save-mapped so load-continue equals an uninterrupted run.
        public long[] actionLogTickMinutes;
        public ulong[] actionLogActorIds;
        public int[] actionLogIntents;
        public int[] actionLogFromActions;
        public int[] actionLogFromPhases;
        public int[] actionLogToActions;
        public int[] actionLogToPhases;
        public ulong[] actionLogTargetIds;
        public int[] actionLogReasons;
        public long actionLogTotalPushed; // monotone: keeps "nth transition" identity across wraps
        // P1 ambient life: parallel arrays.
        public ulong[] critterIds;
        public ulong[] critterSiteIds;
        public int[] critterXs;
        public int[] critterYs;
        public string[] critterKinds;
        public int[] critterHomeXs, critterHomeYs, critterTrust; // v5: absent in older saves, whose animals knew nobody
        public int[] critterFarXs, critterFarYs;
        public bool[] critterLed;
        public long[] critterStrayedAt; // v7: without them no goat of an older game has anywhere to stray to
        public long[] critterShyUntil, critterRestsUntil;
        // P1 RumorMill.
        public long[] rumorBornMinutes;
        public ulong[] rumorSiteIds;
        public string[] rumorTexts;
        // B21: seq-based (long) — a pre-fix save's int rumorEventCursor field is dropped by
        // Newtonsoft (missing field on load → 0); the new value is written by the seq mapper.
        // If migrating a hot save, note the pre-fix int cursor is not carried forward.
        public long rumorEventCursorSeq;
        // P2 unrest ledger.
        public ulong[] unrestSiteIds;
        public int[] unrestValues;
        public long[] unrestLastDecayDays;
        public long[] unrestSweepCooldownUntilMinutes;
        // F31: the three-act main-quest spine.
        public bool mainQuestHeardWitness;
        public bool mainQuestOfferedPact;
        public AlarmSaveData[] alarms;
        public bool mainQuestKeptPact;
        public int mainQuestLifeGiven;
        public bool mainQuestReturnedHome;
        public bool mainQuestUnlockedDoor; // read-only since v3: delveSites carries the door
        public int mainQuestAct;
        public int mainQuestRequiredInscriptions;
        public ulong mainQuestFinalDelveId;
        public ulong[] mainQuestClaimedDelveIds;
        public StoryEntrySaveData[] mainQuestStory; // v3
        public ulong[] mainQuestWatchPassages; // v3: replaces the world-wide guardDoorAccessGranted
        public string mainQuestReason; // absent in older saves: told anew when somebody is asked
        public int mainQuestNightsOwed;
        // v6: the night watch. The last evening is kept plus one, so that 0 in an older save means none.
        public int mainQuestNightsWalked, mainQuestNightsPaid, mainQuestWatchGold;
        public long mainQuestLastNight;
        public ulong mainQuestLanternId;
        public WatchRoundSaveData mainQuestRound;
        // v6: the ruins of the world, and the boats to those of an older one. Absent in older saves, whose delves follow from
        // the seed alone.
        public PlaceSaveData[] mainQuestDelves;
        public FerrySaveData[] mainQuestFerries;
        // v3: used chests, keys, seals and plates per delve. Null in older saves, see WorldSaveMapper.
        public DelveSiteSaveData[] delveSites;
        // v4: where the party stands between two places, and the journey underway. Absent in older saves, whose player
        // always stood in a settlement.
        public bool inOpenLand;
        public int openLandX, openLandY;
        public bool inCamp;
        public int campX, campY;
        public JourneySaveData journey;
        public WayfarerSaveData[] wayfarers;
        // v5: see WorldSaveData.Fixtures. Null in older saves, in whose towns nothing had been touched.
        public FixtureSaveData[] fixtures;
        public HousePermitSaveData[] housePermits;
        public LooseItemSaveData[] looseItems;
        public ShopSaveData[] shops;
        public ulong lastItemId; // v6: 0 in older saves, see ItemNumbers
        public long spokenAloud;
        public ulong litItemId; // v6: the lantern that burns
        // v5 too: a save without them is of a world whose towns are laid out by their kind alone.
        public TownFactsSaveData[] townFacts;
        public int overlandRules; // v6: 0 in older saves
        public LarderSaveData[] larders; // v6: counted from the day an older game is opened
        public FamilyMoveSaveData[] familyMoves;
        public LostLineSaveData[] lostLines;
        /// <summary>What happened before the game began, a line for each: thousands of them, so not an object each.</summary>
        public string[] chronicle, openingHistory;
        public string[] playerKnownSpellIds;
        /// <summary>B20 W36-tail: presence flag. Old saves land as false → mapper falls back to the
        /// world's own list; new saves stamp true so an EXPLICITLY empty list survives roundtrip.</summary>
        public bool playerKnownSpellIdsAuthored;
        public int playerGold;
        public int merchantGold;
        public bool merchantStoreSeeded;
        public PickupSaveData[] pickups;
        public TopicSaveData[] topics;
        public NpcMemorySaveData[] npcMemories;
        public SpellCooldownSaveData playerSpellCooldowns;
        public ShieldBuffSaveData playerShieldBuffs;
        public bool doorOpen;
        public bool guardDoorAccessGranted;
        public int guardWarningCount;
        public bool encounterActive;
        public string lastNarrative;
    }

    [Serializable]
    public sealed class StoryEntrySaveData
    {
        public long minutes;
        public string text;
    }

    /// <summary>See Wayfarer. The body itself is saved with the actors.</summary>
    [Serializable]
    public sealed class WayfarerSaveData
    {
        public ulong who, town, wagon;
        public int cartX, cartY;
        public long leavesAt, homeAt;
        public bool flees;
    }

    [Serializable]
    public sealed class JourneySaveData
    {
        public int rules, startX, startY, leg, minutes, status, paidLeg, spent;
        public ulong from, to;
        public double startEast, startNorth, watched;
        public int[] legX, legY, legKind, legWait, legMinutes, legFare; // one row for each tile, in order
        public string[] events;
        public string waiting, coming;
        public int comingAt, delay;
        // v5: whom an event is about, since when the party stands, for how many the passage is paid and when that ship leaves.
        public ulong comingWho, waitingWho;
        public long haltedAt, sailsAt;
        public int travellers;
    }

    /// <summary>A place that is not in the world's own list of settlements: one of the ruins of the main story.</summary>
    [Serializable]
    public sealed class PlaceSaveData
    {
        public ulong id;
        public int x, y;
        public string name;
    }

    [Serializable]
    public sealed class FerrySaveData
    {
        public int fromX, fromY, toX, toY;
    }

    [Serializable]
    public sealed class DelveSiteSaveData
    {
        public ulong settlementId;
        public bool swordTaken, keyTaken, doorOpen, trapSprung;
    }

    [Serializable]
    public sealed class NpcSeedSaveData
    {
        public long id;
        public long home;
        public long faction;
        public string name;
        public int birthYear;
        public int role;
        public string portraitAssetPath;
    }

    [Serializable]
    public sealed class WorldProfileSaveData
    {
        public int style;
        public int genre;
        public long seed;
        public int targetPopulation;
public int regionCount;
        public int factionCount;
        public int historyYears;
        public string moodKeyword;
        public string playerCallingKeyword;
        public string startLocationKeyword;
    }
}
