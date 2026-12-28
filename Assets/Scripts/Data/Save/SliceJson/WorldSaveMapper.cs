// Design note:
// WorldSaveMapper translates between pure world state and Unity-serializable DTOs.
// Inputs: WorldState or WorldSaveData snapshots.
// Outputs: round-trippable save objects with no UnityEngine in Domain/Simulation.
// Bible reference: PRD Sprint 1 FR-06, Sprint 2 FR-02 through FR-04.
using System;
using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
// Codex audit (seventh pass B-P1 #9): Data.SliceJson no longer references
// EmberCrpg.Simulation. RecipeWorkOrder / WorldFactory rehydration moved
// to EmberCrpg.Simulation.Process.WorldSaveRehydration. WorldState
// construction is the caller's responsibility (overload taking the seed
// world, below).
namespace EmberCrpg.Data.Save
{
    /// <summary>Pure mapping layer between aggregate world state and JSON DTOs.</summary>
    public static partial class WorldSaveMapper
    {
        private static PlayerProfileSaveData SaveProfile(PlayerCreationProfile profile)
        {
            if (profile == null) return null;
            return new PlayerProfileSaveData
            {
                classId = profile.ClassId, birthsignId = profile.BirthsignId,
                alignmentId = profile.AlignmentId, backgroundId = profile.BackgroundId,
                skillIds = profile.SkillIds.ToArray(), attributeRolls = profile.AttributeRolls.ToArray(),
                answers = profile.AnswerChoiceIds.ToArray(), worldSeed = profile.WorldSeed,
                portraitSeed = profile.PortraitSeed, portraitJson = profile.PortraitJson,
                portraitPngBase64 = Convert.ToBase64String(profile.PortraitPng)
            };
        }

        private static PlayerCreationProfile LoadProfile(PlayerProfileSaveData data)
        {
            // Unity may hydrate an empty nested object for a missing field in older saves.
            if (string.IsNullOrEmpty(data?.classId)) return null;
            byte[] png = null;
            if (!string.IsNullOrEmpty(data.portraitPngBase64))
            {
                try { png = Convert.FromBase64String(data.portraitPngBase64); }
                catch (FormatException) { /* An unreadable portrait must not cost the player their save. */ }
            }
            return new PlayerCreationProfile(data.classId, data.birthsignId, data.alignmentId, data.backgroundId,
                data.skillIds, data.attributeRolls, data.answers, data.worldSeed, data.portraitSeed, data.portraitJson, png);
        }

        // EMB-012: current on-disk save schema version. Bump on any incompatible shape change and add
        // a migration branch in ToWorld; WorldSaveData.schemaVersion records the version a save was
        // written with so old saves can be detected and migrated rather than silently misread.
        // v2 adds persisted action actor-targets and append-only ReportCrime/Pursue enum values.
        // Older builds must reject those saves instead of accepting v1 and normalizing the
        // unknown running action to Idle.
        // v3 adds the player profile, the short adventure and per-delve state. An older build would
        // drop those rows and refill looted chests, so it must refuse the save.
        // v4 adds a place outside every settlement and the journey underway. An older build would put the
        // party into the nearest town and take the road away from it.
        // v5 adds what was touched in the houses of a town, who was asked in, what lies about and whose it is. An older
        // build would fill emptied chests again and make stolen goods the player's own. It also keeps what each town is laid
        // out from; an older build would put other streets there.
        // v6 adds the ruins of the main story and the boats to those of older games. An older build would look for the delves
        // elsewhere, and find some that nobody can reach.
        // v7 adds what a piece of paid work is about and which goat is away from home. An older build would pay for nothing done.
        // The rows of older work told of errands that are no longer given, so they are left out; nothing else is lost.
        public const int CurrentSchemaVersion = 7;

