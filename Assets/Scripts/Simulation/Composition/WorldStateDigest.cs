// Why this file is intentionally long: the digest must hand-encode every mutable world-tick store in one canonical order so replay drift is reviewable.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Magic;
using EmberCrpg.Domain.Memory;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;

namespace EmberCrpg.Simulation.Composition
{
    public static class WorldStateDigest
    {
        private static readonly IFormatProvider Invariant = CultureInfo.InvariantCulture;

        public static string Compute(WorldState world)
        {
            if (world == null)
                throw new ArgumentNullException(nameof(world));

            var canonical = BuildCanonical(world);
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(canonical));
                var hex = new StringBuilder(bytes.Length * 2);
                for (var i = 0; i < bytes.Length; i++)
                    hex.Append(bytes[i].ToString("x2", CultureInfo.InvariantCulture));

                return hex.ToString();
            }
        }

        private static string BuildCanonical(WorldState world)
        {
            var sb = new StringBuilder(4096);
            AppendSectionHeader(sb, "WSDIGEST_v1");

            AppendTime(sb, world);
            AppendActors(sb, world.Actors);
            AppendNpcMemory(sb, world.NpcMemory);
            AppendCompanions(sb, world.CompanionIds);
            AppendWayfarers(sb, world.Wayfarers);
            AppendPursuitLedgers(sb, world.GuardPursuits, world.HuntTargets);
            if (world.Alarms.Count > 0) AppendAlarms(sb, world.Alarms); // Preserve existing world fingerprints when no alarm is active.
            AppendLivingCascadeState(sb, world);
            AppendPlants(sb, world.Plants);
            AppendSoils(sb, world.Soils);
            AppendJobs(sb, world.Jobs);
            AppendPrices(sb, world.Prices);
            AppendStockpiles(sb, world.Stockpiles);
            AppendCaravans(sb, world.Caravans);
            AppendSpellCooldowns(sb, world.PlayerSpellCooldowns);
            AppendShieldBuffs(sb, world.PlayerShieldBuffs);
            AppendReservations(sb, world.Reservations);
            AppendWorkOrders(sb, world.WorkOrders);
            AppendEvents(sb, world.Events);
            AppendWorldQuests(sb, world);

            return sb.ToString();
        }

        private static void AppendTime(StringBuilder sb, WorldState world)
        {
            AppendSectionHeader(sb, "TIME");
            sb.Append("t|");
            AppendLongField(sb, world.Time.TotalMinutes);
            sb.Append('\n');
        }

        private static void AppendActors(StringBuilder sb, ActorStore actors)
        {
            AppendSectionHeader(sb, "ACTORS");
            var rows = new List<ActorRecord>();
            if (actors != null)
            {
                foreach (var actor in actors.Records)
                {
                    if (actor != null)
                        rows.Add(actor);
                }
            }

            rows.Sort((left, right) => left.Id.Value.CompareTo(right.Id.Value));
            AppendCount(sb, rows.Count);

            for (var i = 0; i < rows.Count; i++)
            {
                var actor = rows[i];
                sb.Append("a|");
                AppendUlongField(sb, actor.Id.Value);
                sb.Append('|');
                AppendIntField(sb, actor.Position.X);
                sb.Append('|');
                AppendIntField(sb, actor.Position.Y);
                if (actor.Position.Floor != 0) sb.Append("up"); // as every world without stairs has always been written
                sb.Append('|');
                AppendBoolField(sb, actor.ScheduleState.IsIdle);
                sb.Append('|');
                AppendUlongField(sb, actor.ScheduleState.CurrentJobId.Value);
                sb.Append('|');
                AppendIntField(sb, actor.Needs.Hunger.Value);
                sb.Append('|');
                AppendIntField(sb, actor.Needs.Fatigue.Value);
                sb.Append('|');
                AppendIntField(sb, actor.Needs.Thirst.Value);
                // W32: mind fields — without them two worlds in different actions share a digest
                // and replay/chunking-invariance stay blind to mind divergence.
                sb.Append('|');
                AppendIntField(sb, (int)actor.ActionState.CurrentIntent);
                sb.Append('|');
                AppendIntField(sb, (int)actor.ActionState.CurrentAction);
                sb.Append('|');
                AppendIntField(sb, (int)actor.ActionState.Phase);
                sb.Append('|');
                AppendUlongField(sb, actor.ActionState.TargetItemId.Value);
                sb.Append('|');
                AppendUlongField(sb, actor.ActionState.TargetSiteId.Value);
                sb.Append('|');
                AppendUlongField(sb, actor.ActionState.TargetActorId.Value);
                sb.Append('|');
                AppendUlongField(sb, actor.ActionState.ReservationId.Value);
                sb.Append('|');
                AppendIntField(sb, actor.ActionState.ProgressTicks);
                sb.Append('|');
                AppendLongField(sb, actor.ActionState.StartedAtMinutes);
                // W33: hands — without this, a world carrying harvest and a world with empty
                // hands share a digest and the chunking referee is blind to the divergence.
                sb.Append('|');
                AppendIntField(sb, actor.ActionState.CarriedUnits);
                sb.Append('|');
                AppendStringField(sb, actor.ActionState.CarriedMatterTag);
                sb.Append('\n');
            }
        }

        private static void AppendNpcMemory(StringBuilder sb, NpcMemoryStore memoryStore)
        {
            AppendSectionHeader(sb, "NPCMEMORY");
            var memories = memoryStore?.GetAllSorted();
            AppendCount(sb, memories?.Count ?? 0);
            if (memories == null) return;

            for (var memoryIndex = 0; memoryIndex < memories.Count; memoryIndex++)
            {
                var memory = memories[memoryIndex];
                sb.Append("m|");
                AppendUlongField(sb, memory.ActorId.Value);
                sb.Append('\n');

                AppendCount(sb, memory.Events.Count);
                for (var eventIndex = 0; eventIndex < memory.Events.Count; eventIndex++)
                {
                    var row = memory.Events[eventIndex];
                    sb.Append("me|");
                    AppendLongField(sb, row.Timestamp.TotalMinutes);
                    sb.Append('|');
                    AppendStringField(sb, row.EventType);
                    sb.Append('|');
                    AppendUlongField(sb, row.ActorSeen.Value);
                    sb.Append('|');
                    AppendStringField(sb, row.SubjectId);
                    sb.Append('|');
                    AppendStringField(sb, row.ItemTemplateId);
                    sb.Append('|');
                    AppendIntField(sb, row.Amount);
                    sb.Append('|');
                    AppendIntField(sb, row.Location.X);
                    sb.Append('|');
                    AppendIntField(sb, row.Location.Y);
                    sb.Append('\n');
                }

                var dialogue = new List<string>(memory.DialogueSeen);
                dialogue.Sort(StringComparer.Ordinal);
                AppendCount(sb, dialogue.Count);
                for (var dialogueIndex = 0; dialogueIndex < dialogue.Count; dialogueIndex++)
                {
                    sb.Append("md|");
                    AppendStringField(sb, dialogue[dialogueIndex]);
                    sb.Append('\n');
                }

                AppendCount(sb, memory.Transactions.Count);
                for (var transactionIndex = 0;
                     transactionIndex < memory.Transactions.Count;
                     transactionIndex++)
                {
                    var row = memory.Transactions[transactionIndex];
                    sb.Append("mt|");
                    AppendLongField(sb, row.Timestamp.TotalMinutes);
                    sb.Append('|');
                    AppendStringField(sb, row.TransactionType);
                    sb.Append('|');
                    AppendStringField(sb, row.ItemTemplateId);
                    sb.Append('|');
                    AppendIntField(sb, row.Count);
                    sb.Append('|');
                    AppendIntField(sb, row.GoldDelta);
                    sb.Append('\n');
                }
            }
        }

        private static void AppendCompanions(
            StringBuilder sb,
            List<EmberCrpg.Domain.Core.ActorId> companionIds)
        {
            AppendSectionHeader(sb, "COMPANIONS");
            AppendCount(sb, companionIds?.Count ?? 0);
            if (companionIds == null) return;
            for (var index = 0; index < companionIds.Count; index++)
            {
                sb.Append("c|");
                AppendUlongField(sb, companionIds[index].Value);
                sb.Append('\n');
            }
        }

        // Only where somebody is out, so that worlds without them keep the digest they had.
        private static void AppendWayfarers(StringBuilder sb, List<EmberCrpg.Domain.Overland.Wayfarer> rows)
        {
            if (rows == null || rows.Count == 0) return;
            AppendSectionHeader(sb, "WAYFARERS");
            foreach (var row in rows)
            {
                sb.Append("w|");
                AppendUlongField(sb, row.Who.Value);
                sb.Append('|');
                AppendUlongField(sb, row.Town);
                sb.Append('|');
                AppendUlongField(sb, row.Wagon);
                sb.Append('|');
                AppendLongField(sb, row.HomeAt);
                sb.Append('\n');
            }
        }

        private static void AppendAlarms(StringBuilder sb, List<AlarmRecord> alarms)
        {
            AppendSectionHeader(sb, "ALARMS");
            AppendCount(sb, alarms.Count);
            foreach (var row in alarms)
                sb.Append(FormattableString.Invariant($"al|{row.Person.Value}|{(int)row.Reaction}|{row.Goal.X},{row.Goal.Y},{row.Goal.Floor}|{row.Matter}|{row.Because}|{row.Since}|{row.Until}|{row.Called}\n"));
        }

        private static void AppendPursuitLedgers(
            StringBuilder sb,
            List<PursuitRecord> pursuits,
            List<HuntTargetRecord> hunts)
        {
            AppendSectionHeader(sb, "GUARDPURSUITS");
            AppendCount(sb, pursuits?.Count ?? 0);
            if (pursuits != null)
            {
                for (var index = 0; index < pursuits.Count; index++)
                {
                    var row = pursuits[index];
                    sb.Append("gp|");
                    AppendUlongField(sb, row?.GuardId ?? 0UL);
                    sb.Append('|');
                    AppendUlongField(sb, row?.TargetId ?? 0UL);
                    sb.Append('|');
                    AppendLongField(sb, row?.UntilMinutes ?? 0L);
                    sb.Append('\n');
                }
            }

            AppendSectionHeader(sb, "HUNTTARGETS");
            AppendCount(sb, hunts?.Count ?? 0);
            if (hunts == null) return;
            for (var index = 0; index < hunts.Count; index++)
            {
                var row = hunts[index];
                sb.Append("ht|");
                AppendUlongField(sb, row?.HunterId ?? 0UL);
                sb.Append('|');
                AppendUlongField(sb, row?.TargetId ?? 0UL);
                sb.Append('|');
                AppendLongField(sb, row?.UntilMinutes ?? 0L);
                sb.Append('\n');
            }
        }

        private static void AppendLivingCascadeState(StringBuilder sb, WorldState world)
        {
            AppendSectionHeader(sb, "CRITTERS");
            AppendCount(sb, world.Critters?.Count ?? 0);
            if (world.Critters != null)
            {
                for (var index = 0; index < world.Critters.Count; index++)
                {
                    var row = world.Critters[index];
                    sb.Append("cr|");
                    AppendUlongField(sb, row?.Id ?? 0UL);
                    sb.Append('|');
                    AppendUlongField(sb, row?.SiteId.Value ?? 0UL);
                    sb.Append('|');
                    AppendIntField(sb, row?.Cell.X ?? 0);
                    sb.Append('|');
                    AppendIntField(sb, row?.Cell.Y ?? 0);
                    sb.Append('|');
                    AppendStringField(sb, row?.Kind);
                    if (row?.RestsUntil > 0L)
                    {
                        sb.Append('|');
                        AppendLongField(sb, row.RestsUntil);
                    }
                    sb.Append('\n');
                }
            }

            AppendSectionHeader(sb, "RUMORS");
            AppendCount(sb, world.Rumors?.Count ?? 0);
            sb.Append("rc|");
            AppendLongField(sb, world.RumorEventCursorSeq);
            sb.Append('\n');
            if (world.Rumors != null)
            {
                for (var index = 0; index < world.Rumors.Count; index++)
                {
                    var row = world.Rumors[index];
                    sb.Append("ru|");
                    AppendLongField(sb, row?.BornMinutes ?? 0L);
                    sb.Append('|');
                    AppendUlongField(sb, row?.SiteId.Value ?? 0UL);
                    sb.Append('|');
                    AppendStringField(sb, row?.Text);
                    sb.Append('\n');
                }
            }

            AppendSectionHeader(sb, "SITEUNREST");
            AppendCount(sb, world.SiteUnrest?.Count ?? 0);
            if (world.SiteUnrest == null) return;
            for (var index = 0; index < world.SiteUnrest.Count; index++)
            {
                var row = world.SiteUnrest[index];
                sb.Append("su|");
                AppendUlongField(sb, row?.SiteId.Value ?? 0UL);
                sb.Append('|');
                AppendIntField(sb, row?.Unrest ?? 0);
                sb.Append('|');
                AppendLongField(sb, row?.LastDecayDay ?? 0L);
                sb.Append('|');
                AppendLongField(sb, row?.SweepCooldownUntilMinutes ?? 0L);
                sb.Append('\n');
            }
        }

        private static void AppendPlants(StringBuilder sb, ComponentStore<PlantComponent> plants)
        {
            AppendSectionHeader(sb, "PLANTS");
            var rows = new List<KeyValuePair<WorldComponentId, PlantComponent>>();
            if (plants != null)
            {
                foreach (var row in plants.Rows)
                {
                    if (row.Value != null)
                        rows.Add(row);
                }
            }

            rows.Sort((left, right) => left.Key.Value.CompareTo(right.Key.Value));
            AppendCount(sb, rows.Count);

            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                sb.Append("p|");
                AppendUlongField(sb, row.Key.Value);
                sb.Append('|');
                AppendStringField(sb, row.Value.StageId.Value);
                sb.Append('|');
                AppendIntField(sb, row.Value.DaysInStage);
                sb.Append('\n');
            }
        }

        private static void AppendSoils(StringBuilder sb, ComponentStore<SoilComponent> soils)
        {
            AppendSectionHeader(sb, "SOILS");
            var rows = new List<KeyValuePair<WorldComponentId, SoilComponent>>();
            if (soils != null)
            {
                foreach (var row in soils.Rows)
                {
                    if (row.Value != null)
                        rows.Add(row);
                }
            }

            rows.Sort((left, right) => left.Key.Value.CompareTo(right.Key.Value));
            AppendCount(sb, rows.Count);

            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                sb.Append("s|");
                AppendUlongField(sb, row.Key.Value);
                sb.Append('|');
                AppendIntField(sb, row.Value.Fertility);
                sb.Append('|');
                AppendIntField(sb, row.Value.Moisture);
                sb.Append('|');
                AppendUlongField(sb, row.Value.PlantId.Value);
                sb.Append('\n');
            }
        }

        private static void AppendJobs(StringBuilder sb, JobBoard jobs)
        {
            AppendSectionHeader(sb, "JOBS");
            var ids = new List<JobId>();
            if (jobs != null)
            {
                foreach (var request in jobs.Requests)
                {
                    if (request != null)
                        ids.Add(request.Id);
                }
            }

            ids.Sort((left, right) => left.Value.CompareTo(right.Value));
            AppendCount(sb, ids.Count);

            if (jobs == null)
                return;

            for (var i = 0; i < ids.Count; i++)
            {
                var id = ids[i];
                sb.Append("j|");
                AppendUlongField(sb, id.Value);
                sb.Append('|');
                AppendStringField(sb, jobs.GetStatus(id).Code);
                sb.Append('|');
                AppendUlongField(sb, jobs.GetClaimedBy(id).Value);
                sb.Append('\n');
            }
        }

        private static void AppendPrices(StringBuilder sb, PriceLedger prices)
        {
            AppendSectionHeader(sb, "PRICES");
            var entries = new List<PriceLedgerEntry>();
            if (prices != null)
            {
                foreach (var entry in prices.Entries)
                    entries.Add(entry);
            }

            entries.Sort((left, right) =>
            {
                var bySite = left.SiteId.Value.CompareTo(right.SiteId.Value);
                return bySite != 0
                    ? bySite
                    : StringComparer.Ordinal.Compare(left.ItemTag, right.ItemTag);
            });

            AppendCount(sb, entries.Count);

            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                sb.Append("r|");
                AppendUlongField(sb, entry.SiteId.Value);
                sb.Append('|');
                AppendStringField(sb, entry.ItemTag);
                sb.Append('|');
                AppendIntField(sb, entry.Price);
                sb.Append('\n');
            }
        }

        private static void AppendStockpiles(StringBuilder sb, List<StockpileComponent> stockpiles)
        {
            AppendSectionHeader(sb, "STOCKPILES");
            var rows = new List<StockpileRow>();
            if (stockpiles != null)
            {
                for (var i = 0; i < stockpiles.Count; i++)
                {
                    var stockpile = stockpiles[i];
                    if (stockpile != null)
                        rows.Add(new StockpileRow(i, stockpile));
                }
            }

            rows.Sort((left, right) =>
            {
                var bySite = left.Stockpile.SiteId.Value.CompareTo(right.Stockpile.SiteId.Value);
                return bySite != 0 ? bySite : left.OriginalIndex.CompareTo(right.OriginalIndex);
            });

            AppendCount(sb, rows.Count);

            for (var i = 0; i < rows.Count; i++)
            {
                var stockpile = rows[i].Stockpile;
                var entries = new List<KeyValuePair<string, int>>();
                foreach (var entry in stockpile.Entries)
                    entries.Add(entry);

                entries.Sort((left, right) => StringComparer.Ordinal.Compare(left.Key, right.Key));

                sb.Append("s|");
                AppendUlongField(sb, stockpile.SiteId.Value);
                sb.Append('|');
                AppendIntField(sb, entries.Count);
                sb.Append('\n');

                for (var e = 0; e < entries.Count; e++)
                {
                    var entry = entries[e];
                    sb.Append("e|");
                    AppendUlongField(sb, stockpile.SiteId.Value);
                    sb.Append('|');
                    AppendStringField(sb, entry.Key);
                    sb.Append('|');
                    AppendIntField(sb, entry.Value);
                    sb.Append('\n');
                }
            }
        }

        private static void AppendCaravans(StringBuilder sb, List<CaravanInstance> caravans)
        {
            AppendSectionHeader(sb, "CARAVANS");
            var rows = new List<CaravanRow>();
            if (caravans != null)
            {
                for (var i = 0; i < caravans.Count; i++)
                {
                    var caravan = caravans[i];
                    if (caravan != null)
                        rows.Add(new CaravanRow(i, caravan));
                }
            }

            rows.Sort((left, right) =>
            {
                var byId = left.Caravan.Id.Value.CompareTo(right.Caravan.Id.Value);
                return byId != 0 ? byId : left.OriginalIndex.CompareTo(right.OriginalIndex);
            });

            AppendCount(sb, rows.Count);

            for (var i = 0; i < rows.Count; i++)
            {
                var caravan = rows[i].Caravan;
                sb.Append("c|");
                AppendUlongField(sb, caravan.Id.Value);
                sb.Append('|');
                AppendUlongField(sb, caravan.RouteId.Value);
                sb.Append('|');
                AppendUlongField(sb, caravan.CurrentSiteId.Value);
                sb.Append('|');
                AppendIntField(sb, caravan.PayloadRemaining);
                sb.Append('|');
                AppendIntField(sb, caravan.StepsSinceDeparture);
                sb.Append('|');
                AppendStringField(sb, caravan.State.Code);
                sb.Append('\n');
            }
        }

        private static void AppendSpellCooldowns(StringBuilder sb, SpellCooldownState cooldowns)
        {
            AppendSectionHeader(sb, "SPELL_COOLDOWNS");
            var spellIds = new List<string>();
            if (cooldowns != null)
            {
                foreach (var spellId in cooldowns.GetTrackedSpellTemplateIds())
                {
                    if (!string.IsNullOrEmpty(spellId))
                        spellIds.Add(spellId);
                }
            }

            spellIds.Sort(StringComparer.Ordinal);
            AppendCount(sb, spellIds.Count);

            if (cooldowns == null)
                return;

            for (var i = 0; i < spellIds.Count; i++)
            {
                var spellId = spellIds[i];
                sb.Append("c|");
                AppendStringField(sb, spellId);
                sb.Append('|');
                AppendIntField(sb, cooldowns.GetRemainingTicks(spellId));
                sb.Append('\n');
            }
        }

        private static void AppendShieldBuffs(StringBuilder sb, ShieldBuffState buffs)
        {
            AppendSectionHeader(sb, "SHIELD_BUFFS");
            var spellIds = new List<string>();
            if (buffs != null)
            {
                foreach (var spellId in buffs.GetTrackedSpellTemplateIds())
                {
                    if (!string.IsNullOrEmpty(spellId))
                        spellIds.Add(spellId);
                }
            }

            spellIds.Sort(StringComparer.Ordinal);
            AppendCount(sb, spellIds.Count);

            if (buffs == null)
                return;

            for (var i = 0; i < spellIds.Count; i++)
            {
                var spellId = spellIds[i];
                sb.Append("b|");
                AppendStringField(sb, spellId);
                sb.Append('|');
                AppendIntField(sb, buffs.GetRemainingTicks(spellId));
                sb.Append('\n');
            }
        }

        // F22: world quests joined the digest. The section is SKIPPED when both stores are empty so
        // every pre-F22 golden digest (worlds without contracts) stays byte-identical.
        private static void AppendWorldQuests(StringBuilder sb, WorldState world)
        {
            var contracts = world.WorldContracts;
            var states = world.WorldQuestStates;
            bool hasContracts = contracts != null && contracts.Count > 0;
            bool hasStates = states != null && states.Count > 0;
            if (!hasContracts && !hasStates)
                return;

            AppendSectionHeader(sb, "WORLDQUESTS");
            if (hasContracts)
            {
                for (var i = 0; i < contracts.Count; i++)
                {
                    var q = contracts[i];
                    if (q == null) continue;
                    sb.Append("c|");
                    AppendUlongField(sb, q.Id.Value);
                    sb.Append('|');
                    AppendIntField(sb, (int)q.Template);
                    sb.Append('|');
                    AppendUlongField(sb, q.GiverNpcId.Value);
                    sb.Append('|');
                    AppendUlongField(sb, q.TargetSettlementId.Value);
                    sb.Append('|');
                    AppendUlongField(sb, q.TargetNpcId.Value);
                    sb.Append('|');
                    AppendUlongField(sb, q.GiverSettlementId.Value);
                    sb.Append('|');
                    AppendIntField(sb, q.Quantity);
                    sb.Append('|');
                    AppendUlongField(sb, q.AnimalId);
                    sb.Append('|');
                    AppendIntField(sb, q.RewardGold);
                    sb.Append('|');
                    AppendIntField(sb, q.DeadlineDay);
                    sb.Append('|');
                    AppendIntField(sb, (int)q.State);
                    sb.Append('|');
                    AppendBoolField(sb, q.Proven);
                    sb.Append('\n');
                }
            }
            if (hasStates)
            {
                var keys = new List<ulong>(states.Keys);
                keys.Sort();
                foreach (var key in keys)
                {
                    var state = states[key];
                    if (state == null) continue;
                    sb.Append("s|");
                    AppendUlongField(sb, key);
                    sb.Append('|');
                    AppendBoolField(sb, state.IsComplete);
                    sb.Append('|');
                    AppendBoolField(sb, state.IsSuccess);
                    sb.Append('|');
                    AppendLongField(sb, state.StartTick.TotalMinutes);
                    sb.Append('\n');
                }
            }
        }

        // W32 EAT: without the ledger two worlds mid-claim could share a digest and replay
        // would diverge invisibly. Rows in insertion order (the saved order) + the id counter.
        private static void AppendReservations(StringBuilder sb, ReservationLedger reservations)
        {
            AppendSectionHeader(sb, "RESERVATIONS");
            var rows = reservations?.Rows;
            AppendCount(sb, rows?.Count ?? 0);
            sb.Append("rn|");
            AppendUlongField(sb, reservations?.NextId ?? 1UL);
            sb.Append('\n');
            if (rows == null) return;
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                sb.Append("r|");
                AppendUlongField(sb, row.Id);
                sb.Append('|');
                AppendUlongField(sb, row.SiteId);
                sb.Append('|');
                AppendStringField(sb, row.ItemTag);
                sb.Append('|');
                AppendUlongField(sb, row.ActorId);
                sb.Append('|');
                AppendLongField(sb, row.UntilMinutes);
                sb.Append('\n');
            }
        }

        // W34 WORK slice (docs/ruh/w34/02 §9.5, AppendReservations precedent): the chunking referee
        // sees the order counter — a counter that moves off the PerTick advance leaks as a byte diff.
        private static void AppendWorkOrders(StringBuilder sb, WorkOrderLedger workOrders)
        {
            AppendSectionHeader(sb, "WORKORDERS");
            var rows = workOrders?.Rows;
            AppendCount(sb, rows?.Count ?? 0);
            if (rows == null) return;
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                sb.Append("w|");
                AppendUlongField(sb, row.JobId);
                sb.Append('|');
                AppendUlongField(sb, row.RecipeId);
                sb.Append('|');
                AppendUlongField(sb, row.SiteId);
                sb.Append('|');
                AppendIntField(sb, row.PositionX);
                sb.Append('|');
                AppendIntField(sb, row.PositionY);
                sb.Append('|');
                AppendUlongField(sb, row.StartedByActorId);
                sb.Append('|');
                AppendIntField(sb, row.ProgressTicks);
                sb.Append('|');
                AppendIntField(sb, row.CompletedExecutions);
                sb.Append('\n');
            }
        }

        private static void AppendEvents(StringBuilder sb, WorldEventLog events)
        {
            AppendSectionHeader(sb, "EVENTS");
            if (events == null)
            {
                AppendCount(sb, 0);
                return;
            }

            var rows = events.Events;
            AppendCount(sb, rows.Count);
            sb.Append("seq|");
            AppendLongField(sb, events.FirstRetainedSeq);
            sb.Append('|');
            AppendLongField(sb, events.TotalAppended);
            sb.Append('\n');

            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row == null)
                {
                    sb.Append("e|");
                    AppendLongField(sb, 0L);
                    sb.Append('|');
                    AppendIntField(sb, -1);
                    sb.Append('|');
                    AppendStringField(sb, string.Empty);
                    sb.Append('|');
                    AppendStringField(sb, string.Empty);
                    sb.Append('\n');
                    continue;
                }

                sb.Append("e|");
                AppendLongField(sb, row.Sequence);
                sb.Append('|');
                AppendLongField(sb, row.Tick.TotalMinutes);
                sb.Append('|');
                AppendIntField(sb, (int)row.Kind);
                sb.Append('|');
                AppendStringField(sb, row.Kind.ToString());
                sb.Append('|');
                AppendStringField(sb, row.Reason);
                sb.Append('\n');
            }
        }

        private static void AppendCount(StringBuilder sb, int count)
        {
            sb.Append("n|");
            AppendIntField(sb, count);
            sb.Append('\n');
        }

        private static void AppendSectionHeader(StringBuilder sb, string section)
        {
            sb.Append(section ?? string.Empty);
            sb.Append('\n');
        }

        private static void AppendBoolField(StringBuilder sb, bool value)
        {
            AppendStringField(sb, value ? "1" : "0");
        }

        private static void AppendIntField(StringBuilder sb, int value)
        {
            AppendStringField(sb, value.ToString(Invariant));
        }

        private static void AppendLongField(StringBuilder sb, long value)
        {
            AppendStringField(sb, value.ToString(Invariant));
        }

        private static void AppendUlongField(StringBuilder sb, ulong value)
        {
            AppendStringField(sb, value.ToString(Invariant));
        }

        private static void AppendStringField(StringBuilder sb, string value)
        {
            var text = value ?? string.Empty;
            sb.Append(text.Length.ToString(Invariant));
            sb.Append(':');
            sb.Append(text);
        }

        private sealed class StockpileRow
        {
            public StockpileRow(int originalIndex, StockpileComponent stockpile)
            {
                OriginalIndex = originalIndex;
                Stockpile = stockpile;
            }

            public int OriginalIndex { get; }
            public StockpileComponent Stockpile { get; }
        }

        private sealed class CaravanRow
        {
            public CaravanRow(int originalIndex, CaravanInstance caravan)
            {
                OriginalIndex = originalIndex;
                Caravan = caravan;
            }

            public int OriginalIndex { get; }
            public CaravanInstance Caravan { get; }
        }
    }
}
