using System;
using System.Linq;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Combat;
using EmberCrpg.Simulation.Living;
using EmberCrpg.Simulation.World;
using EmberCrpg.Simulation.Rng;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    /// <summary>
    /// The live fight. One resolver rolls every blow, whoever strikes, and one operation settles every death. The
    /// rules are in FoeRhythm, HostilePursuit and CombatActionResolver; here they meet the running clock.
    /// shortcut: one foe strikes at a time, only at the player, and the next steps in when it falls. Give each its
    /// own rhythm when a group is meant to be dangerous.
    /// </summary>
    public sealed partial class DomainSimulationAdapter
    {
        private const float HostileStepSeconds = 0.45f; // 2.2 m a second
        private const float PartyBlowSeconds = 2.4f; // as often as a common foe
        private const float LostInterestSeconds = 12f;
        private const int SwordReachCells = 3; // the ray has measured the metres, a body may lag a cell behind
        private const long SparedMinutes = 5;

        private static readonly CombatActionResolver Blows = new CombatActionResolver(new CombatHitRollService(), new CombatDamageService());
        private static readonly BodyPartHierarchy Body = new BodyPartHierarchy();
        private static readonly CompanionSystem Party = new CompanionSystem();

        private FoeRhythm _foeRhythm = new FoeRhythm();
        private GridPosition _leapsFrom, _landsAt, _aimedAt; // of the leap that has begun
        private bool _lostItsFooting, _leapsNext, _leapTold;
        private float _foeClock, _outOfReachFor, _nextHostileAiAt, _nextPartyBlowAt;
        private ActorId _shownFoeId; // whose health the HUD shows: the one struck last, else the one who fights back
        private ActorId _sparedId;
        private long _sparedUntil;

        // Session-local and never saved: a load starts it at zero, so one save loaded twice rolls the same.
        private uint _meleeStrikeSerial;

        /// <summary>The player holds a guard. Whoever reads the input sets it every frame.</summary>
        public bool PlayerGuards { get; set; }

        private static bool IsWarden(ActorId id) => Residents.IsGenerated(id) && DelveDwellers.IsWarden(Residents.PersonOf(id));

        // The end of the large world: it keeps to its room, and once half its strength is gone it wants room and leaps. It says so
        // when it begins, and nothing else about it changes.
        private bool IsTheLast(ActorRecord foe) => _delve != null && EmberCrpg.Simulation.Quest.LastWatch.IsAt(_world, CurrentSettlementKey) && IsWarden(foe.Id);
        private bool Leaps(ActorRecord foe) => foe.Vitals.Health.Current * 2 <= foe.Vitals.Health.Max && IsTheLast(foe);
        private bool IsItsGround(GridPosition cell) => _delve.IsInLast(BillboardOrigin(), cell);

        private bool NoLanding(GridPosition cell)
        {
            // Only the Warden is confined to the last chamber. Wolves can meet the party outdoors.
            if (IsWarden(_worldEncounterId) && (_delve == null || !IsItsGround(cell))) return true;
            foreach (var somebody in _world.Actors.Records)
                if (somebody.IsAlive && somebody.Role != ActorRole.Player && somebody.Position.Equals(cell)) return true;
            return false;
        }

        private bool FightIsOnAt(GridPosition player)
        {
            var foe = WorldEncounterEnemy();
            return foe != null && foe.IsAlive && foe.Position.ChebyshevDistanceTo(player) <= HostilePursuit.AggroCells;
        }

        internal void LeaveCombatScene()
        {
            EndEncounter();
            _foeClock = 0;
            _nextHostileAiAt = _nextPartyBlowAt = 0;
            PlayerGuards = false;
        }

        private void EndEncounter()
        {
            _worldEncounterId = default;
            _shownFoeId = default;
            _foeRhythm = new FoeRhythm();
            _lostItsFooting = _leapsNext = _leapTold = false;
            _outOfReachFor = 0f;
            WorldCombatFeedbackFeed.CalmDown();
            RuntimeBattleMirror.Active = false;
            RuntimeBattleMirror.BossActive = false;
        }

        /// <summary>
        /// Everyone hostile who lives here takes one step. Seeing the player is enough inside a lair. A town is
        /// guarded ground: a roaming outlaw does not start a fight there, only the watch follows someone who owes
        /// a fine. Coming close starts the fight without a key.
        /// </summary>
        public void TickHostileAi(float now)
        {
            if (now < _nextHostileAiAt) return;
            _nextHostileAiAt = now + HostileStepSeconds;
            if (_world?.NpcSeeds == null || _world.Actors == null) return;
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            if (player == null || !player.IsAlive) return;

            var at = PlayerCombatPosition(player);
            var nav = _world.NavView;
            var here = CurrentSettlementOrStart;
            bool abroad = _world.OpenLand != null;
            bool guardedGround = HostilePursuit.InTown(at.ChebyshevDistanceTo(BillboardOrigin()),
                _town?.Layout.GroundRadius ?? 0f, abroad);
            for (int i = 0; i < _world.NpcSeeds.Count; i++)
            {
                var seed = _world.NpcSeeds[i];
                if (seed == null || (abroad ? seed.Role != NpcRole.Outlaw : !seed.Home.Equals(here))) continue;
                if (!_world.Actors.TryGet(ActorIdOf(seed.Id), out var hostile) || !hostile.IsAlive || abroad && !IsNearInOpenLand(hostile) || !IsHostile(hostile, seed)) continue;

                bool bound = hostile.Id.Equals(_worldEncounterId);
                if (bound && _foeRhythm.DrawnBack) continue;
                bool guard = seed.Role == NpcRole.Guard;
                // A townsman can live and work in the same house. That does not make it a monster lair.
                bool pinned = !guard && _delve != null && hostile.Home.Equals(hostile.DayAnchor);
                bool hunts = bound
                    || (guard ? hostile.Position.ChebyshevDistanceTo(at) <= HostilePursuit.SightCells
                        : (pinned || !guardedGround) && HostilePursuit.Sees(nav, hostile.Position, at));
                int leash = !pinned ? HostilePursuit.Roams : IsWarden(hostile.Id) ? HostilePursuit.VaultCells : HostilePursuit.LairCells;
                if (bound && _lostItsFooting && _foeRhythm.Recovers) continue;
                var next = HostilePursuit.Next(nav, hostile, at, hunts, leash);
                if (IsTheLast(hostile) && !IsItsGround(next)) next = hostile.Position;
                if (!next.Equals(hostile.Position)) hostile.MoveTo(next);
                if (hunts && !bound && !FightIsOnAt(at) && HostilePursuit.Sees(nav, hostile.Position, at, HostilePursuit.AggroCells))
                    TryBeginWorldEncounter(hostile, seed);
            }
            if (abroad) RunFrom(at);
            TickParty(now, at);
            SettleTheWarden();
        }

        /// <summary>The foe the player is bound to strikes back in its own rhythm, without a pause and without a
        /// screen. A blow lands only on someone who still stands in reach when it comes down.</summary>
        public void TickWorldEncounter(float now)
        {
            float elapsed = Math.Max(0f, Math.Min(0.25f, now - _foeClock));
            _foeClock = now;
            var foe = WorldEncounterEnemy();
            var player = _world?.Actors?.FirstByRole(ActorRole.Player);
            if (foe == null || !foe.IsAlive || player == null || !player.IsAlive || _world.Events == null)
            {
                if (_foeRhythm.DrawnBack || _foeRhythm.WebSeconds > 0f) EndEncounter();
                return;
            }
            var species = FoeRhythm.MoveFor(ResolveGeneratedSpriteRole(foe));

            var at = PlayerCombatPosition(player);
            bool warden = IsWarden(foe.Id);
            bool inReach = HostilePursuit.InReach(_world.NavView, foe.Position, at);
            bool leaps = Leaps(foe) || (!warden && species == FoeMove.Bite && foe.Vitals.Health.Max >= 20);
            bool webRange = species == FoeMove.Web && foe.Position.Floor == at.Floor &&
                foe.Position.ChebyshevDistanceTo(at) <= 4 && Sight.Clear(_world.NavView, foe.Position, at);
            var lands = foe.Position;
            bool leapsNow = leaps && (_leapsNext || !inReach) && FoeLeap.TryLine(_world.NavView, foe.Position, at, NoLanding, out lands);
            _outOfReachFor = inReach || leapsNow || webRange ? 0f : _outOfReachFor + elapsed;
            if (_outOfReachFor > LostInterestSeconds || foe.Position.ChebyshevDistanceTo(at) > HostilePursuit.SightCells)
            {
                EndEncounter();
                LogCombat($"You are clear of {foe.Name}.");
                return;
            }

            if (leaps && !_leapTold)
            {
                _leapTold = true;
                LogCombat($"{foe.Name} wants room now. It will rush you in a straight line. Get out of that line.");
            }
            bool crowded = foe.Position.ChebyshevDistanceTo(at) < FoeLeap.Roomy;
            if (leaps && _leapsNext && crowded && inReach && _foeRhythm.IsReadyIn(elapsed) && FoeLeap.TryBack(_world.NavView, foe.Position, at, NoLanding, out var back))
            {
                foe.MoveTo(back); // away with one bound, and the next one comes at the player
                _foeRhythm.Stumble(FoeLeap.Flight);
                WorldCombatFeedbackFeed.RaiseLeap(foe.Id.Value, SpotOf(back), FoeLeap.Flight);
                return;
            }
            var move = _foeRhythm.DrawnBack ? _foeRhythm.Move :
                leapsNow ? FoeMove.Leap : species;
            bool canCast = move == FoeMove.Web && webRange;
            var beat = _foeRhythm.Tick(elapsed, inReach || leapsNow || canCast, warden, move);
            WorldCombatFeedbackFeed.WebSeconds = _foeRhythm.WebSeconds;
            if (_foeRhythm.DrawnBack) WorldCombatFeedbackFeed.AdvanceWindup(_foeRhythm.Progress);
            switch (beat)
            {
                case FoeBeat.DrawsBack:
                    _lostItsFooting = false;
                    _aimedAt = at;
                    _landsAt = lands;
                    if (move == FoeMove.Web) _landsAt = at;
                    WorldCombatFeedbackFeed.RaiseWindup(foe.Id.Value, _foeRhythm.Move, player.Id.Value,
                        SpotOf(foe.Position), SpotOf(at), _foeRhythm.SecondsToContact);
                    if (_foeRhythm.Move != FoeMove.Leap) break;
                    _leapsFrom = foe.Position;
                    WorldCombatFeedbackFeed.RaiseCrouch(foe.Id.Value, SpotOf(_leapsFrom), SpotOf(lands), FoeLeap.Crouch + FoeLeap.Flight);
                    LogCombat($"{foe.Name} gathers itself for a rush.");
                    break;
                case FoeBeat.Springs:
                    WorldCombatFeedbackFeed.RaiseLeap(foe.Id.Value, SpotOf(_landsAt), FoeLeap.Flight);
                    break;
                case FoeBeat.Lands when _foeRhythm.Move == FoeMove.Web:
                    WorldCombatFeedbackFeed.RaiseEnemyStrike(foe.Id.Value);
                    if (canCast && at.Equals(_landsAt)) StrikePlayer(foe, player, foe.BaseDamage / 2);
                    else
                    {
                        WorldCombatFeedbackFeed.RaiseFoeBlow(Blow.OutOfReach);
                        LogCombat("The web misses you.");
                    }
                    break;
                case FoeBeat.Lands when _foeRhythm.Move == FoeMove.Leap:
                    WorldCombatFeedbackFeed.RaiseEnemyStrike(foe.Id.Value);
                    // Revalidate the same lane if a door shut or another fighter stepped into it.
                    if (!FoeLeap.TryLine(_world.NavView, _leapsFrom, _aimedAt, NoLanding, out var stillFree)
                        || !stillFree.Equals(_landsAt))
                    {
                        _leapsNext = false;
                        _lostItsFooting = true;
                        _foeRhythm.Stumble(FoeLeap.Stumble);
                        WorldCombatFeedbackFeed.RaiseFoeBlow(Blow.OutOfReach);
                        LogCombat($"{foe.Name} stops short of an obstruction.");
                        break;
                    }
                    foe.MoveTo(_landsAt);
                    _leapsNext = false;
                    if (FoeLeap.Catches(SpotOf(_leapsFrom), SpotOf(_landsAt), _bodyMetres ?? SpotOf(at)) && Sight.Clear(_world.NavView, _landsAt, at))
                    {
                        StrikePlayer(foe, player, foe.BaseDamage);
                        break;
                    }
                    _lostItsFooting = true;
                    _foeRhythm.Stumble(FoeLeap.Stumble);
                    WorldCombatFeedbackFeed.RaiseFoeBlow(Blow.OutOfReach);
                    LogCombat($"{foe.Name} rushes past you and loses its footing. Strike now.");
                    break;
                case FoeBeat.Lands:
                    WorldCombatFeedbackFeed.RaiseEnemyStrike(foe.Id.Value);
                    _leapsNext = true;
                    if (inReach && (_foeRhythm.Move != FoeMove.Touch || FoeRhythm.FacesTarget(foe.Position, _aimedAt, at)))
                        StrikePlayer(foe, player, foe.BaseDamage / 2);
                    else
                    {
                        WorldCombatFeedbackFeed.RaiseFoeBlow(Blow.OutOfReach);
                        LogCombat($"{foe.Name} strikes at nothing.");
                    }
                    break;
            }
        }

        // The middle of a cell, from the middle of the place, as the scene counts.
        private (float X, float Z) SpotOf(GridPosition cell) => (cell.X - BillboardOrigin().X, cell.Y - BillboardOrigin().Y);

        private void StrikePlayer(ActorRecord foe, ActorRecord player, int power)
        {
            var stance = PlayerGuards ? CombatDefenseIntent.Blocking : CombatDefenseIntent.None;
            int warded = 0;
            var blow = Blows.Resolve(Swing("enemy_swing"), foe, player, Math.Max(1, power), BlowRng(0x5EEDBEEFu),
                _world.Time, ResolveCombatSiteId(foe, player), _world.Events,
                defenderMitigation: damage =>
                {
                    int past = Math.Max(0, damage - RealtimeDamageService.GetDefenseMitigation(stance, player));
                    int left = AbsorbWithPlayerWard(past);
                    warded = past - left;
                    return left;
                },
                defenderGuard: RealtimeDamageService.GetDefenseArmorClass(stance, player), bodyParts: Body);

            var seen = blow.Blocked ? Blow.Blocked : !blow.Hit ? Blow.Miss
                : blow.Damage > 0 ? Blow.Hit : warded > 0 ? Blow.Warded : Blow.Blocked;
            WorldCombatFeedbackFeed.RaiseFoeBlow(seen, blow.Damage);
            if (seen == Blow.Hit && _foeRhythm.Move == FoeMove.Web)
            {
                _foeRhythm.Snare();
                WorldCombatFeedbackFeed.WebSeconds = _foeRhythm.WebSeconds;
                LogCombat($"The web hits for {blow.Damage}. Your stride is slowed for a moment.");
                return;
            }
            string line = $"{foe.Name} misses you.";
            if (seen == Blow.Hit) line = $"{foe.Name} hits your {BodyWord(blow.Part, "flesh")} for {blow.Damage}." + (warded > 0 ? $" Your ward takes {warded}." : "");
            else if (seen == Blow.Warded) line = $"Your ward takes all of {foe.Name}'s blow.";
            else if (seen == Blow.Blocked) line = PlayerGuards ? $"You catch {foe.Name}'s blow on your guard." : $"{foe.Name}'s blow glances off you.";
            LogCombat(line);
        }

        /// <summary>The sword reaches the one under the crosshair and nobody else. Someone who is no enemy is
        /// spared once: hurting them has to be meant.</summary>
        public bool StrikeAimed(ActorId aimed, int rawDamage)
        {
            var player = _world.Actors?.FirstByRole(ActorRole.Player);
            if (player == null || !player.IsAlive) return false;
            var at = PlayerCombatPosition(player);
            var foe = WorldEncounterEnemy();
            if (!_world.Actors.TryGet(aimed, out var target) || !target.IsAlive)
                return foe != null && foe.IsAlive ? Whiff(Blow.OutOfReach, $"{foe.Name} is out of reach.") : Whiff(Blow.Miss, "You swing at nothing.");
            if (!HostilePursuit.Sees(_world.NavView, at, target.Position, SwordReachCells))
                return Whiff(Blow.OutOfReach, $"{target.Name} is out of reach.");
            return !Spares(target, "Swing again to strike them anyway.") && Strike(player, target, rawDamage);
        }

        // One mercy for the blade and the spell: whoever was warned by one has been warned.
        private bool Spares(ActorRecord target, string again)
        {
            if (target.Role == ActorRole.Enemy || target.Id.Equals(_worldEncounterId)
                || (target.Id.Equals(_sparedId) && _world.Time.TotalMinutes <= _sparedUntil)) return false;
            _sparedId = target.Id;
            _sparedUntil = _world.Time.TotalMinutes + SparedMinutes;
            LogCombat($"{target.Name} is no enemy. {again}");
            return true;
        }

        private bool Whiff(Blow blow, string line)
        {
            WorldCombatFeedbackFeed.RaiseMyBlow(blow);
            LogCombat(line);
            return false;
        }

        private bool Strike(ActorRecord attacker, ActorRecord target, int rawDamage)
        {
            if (!target.IsAlive)
            {
                LogCombat($"{target.Name} is already down.");
                return false;
            }
            RaiseAHand(target);
            DrawInto(target);
            var weapon = EquippedWeapon();
            var blow = Blows.Resolve(Swing("melee_swing"), attacker, target, rawDamage / 2, BlowRng(0xE3B61EE7u), _world.Time,
                ResolveCombatSiteId(attacker, target), _world.Events,
                weapon?.AccuracyBonus ?? 0, weapon?.DamageBonus ?? 0, bodyParts: Body);
            string material = HitMaterialFor(target);
            if (blow.Damage > 0) WorldCombatFeedbackFeed.RaiseHit(target.Id.Value, material);
            WorldCombatFeedbackFeed.RaiseMyBlow(!blow.Hit ? Blow.Miss : blow.Damage > 0 ? Blow.Hit : Blow.Blocked, blow.Damage, target.Id.Value);
            string where = BodyWord(blow.Part, material);
            LogCombat(!blow.Hit ? $"You miss {target.Name}."
                : blow.Damage == 0 ? $"You hit {target.Name}, and the armour takes the whole blow." + WhatElse(target, weapon)
                : where == null ? $"You strike {target.Name} for {blow.Damage}."
                : $"You strike {target.Name} in the {where} for {blow.Damage}.");
            if (!target.IsAlive) FoeFell(target);
            JudgeBlow(target); // after the blow, because a dead victim tells nobody
            return blow.Hit;
        }

        private (ActorId Who, string What) _armourTold;

        // Only what is really open to the player now, and not again until something else is. How good the armour is, nobody can see.
        private string WhatElse(ActorRecord target, InventoryItem weapon)
        {
            string way = WayOut(target, weapon);
            if (_armourTold.Equals((target.Id, way))) return string.Empty;
            _armourTold = (target.Id, way);
            return way;
        }

        private string WayOut(ActorRecord target, InventoryItem weapon)
        {
            var better = _world.PlayerInventory?.Items.Where(item => item.EquipmentSlot == EquipmentSlot.Weapon && item.DamageBonus > (weapon?.DamageBonus ?? 0)).OrderByDescending(item => item.DamageBonus).FirstOrDefault();
            if (better != null) return $" The {better.DisplayName.ToLowerInvariant()} in your pack hits harder.";
            if (WantsFine(target) && _world.PlayerGold >= _world.PlayerBountyGold) return $" Talk to them: {_world.PlayerBountyGold} gold would still end this.";
            return " You can still get clear of them.";
        }

        /// <summary>Hurting an enemy starts the fight with it, unless one is already on. The HUD shows whom the
        /// player strikes, but the other one keeps its rhythm: changing targets must not call off a blow.</summary>
        private void DrawInto(ActorRecord target)
        {
            if (target.Role != ActorRole.Enemy) return;
            var player = _world.Actors.FirstByRole(ActorRole.Player);
            if (player != null && !target.Id.Equals(_worldEncounterId) && !FightIsOnAt(PlayerCombatPosition(player)))
                TryBeginWorldEncounter(target, SeedOf(target.Id));
            _shownFoeId = target.Id;
            _outOfReachFor = 0f;
        }

        /// <summary>
        /// Companions help once a fight is on, by the rule that already says whom they guard against: an enemy
        /// within two steps of the player or of themselves. They walk up to it and strike with the same dice.
        /// </summary>
        private void TickParty(float now, GridPosition at)
        {
            int count = _world.CompanionIds?.Count ?? 0;
            if (count == 0 || WorldEncounterEnemy()?.IsAlive != true) return;
            var nav = _world.NavView;
            bool strikes = now >= _nextPartyBlowAt;
            for (int i = 0; i < count; i++)
            {
                if (!_world.Actors.TryGet(_world.CompanionIds[i], out var friend) || !friend.IsAlive
                    || friend.Position.ChebyshevDistanceTo(at) > HostilePursuit.SightCells) continue;
                var threat = Party.FindGuardThreat(_world, at, friend.Position);
                if (threat == null || (!Sight.Clear(nav, at, threat.Position) && !Sight.Clear(nav, friend.Position, threat.Position))) continue;
                if (!HostilePursuit.InReach(nav, friend.Position, threat.Position))
                {
                    var step = MovementService.RouteToward(friend.Position, threat.Position, nav, 1);
                    if (step.Moved) friend.MoveTo(step.Position);
                    continue;
                }
                if (!strikes) continue;
                _nextPartyBlowAt = now + PartyBlowSeconds;
                var blow = Blows.Resolve(Swing("companion_swing"), friend, threat, Math.Max(1, friend.BaseDamage / 2),
                    BlowRng(0xC0A7A110u ^ (uint)friend.Id.Value), _world.Time, ResolveCombatSiteId(friend, threat), _world.Events, bodyParts: Body);
                if (blow.Damage == 0) continue;
                WorldCombatFeedbackFeed.RaiseHit(threat.Id.Value, HitMaterialFor(threat));
                LogCombat($"{friend.Name} strikes {threat.Name} for {blow.Damage}.");
                if (!threat.IsAlive) FoeFell(threat);
            }
        }

        /// <summary>The one way a death is settled, whoever struck last: the player's blade or spell, a companion,
        /// or the world itself while the fight was on.</summary>
        private void FoeFell(ActorRecord foe)
        {
            WorldCombatFeedbackFeed.RaiseFelled(foe.Id.Value);
            if (foe.Id.Equals(_worldEncounterId)) EndEncounter();
            if (foe.Role != ActorRole.Enemy || SeedOf(foe.Id) == null) return; // a crime pays nothing
            const int spoils = 25;
            _world.PlayerGold += spoils;
            GrantXp(40, "kill");
            LogCombat($"{foe.Name} falls. You take {spoils} gold in spoils.");
            UnityEngine.Debug.Log($"[Encounter] '{foe.Name}' felled, {spoils} gold.");
            CompleteWorldQuest(OutlawBountyQuestId, 50, "Bounty fulfilled"); // rides on any outlaw
            EmberCrpg.Simulation.Quest.PaidWork.Felled(_world, Residents.PersonOf(foe.Id));
            SettleTheWarden();
        }

        // Not only the player kills: a companion's errand ends inside the tick. The story moves on whoever struck
        // last. One that fell before the copper was read has risen by now (RaiseTheWarden).
        private void SettleTheWarden()
        {
            var here = CurrentSettlementOrStart;
            var id = ActorIdOf(DelveDwellers.At(here.Value, DelveDwellers.WardenSlot));
            if (_world.MainQuest == null || !_world.Actors.TryGet(id, out var warden) || warden.IsAlive
                || !_world.MainQuest.TryFellFinalWarden(here.Value, out var finaleLine)) return;
            RememberWithParty(EmberCrpg.Simulation.Quest.LastWatch.ForTheParty(_world.MainQuest));
            NarrateStory(_world.IsShortAdventure
                ? $"The Warden falls. {LostName} and the others climb the old stair home. Return to town."
                : EmberCrpg.Simulation.Quest.LastWatch.Closing(_world, FinalDelveName()), closing: !_world.IsShortAdventure);
            if (!_world.IsShortAdventure) RuntimeMainQuestMirror.FinaleRequested = true;
            UnityEngine.Debug.Log($"[MainQuest] FINAL: {finaleLine}");
        }

        // Whoever felled the player goes back to its post, or the player would wake beside it.
        private void SendDwellersHome()
        {
            var here = CurrentSettlementOrStart;
            foreach (var seed in _world.NpcSeeds)
                if (seed != null && seed.Role == NpcRole.Outlaw && seed.Home.Equals(here)
                    && _world.Actors.TryGet(ActorIdOf(seed.Id), out var dweller) && dweller.IsAlive && dweller.Home.Equals(dweller.DayAnchor))
                    dweller.MoveTo(dweller.Home);
        }

        private static CombatActionDef Swing(string id)
            => new CombatActionDef(new CombatActionId(id), 0, "accuracy_vs_dodge", "base_minus_armor", id);

        // The minute, the events so far and a serial: two blows in one minute differ, because a miss may leave no
        // event behind, and the same save rolls the same.
        private XorShiftRng BlowRng(uint salt)
        {
            _meleeStrikeSerial++;
            uint time = (uint)(_world.Time.TotalMinutes & 0xFFFFFFFFL);
            uint events = (uint)(_world.Events?.Events?.Count ?? 0);
            return new XorShiftRng(unchecked((time * 2654435761u) ^ (events * 1597334677u) ^ (_meleeStrikeSerial * 0x9E3779B9u) ^ salt));
        }

        // The dice know a human body. A beast has other limbs and a wisp has none.
        private static string BodyWord(BodyPart? part, string material)
        {
            if (part == null || material == "wail") return null;
            bool beast = material == "hide" || material == "chitin";
            switch (part.Value)
            {
                case BodyPart.Head: return "head";
                case BodyPart.Chest: return beast ? "flank" : "chest";
                case BodyPart.RightArm: return beast ? "foreleg" : "right arm";
                case BodyPart.LeftArm: return beast ? "foreleg" : "left arm";
                case BodyPart.Hands: return beast ? "foreleg" : "hand";
                case BodyPart.Legs: return beast ? "hind leg" : "leg";
                default: return beast ? "hind leg" : "foot";
            }
        }
    }
}