        public static WorldSaveData ToData(WorldState world)
        {
            // Codex audit (third pass A-P3): null world used to NRE inside the
            // initializer; throw a typed exception so callers can detect and
            // recover (e.g. surface a "save corrupt" status) rather than
            // crashing the save path.
            if (world == null) throw new ArgumentNullException(nameof(world));
            var data = new WorldSaveData
            {
                schemaVersion = CurrentSchemaVersion,
                totalMinutes = (long)world.Time.TotalMinutes,
                roomSeed = (long)world.RoomSeed,
                currentRoomId = (long)world.CurrentRoomId,
                dungeonStartRoomId = (long)(world.Dungeon?.StartRoomId ?? 0),
                playerRoomId = (long)world.PlayerRoomId,
                talkerRoomId = (long)world.TalkerRoomId,
                merchantRoomId = (long)world.MerchantRoomId,
                guardRoomId = (long)world.GuardRoomId,
                enemyRoomId = (long)world.EnemyRoomId,
                pickupRoomId = (long)world.PickupRoomId,
dungeonRooms = DungeonSaveMapper.ToRoomData(world.Dungeon),
                dungeonDoors = DungeonSaveMapper.ToDoorData(world.Dungeon),
                dungeonSpawns = DungeonSaveMapper.ToSpawnData(world.Dungeon),
                dungeonRoomStates = DungeonSaveMapper.ToRoomStateData(world.DungeonRoomStates),
                dungeonDoorStates = DungeonSaveMapper.ToDoorStateData(world.DungeonDoorStates),
                player = ActorSaveMapper.ToData(world.Actors.FirstByRole(ActorRole.Player)),
                talker = ActorSaveMapper.ToData(world.Actors.FirstByRole(ActorRole.Talker)),
                merchant = ActorSaveMapper.ToData(world.Actors.FirstByRole(ActorRole.Merchant)),
                guard = ActorSaveMapper.ToData(world.Actors.FirstByRole(ActorRole.Guard)),
                enemy = ActorSaveMapper.ToData(world.Actors.FirstByRole(ActorRole.Enemy)),
                actors = ToActorStoreData(world.Actors),
                itemRecords = ToItemStoreData(world.Items),
                sites = ToSiteStoreData(world.Sites),
                factions = ToFactionStoreData(world.Factions),
                factionReputations = ToFactionReputationData(world.Factions),
                prices = ToPriceLedgerData(world.Prices),
                stockpiles = ToStockpileData(world.Stockpiles),
                tradeRoutes = ToTradeRouteData(world.TradeRoutes),
                caravans = ToCaravanData(world.Caravans),
                // SOUL-01: the production-economy process stores are now read from the world root
                // (not the JsonSliceSaveService side-stores). W34: recipeWorkOrders is now fed from
                // the pure-Domain WorkOrderLedger; the Presentation save bridge may still overwrite
                // the array from its legacy Simulation park list (rows with jobId 0 — dropped on load).
                recipeWorkOrders = ToRecipeWorkOrderData(world.WorkOrders),
                worksites = ToWorksiteData(world.Worksites),
                jobs = ToJobBoardData(world.Jobs),
                jobClaimsMade = world.Jobs?.ClaimsMade ?? 0,
                soils = ToSoilComponentData(world.Soils),
                plants = ToPlantComponentData(world.Plants),
                quests = ToQuestStoreData(world.Quests),
                worldQuestStates = ToWorldQuestStatesData(world.WorldQuestStates),
                worldContracts = ToWorldContractsData(world.WorldContracts),
                worldEvents = ToWorldEventLogData(world.Events),
                worldEventFirstRetainedSeq = world.Events?.FirstRetainedSeq ?? 0L,
                worldEventNextSequence = world.Events?.TotalAppended ?? 0L,
                toolCallTrace = ToToolCallTraceData(world.ToolCallTrace),
                llmProposalLog = ToLlmProposalLogData(world.LlmProposalLog),
                npcSeeds = ToNpcSeedData(world.NpcSeeds),
                worldProfile = ToWorldProfileData(world.WorldProfile),
inventory = ToInventoryData(world.PlayerInventory),
                playerEquipment = ToEquipmentData(world.PlayerEquipment),
                merchantInventory = ToInventoryData(world.MerchantInventory),
                playerLevel = world.PlayerLevel,
                playerXp = world.PlayerXp,
                playerClassName = world.PlayerClassName,
                playerProfile = SaveProfile(world.PlayerProfile),
                isShortAdventure = world.IsShortAdventure,
                playerReputation = world.PlayerReputation,
                playerBountyGold = world.PlayerBountyGold,
                companionIds = world.CompanionIds?.ConvertAll(a => a.Value).ToArray() ?? System.Array.Empty<ulong>(),
                alarms = ToAlarmData(world.Alarms),
                pursuitGuardIds = world.GuardPursuits?.ConvertAll(p => p.GuardId).ToArray() ?? System.Array.Empty<ulong>(),
                pursuitTargetIds = world.GuardPursuits?.ConvertAll(p => p.TargetId).ToArray() ?? System.Array.Empty<ulong>(),
                pursuitUntilMinutes = world.GuardPursuits?.ConvertAll(p => p.UntilMinutes).ToArray() ?? System.Array.Empty<long>(),
                huntHunterIds = world.HuntTargets?.ConvertAll(h => h.HunterId).ToArray() ?? System.Array.Empty<ulong>(),
                huntTargetIds = world.HuntTargets?.ConvertAll(h => h.TargetId).ToArray() ?? System.Array.Empty<ulong>(),
                huntUntilMinutes = world.HuntTargets?.ConvertAll(h => h.UntilMinutes).ToArray() ?? System.Array.Empty<long>(),
                // W32 EAT: reservation ledger rows in insertion order + the persisted id counter.
                reservationIds = world.Reservations?.Rows.ConvertAll(r => r.Id).ToArray() ?? System.Array.Empty<ulong>(),
                reservationSiteIds = world.Reservations?.Rows.ConvertAll(r => r.SiteId).ToArray() ?? System.Array.Empty<ulong>(),
                reservationItemTags = world.Reservations?.Rows.ConvertAll(r => r.ItemTag).ToArray() ?? System.Array.Empty<string>(),
                reservationActorIds = world.Reservations?.Rows.ConvertAll(r => r.ActorId).ToArray() ?? System.Array.Empty<ulong>(),
                reservationUntilMinutes = world.Reservations?.Rows.ConvertAll(r => r.UntilMinutes).ToArray() ?? System.Array.Empty<long>(),
                reservationNextId = world.Reservations?.NextId ?? 1UL,
                critterIds = world.Critters?.ConvertAll(c => c.Id).ToArray() ?? System.Array.Empty<ulong>(),
                critterSiteIds = world.Critters?.ConvertAll(c => c.SiteId.Value).ToArray() ?? System.Array.Empty<ulong>(),
                critterXs = world.Critters?.ConvertAll(c => c.Cell.X).ToArray() ?? System.Array.Empty<int>(),
                critterYs = world.Critters?.ConvertAll(c => c.Cell.Y).ToArray() ?? System.Array.Empty<int>(),
                critterKinds = world.Critters?.ConvertAll(c => c.Kind).ToArray() ?? System.Array.Empty<string>(),
                critterHomeXs = world.Critters?.ConvertAll(c => c.Home.X).ToArray(),
                critterHomeYs = world.Critters?.ConvertAll(c => c.Home.Y).ToArray(),
                critterFarXs = world.Critters?.ConvertAll(c => c.Far.X).ToArray(),
                critterFarYs = world.Critters?.ConvertAll(c => c.Far.Y).ToArray(),
                critterLed = world.Critters?.ConvertAll(c => c.Led).ToArray(),
                critterStrayedAt = world.Critters?.ConvertAll(c => c.StrayedAt).ToArray(),
                critterTrust = world.Critters?.ConvertAll(c => c.Trust).ToArray(),
                critterShyUntil = world.Critters?.ConvertAll(c => c.ShyUntil).ToArray(),
                critterRestsUntil = world.Critters?.ConvertAll(c => c.RestsUntil).ToArray(),
                rumorBornMinutes = world.Rumors?.ConvertAll(r => r.BornMinutes).ToArray() ?? System.Array.Empty<long>(),
                rumorSiteIds = world.Rumors?.ConvertAll(r => r.SiteId.Value).ToArray() ?? System.Array.Empty<ulong>(),
                rumorTexts = world.Rumors?.ConvertAll(r => r.Text).ToArray() ?? System.Array.Empty<string>(),
                rumorEventCursorSeq = world.RumorEventCursorSeq,
                unrestSiteIds = world.SiteUnrest?.ConvertAll(u => u.SiteId.Value).ToArray() ?? System.Array.Empty<ulong>(),
                unrestValues = world.SiteUnrest?.ConvertAll(u => u.Unrest).ToArray() ?? System.Array.Empty<int>(),
                unrestLastDecayDays = world.SiteUnrest?.ConvertAll(u => u.LastDecayDay).ToArray() ?? System.Array.Empty<long>(),
                unrestSweepCooldownUntilMinutes = world.SiteUnrest?.ConvertAll(u => u.SweepCooldownUntilMinutes).ToArray() ?? System.Array.Empty<long>(),
                mainQuestHeardWitness = world.MainQuest?.HeardWitness ?? false,
                mainQuestOfferedPact = world.MainQuest?.OfferedPact ?? false,
                mainQuestKeptPact = world.MainQuest?.KeptPact ?? false,
                mainQuestLifeGiven = world.MainQuest?.LifeGiven ?? 0,
                mainQuestReturnedHome = world.MainQuest?.ReturnedHome ?? false,
                mainQuestAct = world.MainQuest?.Act ?? 1,
                mainQuestRequiredInscriptions = world.MainQuest?.RequiredInscriptions ?? 3,
                mainQuestFinalDelveId = world.MainQuest?.FinalDelveId ?? 0UL,
                mainQuestClaimedDelveIds = (world.MainQuest?.ClaimedDelveIds ?? new List<ulong>()).ToArray(),
                mainQuestStory = (world.MainQuest?.Story ?? new List<EmberCrpg.Domain.Quest.StoryEntry>())
                    .Select(entry => new StoryEntrySaveData { minutes = entry.Minutes, text = entry.Text }).ToArray(),
                mainQuestWatchPassages = (world.MainQuest?.WatchPassages ?? new List<ulong>()).ToArray(),
                mainQuestReason = world.MainQuest?.Reason ?? string.Empty,
                mainQuestNightsOwed = world.MainQuest?.NightsOwed ?? 0,
                mainQuestNightsWalked = world.MainQuest?.NightsWalked ?? 0,
                mainQuestNightsPaid = world.MainQuest?.NightsPaid ?? 0,
                mainQuestWatchGold = world.MainQuest?.WatchGold ?? 0,
                mainQuestLastNight = (world.MainQuest?.LastNight ?? -1L) + 1L,
                mainQuestLanternId = world.MainQuest?.LanternId ?? 0UL,
                mainQuestRound = ToRoundData(world.MainQuest?.Round),
                mainQuestDelves = ToPlaceData(world.MainQuest?.Delves),
                mainQuestFerries = ToFerryData(world.MainQuest?.Ferries),
                inCamp = world.Camp.HasValue,
                campX = world.Camp?.X ?? 0,
                campY = world.Camp?.Y ?? 0,
                inOpenLand = world.OpenLand.HasValue,
                openLandX = world.OpenLand?.X ?? 0,
                openLandY = world.OpenLand?.Y ?? 0,
                journey = ToJourneyData(world.Journey),
                wayfarers = ToWayfarerData(world.Wayfarers),
                delveSites = (world.DelveSites ?? new List<DelveSiteState>()).Select(site => new DelveSiteSaveData
                {
                    settlementId = site.SettlementId,
                    swordTaken = site.SwordTaken,
                    keyTaken = site.KeyTaken,
                    doorOpen = site.DoorOpen,
                    trapSprung = site.TrapSprung,
                }).ToArray(),
                fixtures = ToFixtureData(world.Fixtures),
                housePermits = ToPermitData(world.HousePermits),
                looseItems = ToLooseItemData(world.LooseItems),
                shops = ToShopData(world.Shops),
                lastItemId = world.LastItemId,
                spokenAloud = world.SpokenAloud,
                litItemId = world.LitItemId,
                townFacts = ToTownFactsData(world.TownFacts),
                overlandRules = world.Overland?.Rules ?? world.OverlandRules,
                larders = ToLarderData(world.Larders),
                familyMoves = ToFamilyMoveData(world.FamilyMoves),
                lostLines = (world.LostLines ?? new List<LostLine>()).Select(row => new LostLineSaveData { wagon = row.Wagon, day = row.Day }).ToArray(),
                chronicle = ToPastData(world.Chronicle),
                openingHistory = world.OpeningHistory,
                playerKnownSpellIds = (world.PlayerKnownSpellIds ?? new List<string>()).ToArray(),
                playerKnownSpellIdsAuthored = world.PlayerKnownSpellIds != null, // B20
                playerGold = world.PlayerGold,
                merchantGold = world.MerchantGold,
                merchantStoreSeeded = world.MerchantStoreSeeded,
                pickups = world.Pickups.Select(ItemSaveMapper.ToData).ToArray(),
                topics = world.Topics.Select(topic => new TopicSaveData { id = topic.Id, label = topic.Label, answer = topic.Answer }).ToArray(),
                npcMemories = ToNpcMemoryData(world.NpcMemory),
                playerSpellCooldowns = SpellCooldownSaveMapper.ToData(world.PlayerSpellCooldowns),
                playerShieldBuffs = ShieldBuffSaveMapper.ToData(world.PlayerShieldBuffs),
                doorOpen = world.DoorOpen,
                guardDoorAccessGranted = world.GuardDoorAccessGranted,
                guardWarningCount = world.GuardWarningCount,
                encounterActive = world.EncounterActive,
                lastNarrative = world.LastNarrative,
            };
            // W32 EAT: the phase-trace ring rides as parallel arrays (nine columns + counter).
            ToActionLogData(world.ActionLog, data);
            return data;
        }

