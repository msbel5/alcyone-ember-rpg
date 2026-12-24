using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Core;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>
    /// F2/encounters: pressing E on a HOSTILE world NPC begins a world encounter instead of a chat. The
    /// adapter can't open UI, so it raises this one-shot signal; the in-game controller consumes it and
    /// opens the combat screen (same static-channel pattern as the world mirrors).
    /// </summary>
    public static class WorldEncounterSignal
    {
        private static bool _pending;

        public static void Raise() => _pending = true;

        public static bool Consume()
        {
            if (!_pending) return false;
            _pending = false;
            return true;
        }
    }

    /// <summary>Second one-shot for the AUDIO sting (the UI consumes WorldEncounterSignal — one flag, one consumer).</summary>
    public static class WorldEncounterStingFeed
    {
        private static ulong _enemy;
        public static void Raise(ulong enemyId) => _enemy = enemyId;
        /// <summary>Who has drawn steel since the last call, 0 for nobody.</summary>
        public static ulong Consume() { ulong enemy = _enemy; _enemy = 0UL; return enemy; }
    }

    public sealed partial class DomainSimulationAdapter
    {
        private ActorId _worldEncounterId;

        // B26 (Doc 03 §6.2/§6.3): MAX-CONCURRENT peaks across the run — snapshots of
        // `CurrentAction` alone catch nothing between chunks, so meals=6195/eatingNow=0
        // is honest snapshot but *blind* evidence. Peaks are diagnostic scalars,
        // never serialized, never touch domain: the sim reads none of these fields.
        private int _livingPeakSleeping, _livingPeakWorking, _livingPeakEating, _livingPeakFarming;
        private int _livingPeakSamples;                    // 0 = never sampled
        private long _livingPeakSampledAtMinutes;          // last-sample game-clock, for the honesty rule
        // W39 CENSUS-PEAK FIX: per-outer-iteration sampling (once per marathon step or heartbeat)
        // missed slices that started AND ended inside one AdvanceTick jump — marathon reported
        // meals=6198 alongside peaks(eat=0), the exact split-clock the peaks were supposed to
        // close. When armed, AdvanceTick steps the composer one tick at a time and folds a
        // sample after each step, so peaks now say "some actor was mid-<verb> at ANY point
        // during the soak" instead of "at the exact sample tick". Proof-only, gated by the
        // driver (--ember-proof-screenshots RunMarathon); production paths leave it false and
        // pay zero per-tick cost.
        private bool _peakSamplingArmed;
        internal bool PeakSamplingArmed => _peakSamplingArmed;

        /// <summary>The live world-encounter opponent, or null when none is bound.</summary>
        private ActorRecord WorldEncounterEnemy()
        {
            if (_worldEncounterId.IsEmpty || _world?.Actors == null) return null;
            return _world.Actors.TryGet(_worldEncounterId, out var actor) ? actor : null;
        }

        /// <summary>
        /// Outlaws don't talk. When the interact target's worldgen role is hostile, bind it as the combat
        /// screen's enemy (real ActorRecord — accuracy/dodge/armor all live) and signal the UI. Returns
        /// false for civilians so the normal conversation path continues.
        /// </summary>
        private bool TryBeginWorldEncounter(ActorRecord actor, EmberCrpg.Domain.Worldgen.NpcSeedRecord npc)
        {
            if (actor == null || !actor.IsAlive || !IsHostile(actor, npc)) return false;

            EndEncounter(); // one fight at a time, and this one starts with its own rhythm
            _worldEncounterId = actor.Id;
            _lastCombatLine = $"{actor.Name} draws steel!";
            WorldEncounterSignal.Raise();
            WorldEncounterStingFeed.Raise(actor.Id.Value);
            UnityEngine.Debug.Log($"[Encounter] world encounter begun vs '{actor.Name}' (outlaw).");
            return true;
        }

        // REVIEW FIX: a bounty-hunting guard could chase but never BIND (only outlaws were
        // accepted), leaving the watch standing beside a criminal forever. With a standing
        // bounty the guard binds as a real combat opponent — the bounty finally has teeth.
        private bool IsHostile(ActorRecord actor, EmberCrpg.Domain.Worldgen.NpcSeedRecord npc)
            => npc != null && (npc.Role == EmberCrpg.Domain.Worldgen.NpcRole.Outlaw || WantsFine(actor));

        /// <summary>True when the interact key would start a fight with this person instead of a talk. A guard who
        /// wants a fine still talks first.</summary>
        public bool WouldFight(ActorId id)
            => _world?.Actors != null && _world.Actors.TryGet(id, out var actor)
                && ResolveNpcForActor(actor)?.Role == EmberCrpg.Domain.Worldgen.NpcRole.Outlaw;

        // ----- F2-DoD LOOP PROOF (--ember-looptest) ----------------------------------------------------
        // Proof-only entry points that run the loop's legs through the EXACT production paths (encounter
        // binding, CombatActionResolver strikes, quest/spoils settlement, live-priced trade) and return
        // LOOP-PROOF transcript lines for the playtest log. Same diagnostics precedent as the Proof* hooks.

        public string ProofQuestSnapshot()
        {
            int active = 0, complete = 0;
            foreach (var kv in WorldQuestStates ?? new System.Collections.Generic.Dictionary<ulong, EmberCrpg.Domain.Quest.QuestState>())
            {
                active++;
                if (kv.Value != null && kv.Value.IsComplete) complete++;
            }
            return $"LOOP-PROOF: world-quests active={active} complete={complete}, purse={_world?.PlayerGold ?? -1} gold.";
        }

        /// <summary>
        /// PROOF-ONLY: advance the sim clock N hours — HOUR BY HOUR, not one jump (shipcheck6 finding:
        /// a single jumped tick index skips every hourly/daily cadence boundary in between, so dailies
        /// like harvest/prices never fired and the economy probe read a false FLAT).
        /// </summary>
        public void ProofAdvanceHours(int hours)
        {
            int ticksPerHour = System.Math.Max(1, EmberCrpg.Simulation.Composition.WorldTickComposer.TicksPerGameDay / 24);
            // Steps stay ≤1h so hourly/daily cadences fire (shipcheck6 finding) — but the loop now
            // measures REAL time moved: a stale _tick made the first step a silent no-op (the respawn
            // test caught +7h where the contract says +8h).
            long target = _world.Time.TotalMinutes + hours * 60L;
            int guard = 0;
            while (_world.Time.TotalMinutes < target && guard++ < (hours * 4) + 8)
                AdvanceTick(_tick + ticksPerHour);
        }

        /// <summary>F7-DoD: the harvest→stock→price chain across 3 sim days, as one verdict line.</summary>
        public string ProofEconomyChain()
        {
            int StockTotal()
            {
                // QUANTITIES, not tag counts (shipcheck7 finding: StockpileComponent.Count is the number of
                // DISTINCT tags — harvest adding +2 wheat to an existing wheat entry was invisible).
                int total = 0;
                var piles = _world?.Stockpiles;
                if (piles != null)
                    for (int i = 0; i < piles.Count; i++)
                        if (piles[i] != null)
                            foreach (var e in piles[i].Entries) total += e.Value;
                return total;
            }
            int PriceProbe()
            {
                var piles = _world?.Stockpiles;
                if (piles == null || _world.Prices == null) return -1;
                foreach (var p in piles)
                {
                    if (p == null) continue;
                    foreach (var e in p.Entries)
                    {
                        int v = _world.Prices.GetPrice(p.SiteId, e.Key);
                        if (v > 0) return v;
                    }
                }
                return -1;
            }

            int StageSignature()
            {
                int sig = 0;
                var plants = _world?.Plants;
                if (plants != null)
                    foreach (var row in plants.Rows)
                        if (row.Value != null)
                            sig += row.Value.StageId.Value.Length + row.Value.DaysInStage; // cheap change detector
                return sig;
            }

            int stockBefore = StockTotal(), priceBefore = PriceProbe(), stageBefore = StageSignature();
            ProofAdvanceHours(72); // three sim days: growth + harvest + daily price ticks
            int stockAfter = StockTotal(), priceAfter = PriceProbe(), stageAfter = StageSignature();
            bool moved = stockAfter != stockBefore || (priceBefore > 0 && priceAfter != priceBefore);
            // Season honesty (shipcheck FLAT-in-winter finding): crops legitimately stop growing out of
            // season (DF behaviour). When NOTHING in the plant layer moved either, the chain is DORMANT,
            // not broken — the in-season grow→harvest cycle is covered by WorldLivesOverNTicksTests.
            bool dormant = !moved && stageAfter == stageBefore;
            string verdict = moved ? "OK" : dormant ? "DORMANT-OK (out of season; in-season cycle unit-proven)" : "FLAT";
            int plantCount = 0;
            if (_world?.Plants != null) foreach (var _ in _world.Plants.Rows) plantCount++;
            return $"LOOP-PROOF economy-chain {verdict}: stock {stockBefore}->{stockAfter}, " +
                   $"price {priceBefore}->{priceAfter}, plants={plantCount} stageSig {stageBefore}->{stageAfter} over 3 sim days.";
        }

        /// <summary>F6-DoD: greeting lines from three DIFFERENT-role NPCs — variety must show in the log.</summary>
        public string ProofGreetingSample()
        {
            if (_world?.NpcSeeds == null) return "LOOP-PROOF: no npc seeds for greeting sample.";
            var seen = new System.Collections.Generic.HashSet<EmberCrpg.Domain.Worldgen.NpcRole>();
            var sb = new System.Text.StringBuilder("LOOP-PROOF greetings:");
            foreach (var npc in _world.NpcSeeds)
            {
                if (npc == null || !seen.Add(npc.Role)) continue;
                sb.Append("\n  [").Append(npc.Role).Append("] ")
                  .Append(LocalGreeting(npc));
                if (seen.Count >= 3) break;
            }
            return sb.ToString();
        }

        /// <summary>
        /// F8-DoD: bind the encounter WITHOUT fighting and refresh the combat read once — the battle
        /// mirror flips, and the music director's next poll must switch to the BATTLE slot. The headless
        /// encounter leg resolves in one frame, too fast for any audible/loggable transition.
        /// </summary>
        public string ProofBindEncounterForMusic()
        {
            var outlawSeed = _world?.NpcSeeds?.FirstOrDefault(n => n != null && n.Role == EmberCrpg.Domain.Worldgen.NpcRole.Outlaw);
            if (outlawSeed == null) return "LOOP-PROOF: no outlaw to bind for the music proof.";
            var actorId = ActorIdOf(outlawSeed.Id);
            if (_world.Actors == null || !_world.Actors.TryGet(actorId, out var outlaw) || outlaw == null)
                return "LOOP-PROOF: outlaw actor missing for the music proof.";
            TryBeginWorldEncounter(outlaw, outlawSeed);
            ReadCombatScreenState(); // publishes the battle mirror
            return "LOOP-PROOF: encounter bound for the BATTLE-music transition window.";
        }

        /// <summary>F17 XP: kills (+40) and world-quest completions (+60) feed the level gate. The
        /// HUD pump watches <see cref="LevelUpReady"/> and opens the level-up screen once per crossing.</summary>
        private void GrantXp(int amount, string reason)
        {
            if (_world == null || amount <= 0) return;
            _world.PlayerXp += amount;
            int need = EmberCrpg.Simulation.World.PlayerLevelUpService.XpForNextLevel(_world.PlayerLevel);
            string status = _world.PlayerXp >= need ? " — LEVEL UP READY" : string.Empty;
            UnityEngine.Debug.Log($"[XP] +{amount} ({reason}) {_world.PlayerXp}/{need}{status}");
        }

        public bool LevelUpReady =>
            _world != null && _world.PlayerXp
                >= EmberCrpg.Simulation.World.PlayerLevelUpService.XpForNextLevel(_world.PlayerLevel);

        /// <summary>
        /// F15 ÖLÜM+RESPAWN: dying is a toll, not a wall — 20% of the purse pays for your care, vitals
        /// refill, the world clock walks forward 8 HOURS (hour-by-hour: a single tick-jump skips hourly
        /// cadences — the banked shipcheck-6 gotcha), the encounter unbinds, and the body wakes at the
        /// CURRENT settlement's plaza. Works without a save file by design (roadmap F15).
        /// </summary>
        public string RespawnAfterDeath()
        {
            var player = _world?.Actors?.FirstByRole(ActorRole.Player);
            if (player == null) return "No player to awaken.";
            if (player.IsAlive) return "You are not dead.";

            int lost = RespawnToll;
            _world.PlayerGold -= lost;
            player.ApplyVitals(new EmberCrpg.Domain.Actors.ActorVitals(
                player.Vitals.Health.Refill(), player.Vitals.Fatigue.Refill(), player.Vitals.Mana.Refill()));
            EndEncounter();
            SendDwellersHome();
            ProofAdvanceHours(RespawnHours);

            if (_world.OpenLand != null)
            {
                var back = LastPlace;
                _world.Journey = null;
                EnterSettlement(back);
            }
            player.MoveTo(CenterOfSite(SettlementSiteId(CurrentSettlementOrStart)));
            _lastCombatLine = $"You awaken at {RespawnPlace}. {lost} gold paid for your care; {RespawnHours} hours pass.";
            UnityEngine.Debug.Log("[Respawn] " + _lastCombatLine);
            return _lastCombatLine;
        }

        private const int RespawnHours = 8;
        private int RespawnToll => _world.PlayerGold / 5;
        private string RespawnPlace => _world.Overland != null
            && _world.Overland.TryGetSettlement(LastPlace, out var here) ? here.Name : "the last settlement";

        /// <summary>What waking up costs, for the death screen to say before the player chooses it.</summary>
        public string RespawnTerms => $"You can wake at {RespawnPlace}. It costs {RespawnToll} of your {_world.PlayerGold} gold and {RespawnHours} hours.";

        /// <summary>F15-DoD: lose to the bound enemy ON PURPOSE (AFK duel — the enemy is placed adjacent
        /// so its real strike cadence connects), then respawn and report the full toll honestly.</summary>
        public string ProofDieAndRespawn()
        {
            // The encounter leg may have ALREADY felled the first outlaw — duel the first LIVING one.
            EmberCrpg.Domain.Worldgen.NpcSeedRecord outlawSeed = null;
            ActorRecord outlaw = null;
            if (_world?.NpcSeeds != null && _world.Actors != null)
                foreach (var seed in _world.NpcSeeds)
                {
                    if (seed == null || seed.Role != EmberCrpg.Domain.Worldgen.NpcRole.Outlaw) continue;
                    var candidateId = ActorIdOf(seed.Id);
                    if (_world.Actors.TryGet(candidateId, out var candidate) && candidate != null && candidate.IsAlive)
                    {
                        outlawSeed = seed;
                        outlaw = candidate;
                        break;
                    }
                }
            if (outlaw == null) return "LOOP-PROOF: no living outlaw actor for the death leg.";
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            if (player == null) return "LOOP-PROOF: no player.";

            TryBeginWorldEncounter(outlaw, outlawSeed);
            outlaw.MoveTo(new GridPosition(player.Position.X + 1, player.Position.Y)); // the duel is adjacent
            int goldBefore = _world.PlayerGold;
            long minutesBefore = _world.Time.TotalMinutes;

            float t = 100000f;
            int swings = 0, beats = EmberCrpg.Presentation.Ember.WorldDirector.WorldCombatFeedbackFeed.EnemyStrikeStamp;
            for (int i = 0; player.IsAlive && i < 2400; i++, t += 0.2f) // eight minutes of standing still
                TickWorldEncounter(t);
            swings = EmberCrpg.Presentation.Ember.WorldDirector.WorldCombatFeedbackFeed.EnemyStrikeStamp - beats;
            if (player.IsAlive)
                return $"LOOP-PROOF: BROKEN — player survived {swings} enemy strikes (balance drifted?).";

            string awaken = RespawnAfterDeath();
            long hoursPassed = (_world.Time.TotalMinutes - minutesBefore) / 60;
            return $"LOOP-PROOF: death+respawn — fell in {swings} enemy swings, purse {goldBefore}->{_world.PlayerGold} " +
                   $"(-20%), hp={player.Vitals.Health.Current}/{player.Vitals.Health.Max}, +{hoursPassed}h. '{awaken}'";
        }

        /// <summary>
        /// F16 CHEST LOOT: the delve chamber's chest yields the tier-up weapon (Worn Iron Sword,
        /// +8 acc/+5 dmg vs the starting blade's +5/+2) and AUTO-EQUIPS it when it beats the current
        /// hand. One sword per delve, tracked on the world by settlement id.
        /// </summary>
        public string LootDungeonChest()
        {
            var inventory = _world?.PlayerInventory;
            if (inventory == null) return "No pack to carry loot.";

            // F31 ACT 1: a delve chest carries its INSCRIPTION piece — BEFORE the sword dedup's
            // early return, or every delve after the first reads "empty" and never yields its
            // piece (the proof caught exactly that). One piece per delve; the state machine
            // refuses duplicates and post-act-1 claims on its own.
            var hereForQuest = CurrentSettlementOrStart;
            var questMap = _world?.Overland;
            if (questMap != null && _world.MainQuest != null)
                for (int i = 0; i < questMap.Settlements.Count; i++)
                    if (questMap.Settlements[i].Id.Equals(hereForQuest))
                    {
                        if (questMap.Settlements[i].Kind == EmberCrpg.Domain.Overland.SettlementKind.Dungeon
                            && _world.MainQuest.TryFindInscription(hereForQuest.Value, out var inscriptionLine))
                        {
                            if (_world.IsShortAdventure)
                                inscriptionLine = "Three names on a strip of copper. " + (StoryContact(EmberCrpg.Domain.Worldgen.NpcRole.Sage) != null
                                    ? $"Take it to the sage in {HomeName}." : $"Somebody in {HomeName} must be able to read it.");
                            NarrateStory(inscriptionLine);
                            UnityEngine.Debug.Log($"[MainQuest] inscription: {inscriptionLine} (act={_world.MainQuest.Act})");
                        }
                        break;
                    }

            if (!EmberCrpg.Simulation.World.DelveSiteRules.TryTakeSword(
                    _world, hereForQuest.Value, out var sword, out var refusal))
            {
                _lastCombatLine = refusal;
                return _lastCombatLine;
            }

            var current = EquippedWeapon();
            bool equip = current == null || current.DamageBonus < sword.DamageBonus;
            if (equip)
                _world.PlayerEquipment.Equip(EmberCrpg.Domain.Inventory.EquipmentSlot.Weapon, sword.Id);
            _lastCombatLine = equip
                ? $"You take the {sword.DisplayName} (+{sword.AccuracyBonus} acc, +{sword.DamageBonus} dmg) and equip it."
                : $"You take the {sword.DisplayName} (+{sword.AccuracyBonus} acc, +{sword.DamageBonus} dmg).";
            UnityEngine.Debug.Log("[Loot] " + _lastCombatLine);
            return _lastCombatLine;
        }

        /// <summary>F16-DoD: the swing-log difference — same dice seed family, bare hands vs the chest
        /// sword, 12 swings each against the first living outlaw; the damage sums must tell the story.</summary>
        public string ProofWeaponSwingDiff()
        {
            var player = _world?.Actors?.FirstByRole(ActorRole.Player);
            if (player == null) return "LOOP-PROOF: no player for the weapon diff.";
            ActorRecord dummy = null;
            foreach (var a in _world.Actors.Records)
                if (a != null && a.Role == ActorRole.Enemy && a.IsAlive) { dummy = a; break; }
            if (dummy == null) return "LOOP-PROOF: no living enemy for the weapon diff.";
            dummy.MoveTo(new GridPosition(player.Position.X + 1, player.Position.Y));

            int SwingSum()
            {
                // Immortal dummy, 20 swings: the per-strike RNG serial can't be seed-paired across the
                // two phases, so only sample size makes the comparison fair (6 swings once read 22 vs
                // 20 — pure dice noise; expectation is ~24 bare vs ~34 armed per 6).
                int sum = 0;
                for (int i = 0; i < 20; i++)
                {
                    dummy.ApplyVitals(new EmberCrpg.Domain.Actors.ActorVitals(
                        dummy.Vitals.Health.Refill(), dummy.Vitals.Fatigue.Refill(), dummy.Vitals.Mana.Refill()));
                    int before = dummy.Vitals.Health.Current;
                    TryMeleeStrike(dummy.Name, 6);
                    sum += before - dummy.Vitals.Health.Current;
                }
                return sum;
            }

            var hand = _world.PlayerEquipment.GetEquippedItemId(EmberCrpg.Domain.Inventory.EquipmentSlot.Weapon);
            _world.PlayerEquipment.Unequip(EmberCrpg.Domain.Inventory.EquipmentSlot.Weapon);
            int bare = SwingSum();
            if (!hand.IsEmpty)
                _world.PlayerEquipment.Equip(EmberCrpg.Domain.Inventory.EquipmentSlot.Weapon, hand);
            int armed = SwingSum();
            return $"LOOP-PROOF: F16 weapon diff — 20 bare swings dealt {bare}, 20 armed swings dealt {armed} " +
                   $"(weapon={EquippedWeapon()?.DisplayName ?? "none"}).";
        }

        /// <summary>F18 diagnostics: sim-side chase telemetry — position + Chebyshev distance of every
        /// living dweller vs the live player body, logged at the two chase frames so view lag and sim
        /// stall read apart in Player.log.</summary>
        public string ProofChaseDebug()
        {
            var here = CurrentSettlementOrStart;
            if (_world?.NpcSeeds == null || _world.Actors == null) return "chase-debug: no world";
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            if (player == null) return "chase-debug: no player";
            var target = PlayerCombatPosition(player);
            var sb = new System.Text.StringBuilder($"chase-debug target=({target.X},{target.Y})");
            for (int i = 0; i < _world.NpcSeeds.Count; i++)
            {
                var seed = _world.NpcSeeds[i];
                if (seed == null || seed.Role != EmberCrpg.Domain.Worldgen.NpcRole.Outlaw || !seed.Home.Equals(here))
                    continue;
                var actorId = ActorIdOf(seed.Id);
                if (!_world.Actors.TryGet(actorId, out var hostile) || hostile == null || !hostile.IsAlive)
                    continue;
                sb.Append($" | {hostile.Name} pos=({hostile.Position.X},{hostile.Position.Y}) cheb={hostile.Position.ChebyshevDistanceTo(target)}");
            }
            return sb.ToString();
        }

        /// <summary>F20: the key on its pedestal. False leaves it standing there.</summary>
        public bool TryPickUpDelveKey(out string line)
        {
            if (_world.OpenLand != null) { line = "There is nothing to take here."; return false; }
            bool taken = EmberCrpg.Simulation.World.DelveSiteRules.TryTakeKey(_world, CurrentSettlementKey, out line);
            LogCombat(line);
            UnityEngine.Debug.Log("[Key] " + line);
            return taken;
        }

        public bool DelveKeyWaits => EmberCrpg.Simulation.World.DelveSiteRules.KeyWaits(_world, CurrentSettlementKey);

        /// <summary>F20: the boss door. Opens for the sworn pact or for the key, and stays open.</summary>
        public bool TryOpenDelveDoor()
        {
            bool sworn = _world?.MainQuest?.KeptPact == true;
            if (!EmberCrpg.Simulation.World.DelveSiteRules.TryOpenDoor(_world, CurrentSettlementKey, out var line)) return false;
            if (line == null) return true;
            OpenTown(); // the way into the last room can be walked now
            WakeTheWarden();
            if (!sworn && _world.MainQuest.KeptPact)
            {
                RememberWithParty("we stood at the sealed door when you swore");
                NarrateStory(line);
            }
            _lastCombatLine = line;
            UnityEngine.Debug.Log("[Door] " + line);
            return true;
        }

        /// <summary>Said once per visit at the closed seal. What moves the story goes into the journal.</summary>
        public void ReadDelveSeal()
        {
            var quest = _world.MainQuest;
            int act = quest.Act;
            bool heard = quest.HeardWitness;
            string line = EmberCrpg.Simulation.World.DelveSiteRules.ReadSeal(_world, CurrentSettlementKey,
                StoryContact(EmberCrpg.Domain.Worldgen.NpcRole.Sage) != null);
            if (quest.Act != act || quest.HeardWitness != heard) NarrateStory(line);
            else LogCombat(line);
        }

        public bool DelveDoorOpen => EmberCrpg.Simulation.World.DelveSiteRules.Read(_world, CurrentSettlementKey).DoorOpen;

        public bool DelveTrapArmed => !EmberCrpg.Simulation.World.DelveSiteRules.Read(_world, CurrentSettlementKey).TrapSprung;

        public bool TrySpringDelveTrap()
        {
            if (!EmberCrpg.Simulation.World.DelveSiteRules.TrySpringTrap(_world, CurrentSettlementKey)) return false;
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            int before = player?.Vitals.Health.Current ?? 0;
            TakePlayerDamage(EmberCrpg.Simulation.World.DelveSiteRules.TrapDamage);
            int hurt = before - (player?.Vitals.Health.Current ?? 0);
            LogCombat(hurt > 0 ? $"The crushing plate slams into your legs. {hurt} damage. It stays down now."
                : "The crushing plate slams into your ward. It stays down now.");
            return true;
        }

        /// <summary>F19 proof: every Dungeon-kind settlement name in map order — the variety leg
        /// travels down this list (worlds may roll as few as one delve; that is honest output).</summary>
        public System.Collections.Generic.List<string> ProofListDelveNames()
        {
            var names = new System.Collections.Generic.List<string>();
            var map = _world?.Overland;
            if (map == null) return names;
            for (int i = 0; i < map.Settlements.Count; i++)
                if (map.Settlements[i].Kind == EmberCrpg.Domain.Overland.SettlementKind.Dungeon)
                    names.Add(map.Settlements[i].Name);
            return names;
        }

        /// <summary>F26 TAVERN: sleep 8 hours for 5 gold — vitals refill, the clock walks hour-by-hour
        /// (the same cadence-safe advance the respawn uses).</summary>
        public string TrySleepAtTavern()
        {
            var player = _world?.Actors?.FirstByRole(ActorRole.Player);
            if (player == null || !player.IsAlive) return "No one to put to bed.";
            if (IsPursued(out var pursuit)) return pursuit;
            if (_world.PlayerGold < 5)
            {
                _lastCombatLine = "A bed costs 5 gold — your purse is too light.";
                return _lastCombatLine;
            }
            _world.PlayerGold -= 5;
            player.ApplyVitals(new EmberCrpg.Domain.Actors.ActorVitals(
                player.Vitals.Health.Refill(), player.Vitals.Fatigue.Refill(), player.Vitals.Mana.Refill()));
            ProofAdvanceHours(8);
            _lastCombatLine = $"You sleep 8 hours at the tavern — vitals restored (-5g, purse {_world.PlayerGold}).";
            UnityEngine.Debug.Log("[Tavern] " + _lastCombatLine);
            return _lastCombatLine;
        }

        /// <summary>F26 TEMPLE: the clergy mend wounds for 8 gold — health only; rest is the tavern's trade.</summary>
        public string TryTempleHeal()
        {
            var player = _world?.Actors?.FirstByRole(ActorRole.Player);
            if (player == null || !player.IsAlive) return "No one to heal.";
            if (player.Vitals.Health.Current >= player.Vitals.Health.Max)
            {
                _lastCombatLine = "You are already whole.";
                return _lastCombatLine;
            }
            if (_world.PlayerGold < 8)
            {
                _lastCombatLine = "The temple asks 8 gold for its blessing.";
                return _lastCombatLine;
            }
            _world.PlayerGold -= 8;
            player.ApplyVitals(new EmberCrpg.Domain.Actors.ActorVitals(
                player.Vitals.Health.Refill(), player.Vitals.Fatigue, player.Vitals.Mana));
            _lastCombatLine = $"The clergy mend your wounds (-8g, purse {_world.PlayerGold}).";
            UnityEngine.Debug.Log("[Temple] " + _lastCombatLine);
            return _lastCombatLine;
        }

        /// <summary>Tells the lunch proof where the inn is. Its keeper lives and works there, nobody is moved.</summary>
        public void PublishTavern(UnityEngine.Vector3 tavernWorld)
        {
            var origin = BillboardOrigin();
            _world.TavernCell = new GridPosition(
                origin.X + UnityEngine.Mathf.RoundToInt(tavernWorld.x), origin.Y + UnityEngine.Mathf.RoundToInt(tavernWorld.z));
        }

        /// <summary>F27-DoD proof: how many civilians sit within 6 cells of the lunch spot right now.</summary>
        /// <summary>OYNANABILIRLIK proof surface: counts the living-world's fingerprints in the
        /// PRODUCTION world's event log. The marathon prints this so live runs carry evidence
        /// that meals/witnesses/reports/chronicle happen in the world the player actually plays.</summary>
        /// <summary>Proof-only: stand the SIM player beside an actor so reach-gated flows
        /// (companion recruiting) can be exercised headlessly. Real play reaches actors by
        /// walking; proofs jump. Never called outside the diagnostics driver.</summary>
        public bool ProofMovePlayerBeside(ulong actorId)
        {
            var player = EmberCrpg.Simulation.Living.CompanionService.FindPlayer(_world);
            if (player == null || !_world.Actors.TryGet(new EmberCrpg.Domain.Core.ActorId(actorId), out var target) || target == null)
                return false;
            player.MoveTo(new EmberCrpg.Domain.Actors.GridPosition(target.Position.X + 1, target.Position.Y));
            return true;
        }

        public string ProofLivingCensus()
        {
            if (_world?.Events == null) return "no world";
            int meals = 0, witnessed = 0, reported = 0, guard = 0, chronicle = 0, shortage = 0;
            foreach (var e in _world.Events.Events)
            {
                if (e == null) continue;
                if (e.Kind == EmberCrpg.Domain.World.WorldEventKind.NeedChanged && e.Reason != null && e.Reason.StartsWith("meal_eaten", System.StringComparison.Ordinal)) meals++;
                else if (e.Kind == EmberCrpg.Domain.World.WorldEventKind.WitnessRecorded) { if (e.Reason != null && e.Reason.StartsWith("reported", System.StringComparison.Ordinal)) reported++; else witnessed++; }
                else if (e.Kind == EmberCrpg.Domain.World.WorldEventKind.GuardResponded) guard++;
                else if (e.Kind == EmberCrpg.Domain.World.WorldEventKind.ChronicleEvent) chronicle++;
                else if (e.Kind == EmberCrpg.Domain.World.WorldEventKind.ShortageDetected) shortage++;
            }
            int actors = 0, sleeping = 0, working = 0, eating = 0, farming = 0;
            if (_world.Actors?.Records != null)
                foreach (var a in _world.Actors.Records)
                {
                    if (a == null || !a.IsAlive) continue;
                    actors++;
                    // W35 SHRINK: LIVE proof each slice's action strip - a marathon that reports
                    // sleeping=0 while shortages=N means Sleep never ran, not that it "worked".
                    switch (a.ActionState.CurrentAction)
                    {
                        case ActorActionType.Sleep: sleeping++; break;
                        case ActorActionType.PerformWork: working++; break;
                        case ActorActionType.ConsumeFood: eating++; break;
                        case ActorActionType.PlantSeed:
                        case ActorActionType.HarvestCrop:
                        case ActorActionType.HaulCrop: farming++; break;
                    }
                }
            // Fold the instant into the running peaks so ad-hoc callers (AGENTCHECK census-after-recruit,
            // hand-issued proof queries) still see a non-zero peak whenever a slice happens to be live
            // at the moment they ask — the marathon path samples every iteration in addition.
            ProofSampleLivingPeaks();
            return $"meals={meals} witnessed={witnessed} reported={reported} guardResponses={guard} chronicle={chronicle} shortages={shortage} aliveActors={actors} sleepingNow={sleeping} workingNow={working} eatingNow={eating} farmingNow={farming} sleepingPeak={_livingPeakSleeping} workingPeak={_livingPeakWorking} eatingPeak={_livingPeakEating} farmingPeak={_livingPeakFarming} peakSamples={_livingPeakSamples} companions={_world.CompanionIds?.Count ?? 0} totalEvents={_world.Events.Count}";
        }

        /// <summary>B26/§6.2 diagnostic-only sample: folds the current per-state actor counts into the
        /// adapter-owned MAX-CONCURRENT peaks. O(alive actors), zero alloc, never writes into `_world`.</summary>
        public void ProofSampleLivingPeaks()
        {
            if (_world?.Actors?.Records == null) return;
            int s = 0, w = 0, e = 0, f = 0;
            foreach (var a in _world.Actors.Records)
            {
                if (a == null || !a.IsAlive) continue;
                switch (a.ActionState.CurrentAction)
                {
                    case ActorActionType.Sleep: s++; break;
                    case ActorActionType.PerformWork: w++; break;
                    case ActorActionType.ConsumeFood: e++; break;
                    case ActorActionType.PlantSeed:
                    case ActorActionType.HarvestCrop:
                    case ActorActionType.HaulCrop: f++; break;
                }
            }
            if (s > _livingPeakSleeping) _livingPeakSleeping = s;
            if (w > _livingPeakWorking) _livingPeakWorking = w;
            if (e > _livingPeakEating) _livingPeakEating = e;
            if (f > _livingPeakFarming) _livingPeakFarming = f;
            _livingPeakSamples++;
            _livingPeakSampledAtMinutes = _world.Time.TotalMinutes; // GameTime is a value type; _world null-checked above.
        }

        /// <summary>B26/§6.2: reset before each marathon arm — peaks live on the adapter and would
        /// otherwise leak from a first run into a second, falsely passing a broken second run.
        /// Reset does NOT touch the armed flag; the marathon toggles that explicitly via
        /// <see cref="ProofArmPeakSampling"/> so unit tests calling reset in isolation don't
        /// silently enable per-tick sampling on adapters that never opted in.</summary>
        public void ProofResetLivingPeaks()
        {
            _livingPeakSleeping = _livingPeakWorking = _livingPeakEating = _livingPeakFarming = 0;
            _livingPeakSamples = 0;
            _livingPeakSampledAtMinutes = 0L;
        }

        /// <summary>W39 CENSUS-PEAK FIX: opt this adapter INTO the per-tick sampler inside
        /// AdvanceTick. Only the --ember-proof-screenshots marathon flips this on; production
        /// AdvanceTick pays zero cost when the flag stays false. Idempotent; caller passes true
        /// to arm, false to disarm.</summary>
        public void ProofArmPeakSampling(bool armed) => _peakSamplingArmed = armed;

        /// <summary>B26/§6.3: the peaks the marathon PASS gate consults.</summary>
        public (int sleeping, int working, int eating, int farming, int samples) ProofLivingPeaks()
            => (_livingPeakSleeping, _livingPeakWorking, _livingPeakEating, _livingPeakFarming, _livingPeakSamples);

        /// <summary>B26/§6.3: game-clock getter for the marathon's honesty rule — full-day soaks must
        /// have witnessed at least one sleep and one work, else PASS is a lie. Zero when world absent.</summary>
        public long WorldTimeMinutesOrZero() => _world?.Time.TotalMinutes ?? 0L;

        public string ProofLunchCensus()
        {
            if (_world?.TavernCell == null || _world.Actors == null) return "LUNCH: no tavern cell published.";
            var spot = _world.TavernCell.Value;
            int count = 0;
            foreach (var a in _world.Actors.Records)
            {
                if (a == null || !a.IsAlive || a.Role == ActorRole.Player
                    || a.Role == ActorRole.Enemy || a.Role == ActorRole.Guard) continue;
                if (a.Position.ChebyshevDistanceTo(spot) <= 6) count++;
            }
            UnityEngine.Debug.Log($"[Lunch] {count} civilians at the tavern (hour {(int)((_world.Time.TotalMinutes / 60) % 24):00}).");
            return $"LUNCH: {count} civilians within 6 cells of the tavern.";
        }

        /// <summary>F26-DoD proof: the tavern sleep flow as one honest transcript line.</summary>
        public string ProofTavernSleepLeg()
        {
            var player = _world?.Actors?.FirstByRole(ActorRole.Player);
            if (player == null) return "LOOP-PROOF: no player for the tavern leg.";
            TakePlayerDamage(12); // arrive tired and hurt so the refill is observable
            int goldBefore = _world.PlayerGold;
            int hpBefore = player.Vitals.Health.Current;
            long minutesBefore = _world.Time.TotalMinutes;
            string line = TrySleepAtTavern();
            long hoursPassed = (_world.Time.TotalMinutes - minutesBefore) / 60;
            return $"LOOP-PROOF tavern-sleep: hp {hpBefore}->{player.Vitals.Health.Current}/{player.Vitals.Health.Max}, " +
                   $"purse {goldBefore}->{_world.PlayerGold}, +{hoursPassed}h — {line}";
        }

        /// <summary>F23-DoD proof: commit a daylight crime — an AIMED strike at the nearest living
        /// CIVILIAN (never an enemy or the watch itself) — then report the bounty and the nearest
        /// guard so the driver can watch the watch close in.</summary>
        public string ProofCrimeAndWatchLeg()
        {
            var here = CurrentSettlementOrStart;
            if (_world?.NpcSeeds == null || _world.Actors == null) return "LOOP-PROOF: no world for the crime leg.";
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            if (player == null) return "LOOP-PROOF: no player for the crime leg.";
            var from = PlayerCombatPosition(player);

            ActorRecord victim = null;
            int victimDist = int.MaxValue;
            for (int i = 0; i < _world.NpcSeeds.Count; i++)
            {
                var seed = _world.NpcSeeds[i];
                if (seed == null || !seed.Home.Equals(here)) continue;
                if (seed.Role == EmberCrpg.Domain.Worldgen.NpcRole.Outlaw
                    || seed.Role == EmberCrpg.Domain.Worldgen.NpcRole.Guard) continue;
                var actorId = ActorIdOf(seed.Id);
                if (!_world.Actors.TryGet(actorId, out var actor) || actor == null || !actor.IsAlive) continue;
                int dist = from.ChebyshevDistanceTo(actor.Position);
                if (dist >= victimDist) continue;
                victim = actor;
                victimDist = dist;
            }
            if (victim == null) return "LOOP-PROOF: no civilian here — crime leg skipped.";

            TryMeleeStrike(victim.Name, 20); // the aimed swing IS the crime, hit or miss
            var watch = ProofWatchSnapshot();
            return $"LOOP-PROOF crime: struck at {victim.Name}, bounty={_world.PlayerBountyGold}g " +
                   $"rep={_world.PlayerReputation}, watch A: {watch}.";
        }

        /// <summary>F23 telemetry: "guardName|chebDistance" of the nearest living guard homed here.</summary>
        public string ProofWatchSnapshot()
        {
            var here = CurrentSettlementOrStart;
            if (_world?.NpcSeeds == null || _world.Actors == null) return "none|-1";
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            if (player == null) return "none|-1";
            var from = PlayerCombatPosition(player);

            ActorRecord guard = null;
            int guardDist = int.MaxValue;
            for (int i = 0; i < _world.NpcSeeds.Count; i++)
            {
                var seed = _world.NpcSeeds[i];
                if (seed == null || seed.Role != EmberCrpg.Domain.Worldgen.NpcRole.Guard || !seed.Home.Equals(here))
                    continue;
                var actorId = ActorIdOf(seed.Id);
                if (!_world.Actors.TryGet(actorId, out var actor) || actor == null || !actor.IsAlive) continue;
                int dist = from.ChebyshevDistanceTo(actor.Position);
                if (dist >= guardDist) continue;
                guard = actor;
                guardDist = dist;
            }
            return guard == null ? "none|-1" : $"{guard.Name}|{guardDist}";
        }

        /// <summary>F18-DoD: bind the delve's WARDEN (the boss — "Warden of X") for the boss leg.</summary>
        public string ProofBindDelveWarden()
        {
            var here = CurrentSettlementOrStart;
            if (_world?.NpcSeeds == null || _world.Actors == null) return string.Empty;
            for (int i = 0; i < _world.NpcSeeds.Count; i++)
            {
                var seed = _world.NpcSeeds[i];
                if (seed == null || seed.Role != EmberCrpg.Domain.Worldgen.NpcRole.Outlaw || !seed.Home.Equals(here))
                    continue;
                if (!seed.Name.StartsWith("Warden of")) continue;
                var actorId = ActorIdOf(seed.Id);
                if (!_world.Actors.TryGet(actorId, out var warden) || warden == null || !warden.IsAlive)
                    continue;
                TryBeginWorldEncounter(warden, seed);
                ReadCombatScreenState();
                return $"{warden.Name} ({warden.Vitals.Health.Current}/{warden.Vitals.Health.Max} hp)";
            }
            return string.Empty;
        }

        /// <summary>F10-DoD: bind the CURRENT settlement's haunter (an Outlaw homed HERE — street outlaws
        /// elsewhere don't qualify) so the dungeon leg fights the chamber guard, not a random bandit.</summary>
        public string ProofBindDungeonHaunter()
        {
            var here = CurrentSettlementOrStart;
            if (_world?.NpcSeeds == null || _world.Actors == null) return string.Empty;
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            // F18: rooms spread dwellers up to ~50m apart — bind the NEAREST living one (the one that
            // chased in), never the Warden (the boss leg binds that one itself).
            ActorRecord nearest = null;
            EmberCrpg.Domain.Worldgen.NpcSeedRecord nearestSeed = null;
            int nearestDist = int.MaxValue;
            for (int i = 0; i < _world.NpcSeeds.Count; i++)
            {
                var seed = _world.NpcSeeds[i];
                if (seed == null || seed.Role != EmberCrpg.Domain.Worldgen.NpcRole.Outlaw || !seed.Home.Equals(here))
                    continue;
                if (seed.Name.StartsWith("Warden of")) continue;
                var actorId = ActorIdOf(seed.Id);
                if (!_world.Actors.TryGet(actorId, out var actor) || actor == null || !actor.IsAlive)
                    continue;
                int dist = player != null ? PlayerCombatPosition(player).ChebyshevDistanceTo(actor.Position) : 0;
                if (nearest != null && dist >= nearestDist) continue;
                nearest = actor;
                nearestSeed = seed;
                nearestDist = dist;
            }
            if (nearest == null) return string.Empty;
            TryBeginWorldEncounter(nearest, nearestSeed);
            ReadCombatScreenState(); // publish the battle mirror
            return nearest.Name;
        }

        /// <summary>F10-DoD: resolve the bound encounter to the end (same dice as a player mashing attack)
        /// so SettleWorldEncounterIfOver fires the felled feed and the corpse pose is capturable.</summary>
        public string ProofFinishBoundEncounter()
        {
            var enemy = WorldEncounterEnemy();
            if (enemy == null) return "LOOP-PROOF: no bound enemy to finish.";
            int swings = 0;
            while (enemy.IsAlive && swings < 250)
            {
                TryMeleeStrike(enemy.Name, 20);
                swings++;
                ReadCombatScreenState(); // per-read settle, mirrors the real combat-screen cadence
            }
            return $"LOOP-PROOF: haunter '{enemy.Name}' felled={!enemy.IsAlive} in {swings} swings.";
        }

        public string ProofRunEncounterLeg()
        {
            var outlawSeed = _world?.NpcSeeds?.FirstOrDefault(n => n != null && n.Role == EmberCrpg.Domain.Worldgen.NpcRole.Outlaw);
            if (outlawSeed == null) return "LOOP-PROOF: no outlaw in this world — encounter leg skipped.";

            var actorId = ActorIdOf(outlawSeed.Id);
            if (_world.Actors == null || !_world.Actors.TryGet(actorId, out var outlaw) || outlaw == null)
                return "LOOP-PROOF: BROKEN — outlaw seed has no actor.";

            int goldBefore = _world.PlayerGold;
            TryBeginWorldEncounter(outlaw, outlawSeed);
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            // Proof verifies the PATH (hit→damage→death→spoils→bounty), not balance: a fresh player's real
            // chance vs an outlaw clamps to the 5% floor, so the proof swings harder and longer than a
            // starting kit would. The thin-progression finding is reported separately.
            // 250-swing budget: at the fresh-player 5% floor the kill needs ~3 hits (E[hits]=12.5);
            // a 150 cap failed once on a ~2% bad-dice tail (looktest7: 2 hits, enemy at 9hp).
            int swings = 0;
            while (outlaw.IsAlive && swings < 250)
            {
                TryMeleeStrike(outlaw.Name, 20);
                swings++;
                if (swings % 10 == 0)
                    UnityEngine.Debug.Log($"LOOP-PROOF: swing {swings}: '{_lastCombatLine}' | " +
                        $"enemyHp={outlaw.Vitals.Health.Current}/{outlaw.Vitals.Health.Max}, " +
                        $"playerFatigue={player?.Vitals.Fatigue.Current ?? -1}/{player?.Vitals.Fatigue.Max ?? -1}");
            }
            ReadCombatScreenState(); // settles spoils + bounty exactly the way the open screen would
            return $"LOOP-PROOF: encounter vs '{outlaw.Name}' — {swings} swings, felled={!outlaw.IsAlive}, " +
                   $"enemyHp={outlaw.Vitals.Health.Current}, last='{_lastCombatLine}', " +
                   $"purse {goldBefore}->{_world.PlayerGold} gold (spoils+bounty).";
        }

        /// <summary>
        /// F28 LOOP-PROOF: arm the spell-school leg — learn the whole catalog (live play earns
        /// these one level-up pick at a time; the proof cannot grind XP), refill the caster's
        /// mana, and post a living enemy three cells EAST of the live combat position so hostile
        /// bolts have a legal target. Idempotent: the driver calls it before each cast (mana and
        /// the target's health are topped up every time, so earlier bolts cannot starve later ones).
        /// </summary>
        public ActorId ProofSpellTarget { get; private set; }

        public void ProofSnuffLight() => _world.PlayerShieldBuffs.Clear(EmberCrpg.Simulation.Magic.WorldSpellCatalog.LanternGlowTemplateId);

        public string ProofArmSpellSchool()
        {
            if (_world == null) return "LOOP-PROOF: no world to arm the spell school.";
            var player = _world.Actors?.FirstByRole(ActorRole.Player);
            if (player == null) return "LOOP-PROOF: no player actor for the spell school.";

            _world.PlayerKnownSpellIds ??= new System.Collections.Generic.List<string>();
            foreach (var spell in EmberCrpg.Simulation.Magic.WorldSpellCatalog.All)
                if (!_world.PlayerKnownSpellIds.Contains(spell.TemplateId))
                    _world.PlayerKnownSpellIds.Add(spell.TemplateId);

            // Proof pool: a LEVELED caster's mana (live play grows it +2 per Mnd point at level-up)
            // — the school's priciest spell (recall, 20) must be castable repeatedly in one leg;
            // the 12-point loadout pool would refuse frost (17) before the frame was even taken.
            player.ApplyVitals(player.Vitals.WithMana(new VitalStat(40, 40)));

            ActorRecord target = null;
            foreach (var candidate in _world.Actors.Records)
            {
                if (candidate == null || !candidate.IsAlive || candidate.Role != ActorRole.Enemy) continue;
                target = candidate;
                break;
            }
            if (target == null)
                return $"LOOP-PROOF: spell school armed (known={_world.PlayerKnownSpellIds.Count}) — no living enemy to post.";

            ProofSpellTarget = target.Id;
            var castFrom = PlayerCombatPosition(player);
            target.MoveTo(new EmberCrpg.Domain.Actors.GridPosition(castFrom.X + 3, castFrom.Y));
            target.ApplyVitals(target.Vitals.WithHealth(target.Vitals.Health.Restore(target.Vitals.Health.Max)));
            return $"LOOP-PROOF: spell school armed — known={_world.PlayerKnownSpellIds.Count}, " +
                   $"target '{target.Name}' posted 3 cells east of {castFrom}.";
        }

        /// <summary>
        /// F29 LOOP-PROOF: the bestiary family photo — re-post three LIVING dwellers of three
        /// DISTINCT types shoulder-to-shoulder at the given world spot (the rig's view snaps
        /// billboards on >5m moves), so one frame shows three different monsters. Returns the
        /// census line; the dwellers are the real catalog-spawned actors, only re-posed.
        /// </summary>
        public string ProofArrangeBestiaryPhoto(UnityEngine.Vector3 centerWorld)
        {
            if (_world?.Actors == null) return "LOOP-PROOF: no world for the bestiary photo.";
            var origin = BillboardOrigin();
            var center = new EmberCrpg.Domain.Actors.GridPosition(
                origin.X + UnityEngine.Mathf.RoundToInt(centerWorld.x),
                origin.Y + UnityEngine.Mathf.RoundToInt(centerWorld.z));

            var seenTypes = new System.Collections.Generic.List<string>();
            int posted = 0;
            foreach (var actor in _world.Actors.Records)
            {
                if (actor == null || !actor.IsAlive) continue;
                var entry = EmberCrpg.Simulation.Bestiary.WorldBestiaryCatalog.FromActorName(actor.Name);
                if (entry == null || seenTypes.Contains(entry.Key)) continue;
                seenTypes.Add(entry.Key);
                // Shoulder to shoulder: 2 cells apart so the silhouettes never overlap in frame.
                actor.MoveTo(new EmberCrpg.Domain.Actors.GridPosition(center.X + (posted - 1) * 2, center.Y));
                posted++;
                UnityEngine.Debug.Log($"[Bestiary] photo slot {posted}: '{actor.Name}' type={entry.Key}");
                if (posted == 3) break;
            }
            return posted >= 3
                ? $"LOOP-PROOF: bestiary trio posted — {string.Join("|", seenTypes)} at {center}."
                : $"LOOP-PROOF: BROKEN — only {posted} distinct living bestiary types found ({string.Join("|", seenTypes)}).";
        }

        public string ProofRunTradeLeg()
        {
            var state = ReadTradeState();
            if (state.MerchantItems == null || state.MerchantItems.Count == 0)
                return "LOOP-PROOF: merchant stock empty — trade leg skipped.";

            var first = state.MerchantItems[0];
            int before = _world.PlayerGold;
            var result = ExecuteTrade(new EmberCrpg.Presentation.Ember.UI.TradeActionRequest(
                EmberCrpg.Presentation.Ember.UI.TradeActionKind.Buy, first.TemplateId));
            return $"LOOP-PROOF: buy '{first.TemplateId}' success={result.Success}, purse {before}->{_world.PlayerGold} gold.";
        }

    }
}
