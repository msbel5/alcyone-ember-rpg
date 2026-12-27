using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Presentation.Ember.UI;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        // ----- IEmberHudReadModel -----
        public string HudText
        {
            get
            {
                var profile = _world.WorldProfile;
                // Anchor the player in the real generated world: name the settlement they started in.
                var town = PlaceInWords;
                // PERF ("oyun her tickte kasıyor" fix, part 1): the HUD binds every frame but this string only
                // changes per tick — rebuilding it (plus the settlement scan inside ResolvePlayerOverlandTile)
                // every frame was pure waste.
                if (_hudTextTick == _tick && _hudTextCache != null)
                    return _hudTextCache;
                _hudTextTick = _tick;

                var where = string.IsNullOrEmpty(town) ? string.Empty : $"   •   {town}";
                // F23: standing and trouble, both on the bar — rep (when it moved) and the watch's bounty.
                if (_world != null && _world.PlayerReputation != 0)
                    where += $"   •   Reputation {_world.PlayerReputation:+0;-0}";
                if (_world != null && _world.PlayerBountyGold > 0)
                    where += $"   •   BOUNTY {_world.PlayerBountyGold} gold";
                // V3: the party rides in the top bar — recruited names, comma-joined.
                if (_world?.CompanionIds != null && _world.CompanionIds.Count > 0)
                {
                    var names = new System.Collections.Generic.List<string>();
                    foreach (var id in _world.CompanionIds)
                        if (_world.Actors.TryGet(id, out var c) && c != null)
                            names.Add(c.Name);
                    if (names.Count > 0) where += $"   •   With {string.Join(", ", names)}";
                }
                var clockText = _world != null
                    ? $"   {_world.Time.Hour:00}:{_world.Time.Minute:00}"
                    : string.Empty;
                _hudTextCache = $"Day {EmberCrpg.Simulation.Quest.PaidWork.Today(_world)}{clockText}{where}";
                // The counters a developer wants and a player does not: development builds only.
                if (UnityEngine.Debug.isDebugBuild && profile != null)
                {
                    var tile = ResolvePlayerOverlandTile();
                    var population = GeneratedWorld != null ? GeneratedWorld.TotalPopulation : profile.TargetPopulation;
                    _hudTextCache += $"   |   tick {_tick}  tile {tile.X},{tile.Y}  pop {population:N0}  {profile.Style}/{profile.Genre}";
                }
                return _hudTextCache;
            }
        }

        /// <summary>The line the save list shows for this game.</summary>
        public string SaveCaption
        {
            get
            {
                var sheet = PlayerSheet;
                string who = $"{sheet.Name}, level {_world.PlayerLevel} {_world.PlayerClassName}".TrimEnd();
                string town = PlaceInWords;
                return string.IsNullOrEmpty(town) ? who : who + (_world?.OpenLand == null ? ", in " : ", ") + town;
            }
        }

        private string _hudTextCache;
        private int _hudTextTick = -1;

        public CombatHudState CombatHud
        {
            get
            {
                var player = _world.Actors.FirstByRole(ActorRole.Player);
                if (player == null) return new CombatHudState(0, 100, 0, 100, 0, 100, _lastCombatLine);
                var v = player.Vitals;
                return new CombatHudState(
                    v.Health.Current, v.Health.Max,
                    v.Fatigue.Current, v.Fatigue.Max,
                    v.Mana.Current, v.Mana.Max,
                    _lastCombatLine);
            }
        }

        public PlayerSheetState PlayerSheet
        {
            get
            {
                var player = _world.Actors?.FirstByRole(ActorRole.Player);
                if (player == null) return default;   // HasData = false → CharacterView keeps its mock defaults
                var s = player.Stats;
                return new PlayerSheetState(player.Name, s.Mig, s.Agi, s.End, s.Mnd, s.Ins, s.Pre,
                    _world.PlayerClassName, _world.PlayerLevel, _world.PlayerXp,
                    EmberCrpg.Simulation.World.PlayerLevelUpService.XpForNextLevel(_world.PlayerLevel),
                    _world.PlayerProfile, player.Accuracy, player.Dodge, player.Armor, player.BaseDamage, _world.PlayerGold);
            }
        }

    }
}