        // Before v3 only the last story line was kept, so an older adventure starts its journal with that line.
        private static List<EmberCrpg.Domain.Quest.StoryEntry> ToStory(WorldSaveData data)
        {
            if (data.mainQuestStory != null)
                return data.mainQuestStory.Where(row => row != null)
                    .Select(row => new EmberCrpg.Domain.Quest.StoryEntry { Minutes = row.minutes, Text = row.text }).ToList();
            var story = new List<EmberCrpg.Domain.Quest.StoryEntry>();
            if (data.isShortAdventure && !string.IsNullOrEmpty(data.lastNarrative))
                story.Add(new EmberCrpg.Domain.Quest.StoryEntry { Minutes = data.totalMinutes, Text = data.lastNarrative });
            return story;
        }

        // Before v3 one command handed out the inscription and the sword together, so a claimed delve
        // is a delve whose sword is gone. Nothing else about those visits was recorded.
        private static List<DelveSiteState> ToDelveSites(WorldSaveData data)
        {
            if (data.delveSites != null)
                return data.delveSites.Where(row => row != null).Select(row => new DelveSiteState(row.settlementId)
                {
                    SwordTaken = row.swordTaken,
                    KeyTaken = row.keyTaken,
                    DoorOpen = row.doorOpen,
                    TrapSprung = row.trapSprung,
                }).ToList();
            var sites = (data.mainQuestClaimedDelveIds ?? Array.Empty<ulong>())
                .Select(id => new DelveSiteState(id) { SwordTaken = true }).ToList();
            if (!data.mainQuestUnlockedDoor || data.mainQuestFinalDelveId == 0UL) return sites;
            var final = sites.Find(site => site.SettlementId == data.mainQuestFinalDelveId);
            if (final == null) sites.Add(final = new DelveSiteState(data.mainQuestFinalDelveId));
            final.KeyTaken = final.DoorOpen = true;
            return sites;
        }

        public static WorldState ToWorld(WorldSaveData data, WorldState seedWorld)
        {
            var world = seedWorld ?? throw new ArgumentNullException(nameof(seedWorld));

            // EMB-012: detect schema drift. A save written by a NEWER build (version above what this
            // build understands) cannot be safely mapped field-by-field, so refuse it explicitly
            // rather than silently loading a half-mapped world. Legacy saves (schemaVersion 0, written
            // before the field existed) are treated as the v1 baseline and load normally.
            if (data.schemaVersion > CurrentSchemaVersion)
                throw new NotSupportedException(
                    "Save schema v" + data.schemaVersion + " is newer than this build supports (v" +
                    CurrentSchemaVersion + "). Update the game to load this save.");

            world.Time = new EmberCrpg.Domain.Core.GameTime(data.totalMinutes);
            if (data.dungeonRooms != null && data.dungeonRooms.Length > 0)
                world.Dungeon = DungeonSaveMapper.ToLayout((int)data.roomSeed, (int)data.dungeonStartRoomId, data.dungeonRooms, data.dungeonDoors, data.dungeonSpawns);
            world.CurrentRoomId = (int)data.currentRoomId;
            world.PlayerRoomId = (int)data.playerRoomId;
            world.TalkerRoomId = (int)data.talkerRoomId;
            world.MerchantRoomId = (int)data.merchantRoomId;
            world.GuardRoomId = (int)data.guardRoomId;
            world.EnemyRoomId = (int)data.enemyRoomId;
            world.PickupRoomId = (int)data.pickupRoomId;
if (data.dungeonRoomStates != null && data.dungeonRoomStates.Length > 0)
                world.DungeonRoomStates = DungeonSaveMapper.ToRoomStates(data.dungeonRoomStates);
            if (data.dungeonDoorStates != null && data.dungeonDoorStates.Length > 0)
                world.DungeonDoorStates = DungeonSaveMapper.ToDoorStates(data.dungeonDoorStates);
            if (data.actors != null)
            {
                world.Actors = ToActorStore(data.actors);
            }
            else
            {
                world.ReplaceActorView(ActorRole.Player, ActorSaveMapper.ToActor(data.player));
                world.ReplaceActorView(ActorRole.Talker, ActorSaveMapper.ToActor(data.talker));
                world.ReplaceActorView(ActorRole.Merchant, ActorSaveMapper.ToActor(data.merchant));
                world.ReplaceActorView(ActorRole.Guard, ActorSaveMapper.ToActor(data.guard));
                world.ReplaceActorView(ActorRole.Enemy, ActorSaveMapper.ToActor(data.enemy));
            }
world.Items = ToItemStore(data.itemRecords);
            world.Sites = ToSiteStore(data.sites);
            world.Factions = ToFactionStore(data.factions);
            ApplyFactionReputations(world.Factions, data.factionReputations);
            world.Prices = ToPriceLedger(data.prices);
            world.Stockpiles = ToStockpiles(data.stockpiles);
            world.TradeRoutes = ToTradeRoutes(data.tradeRoutes);
            world.Caravans = ToCaravans(data.caravans);
            // SOUL-01: rehydrate the production-economy process stores onto the world root.
            world.Worksites = ToWorksiteStore(data.worksites);
            world.Jobs = ToJobBoard(data.jobs);
            world.Jobs.ClaimsMade = data.jobClaimsMade;
            // W34: work orders land on the world root too (jobId == 0 legacy rows are dropped —
            // they were never world-restored before either). Indexes rebuilt inside the mapper.
            world.WorkOrders = ToWorkOrderLedger(data.recipeWorkOrders);
            world.Soils = ToSoilComponentStore(data.soils);
            world.Plants = ToPlantComponentStore(data.plants);
            world.Quests = ToQuestStore(data.quests);
            world.WorldQuestStates = ToWorldQuestStates(data.worldQuestStates);
            world.WorldContracts = ToWorldContracts(data.worldContracts);
            world.Events = ToWorldEventLog(
                data.worldEvents,
                data.worldEventFirstRetainedSeq,
                data.worldEventNextSequence);
            world.ToolCallTrace = ToToolCallTrace(data.toolCallTrace);
            world.LlmProposalLog = ToLlmProposalLog(data.llmProposalLog);
            world.NpcSeeds = ToNpcSeeds(data.npcSeeds);
            world.WorldProfile = ToWorldProfile(data.worldProfile);
            // Digest-roundtrip finding: a seed world without inventories NREd here — same saver/loader
            // asymmetry as ToInventoryData; the save data's own capacity wins anyway when present.
            world.PlayerInventory = ToInventoryState(data.inventory, world.PlayerInventory?.Capacity ?? 0);
            world.PlayerEquipment = ToEquipmentState(data.playerEquipment);
            world.MerchantInventory = ToInventoryState(data.merchantInventory, world.MerchantInventory?.Capacity ?? 0);
            world.PlayerLevel = data.playerLevel > 0 ? data.playerLevel : Math.Max(1, world.PlayerLevel);
            world.PlayerXp = data.playerXp;
            world.PlayerClassName = data.playerClassName ?? world.PlayerClassName; // pre-class saves keep whatever they had
            world.PlayerProfile = LoadProfile(data.playerProfile);
            world.IsShortAdventure = data.isShortAdventure;
            world.PlayerReputation = data.playerReputation;
            world.PlayerBountyGold = data.playerBountyGold;
            world.Alarms = ToAlarms(data.alarms);
            world.GuardPursuits = new System.Collections.Generic.List<PursuitRecord>();
            if (data.pursuitGuardIds != null && data.pursuitTargetIds != null && data.pursuitUntilMinutes != null)
                for (int i = 0; i < data.pursuitGuardIds.Length
                     && i < data.pursuitTargetIds.Length && i < data.pursuitUntilMinutes.Length; i++)
                    world.GuardPursuits.Add(new PursuitRecord
                    {
                        GuardId = data.pursuitGuardIds[i],
                        TargetId = data.pursuitTargetIds[i],
                        UntilMinutes = data.pursuitUntilMinutes[i],
                    });
            // PRD-03: preserve the enemy-side pursuit relationship too. Missing arrays are the
            // append-compatible old-save shape and intentionally replace any seed rows with empty.
            world.HuntTargets = new System.Collections.Generic.List<HuntTargetRecord>();
            if (data.huntHunterIds != null && data.huntTargetIds != null && data.huntUntilMinutes != null)
                for (int i = 0; i < data.huntHunterIds.Length
                     && i < data.huntTargetIds.Length && i < data.huntUntilMinutes.Length; i++)
                    world.HuntTargets.Add(new HuntTargetRecord
                    {
                        HunterId = data.huntHunterIds[i],
                        TargetId = data.huntTargetIds[i],
                        UntilMinutes = data.huntUntilMinutes[i],
                    });
            // W32 EAT: rebuild the reservation ledger; pre-W32 saves (null arrays, counter 0) load
            // as an empty ledger with NextId 1. Indexes are derived, so rebuild closes the load.
            world.Reservations = new ReservationLedger();
            if (data.reservationIds != null && data.reservationSiteIds != null && data.reservationItemTags != null
                && data.reservationActorIds != null && data.reservationUntilMinutes != null)
                for (int i = 0; i < data.reservationIds.Length && i < data.reservationSiteIds.Length
                     && i < data.reservationItemTags.Length && i < data.reservationActorIds.Length
                     && i < data.reservationUntilMinutes.Length; i++)
                    world.Reservations.Rows.Add(new ReservationRecord
                    {
                        Id = data.reservationIds[i],
                        SiteId = data.reservationSiteIds[i],
                        ItemTag = data.reservationItemTags[i],
                        ActorId = data.reservationActorIds[i],
                        UntilMinutes = data.reservationUntilMinutes[i],
                    });
            world.Reservations.NextId = data.reservationNextId != 0UL ? data.reservationNextId : 1UL;
            world.Reservations.RebuildIndexes();
            // W32 EAT: restore the phase-trace ring (pre-W32 saves load an empty ring).
            world.ActionLog = ToActionLogRing(data);
            world.Critters = new System.Collections.Generic.List<AmbientCritter>();
            if (data.critterIds != null && data.critterKinds != null)
                for (int i = 0; i < data.critterIds.Length && i < data.critterKinds.Length; i++)
                    world.Critters.Add(new AmbientCritter
                    {
                        Id = data.critterIds[i],
                        SiteId = new SiteId(data.critterSiteIds[i]),
                        Cell = new GridPosition(data.critterXs[i], data.critterYs[i]),
                        Kind = data.critterKinds[i],
                        Home = data.critterHomeXs != null && data.critterHomeYs != null && i < data.critterHomeXs.Length && i < data.critterHomeYs.Length ? new GridPosition(data.critterHomeXs[i], data.critterHomeYs[i]) : default,
                        Far = data.critterFarXs != null && data.critterFarYs != null && i < data.critterFarXs.Length && i < data.critterFarYs.Length ? new GridPosition(data.critterFarXs[i], data.critterFarYs[i]) : default,
                        Led = data.critterLed != null && i < data.critterLed.Length && data.critterLed[i],
                        StrayedAt = data.critterStrayedAt != null && i < data.critterStrayedAt.Length ? data.critterStrayedAt[i] : 0L,
                        Trust = data.critterTrust != null && i < data.critterTrust.Length ? data.critterTrust[i] : 0,
                        ShyUntil = data.critterShyUntil != null && i < data.critterShyUntil.Length ? data.critterShyUntil[i] : 0L,
                        RestsUntil = data.critterRestsUntil != null && i < data.critterRestsUntil.Length ? data.critterRestsUntil[i] : 0L,
                    });
            world.Rumors = new System.Collections.Generic.List<RumorEntry>();
            if (data.rumorTexts != null)
                for (int i = 0; i < data.rumorTexts.Length; i++)
                    world.Rumors.Add(new RumorEntry
                    {
                        BornMinutes = data.rumorBornMinutes != null && i < data.rumorBornMinutes.Length ? data.rumorBornMinutes[i] : 0L,
                        SiteId = new SiteId(data.rumorSiteIds != null && i < data.rumorSiteIds.Length ? data.rumorSiteIds[i] : 0UL),
                        Text = data.rumorTexts[i],
                    });
            world.RumorEventCursorSeq = data.rumorEventCursorSeq;
            world.SiteUnrest = new System.Collections.Generic.List<SiteUnrestRecord>();
            if (data.unrestSiteIds != null && data.unrestValues != null)
                for (int i = 0; i < data.unrestSiteIds.Length && i < data.unrestValues.Length; i++)
                    world.SiteUnrest.Add(new SiteUnrestRecord
                    {
                        SiteId = new SiteId(data.unrestSiteIds[i]),
                        Unrest = data.unrestValues[i],
                        LastDecayDay = data.unrestLastDecayDays != null && i < data.unrestLastDecayDays.Length
                            ? data.unrestLastDecayDays[i] : 0L,
                        SweepCooldownUntilMinutes = data.unrestSweepCooldownUntilMinutes != null
                            && i < data.unrestSweepCooldownUntilMinutes.Length
                            ? data.unrestSweepCooldownUntilMinutes[i] : 0L,
                    });
            world.CompanionIds = new System.Collections.Generic.List<EmberCrpg.Domain.Core.ActorId>();
            if (data.companionIds != null) // V3: the party survives save/load
                for (int i = 0; i < data.companionIds.Length; i++)
                    world.CompanionIds.Add(new EmberCrpg.Domain.Core.ActorId(data.companionIds[i]));
            // F31: the main-quest spine — act 0 in old saves means "never configured": keep defaults.
            world.MainQuest = new EmberCrpg.Domain.Quest.MainQuestState
            {
                HeardWitness = data.mainQuestHeardWitness,
                OfferedPact = data.mainQuestOfferedPact,
                KeptPact = data.mainQuestKeptPact,
                LifeGiven = data.mainQuestLifeGiven,
                ReturnedHome = data.mainQuestReturnedHome,
                Act = data.mainQuestAct > 0 ? data.mainQuestAct : 1,
                RequiredInscriptions = data.mainQuestRequiredInscriptions > 0 ? data.mainQuestRequiredInscriptions : 3,
                FinalDelveId = data.mainQuestFinalDelveId,
                ClaimedDelveIds = data.mainQuestClaimedDelveIds != null
                    ? new List<ulong>(data.mainQuestClaimedDelveIds)
                    : new List<ulong>(),
                Story = ToStory(data),
                WatchPassages = new List<ulong>(data.mainQuestWatchPassages ?? Array.Empty<ulong>()),
                Reason = data.mainQuestReason ?? string.Empty,
                NightsOwed = Math.Max(0, data.mainQuestNightsOwed),
                NightsWalked = Math.Max(0, data.mainQuestNightsWalked),
                NightsPaid = Math.Max(0, data.mainQuestNightsPaid),
                WatchGold = Math.Max(0, data.mainQuestWatchGold),
                LastNight = data.mainQuestLastNight - 1L,
                LanternId = data.mainQuestLanternId,
                Round = data.mainQuestNightsOwed > 0 ? ToRound(data.mainQuestRound) : null,
                Delves = ToDelves(data.mainQuestDelves),
                Ferries = ToFerries(data.mainQuestFerries),
            };
            world.DelveSites = ToDelveSites(data);
            world.Fixtures = ToFixtures(data.fixtures);
            world.HousePermits = ToPermits(data.housePermits);
            world.LooseItems = ToLooseItems(data.looseItems);
            world.Shops = ToShops(data.shops);
            world.TownFacts = ToTownFacts(data.townFacts);
            world.OverlandRules = data.overlandRules;
            world.Larders = ToLarders(data.larders);
            world.FamilyMoves = ToFamilyMoves(data.familyMoves);
            world.LostLines = (data.lostLines ?? Array.Empty<LostLineSaveData>()).Where(row => row != null && row.wagon != 0UL).Select(row => new LostLine { Wagon = row.wagon, Day = row.day }).ToList();
            world.Chronicle = ToPast(data.chronicle);
            world.OpeningHistory = data.openingHistory ?? System.Array.Empty<string>();
            world.Camp = data.inCamp ? new GridPosition(data.campX, data.campY) : (GridPosition?)null;
            world.OpenLand = data.inOpenLand ? new GridPosition(data.openLandX, data.openLandY) : (GridPosition?)null;
            world.Journey = ToJourney(data.journey);
            world.Wayfarers = ToWayfarers(data.wayfarers);
            // B20 W36-tail: honor the author bit - "empty explicitly" survives, "missing" falls back.
            world.PlayerKnownSpellIds = data.playerKnownSpellIdsAuthored
                ? new List<string>(data.playerKnownSpellIds ?? System.Array.Empty<string>())
                : world.PlayerKnownSpellIds ?? new List<string>();
            world.PlayerGold = data.playerGold;
            world.MerchantGold = data.merchantGold;
            world.MerchantStoreSeeded = data.merchantStoreSeeded;
            world.Pickups = (data.pickups ?? Array.Empty<PickupSaveData>()).Select(ItemSaveMapper.ToPickup).ToList();
            world.Topics = (data.topics ?? Array.Empty<TopicSaveData>()).Select(topic => new AskAboutTopic(topic.id, topic.label, topic.answer)).ToList();
            world.NpcMemory = ToNpcMemoryStore(data.npcMemories);
            world.PlayerSpellCooldowns = SpellCooldownSaveMapper.ToState(data.playerSpellCooldowns);
            world.PlayerShieldBuffs = ShieldBuffSaveMapper.ToState(data.playerShieldBuffs);
            world.DoorOpen = data.doorOpen;
            world.GuardDoorAccessGranted = data.guardDoorAccessGranted;
            world.GuardWarningCount = data.guardWarningCount;
            world.EncounterActive = data.encounterActive;
            world.LastNarrative = data.lastNarrative;
            world.LastItemId = data.lastItemId;
            world.SpokenAloud = data.spokenAloud;
            world.LitItemId = data.litItemId;
            ItemNumbers.Settle(world);
            return world;
        }
    }
}
