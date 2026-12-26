// EMB-010: DomainSimulationAdapter IEmberSaveBridge (partial-class split).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.Views;


namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        // ----- IEmberSaveBridge -----
        public string ExportStateJson()
        {
            // Codex review PR #195 (P2): rethrow so EmberSaveService can show
            // "Save partial: domain export failed." instead of swallowing.
            return _saveService.SaveToJson(_world);
        }

        /// <summary>The same, but only taken down. The text can be made of it later, on any thread.</summary>
        public System.Func<string> CaptureState() => _saveService.Capture(_world);

        public void RestoreStateJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            // ARCH-12: replace the restored state via an explicit, reflection-free CopyFrom on the
            // world itself (see WorldState.CopyFrom). The previous reflection field-walk silently
            // followed any field type/visibility change in this determinism-critical load path and hid
            // ref-aliasing bugs; CopyFrom is type-checked and a reflection coverage test guards that it
            // mirrors every public field.
            var restored = _saveService.LoadFromJson(json);
            if (restored == null) return;

            // PLAYTEST FIX ("olunce load edince M calismiyor"): saves do not persist the
            // overland map, and the loader maps data onto a FRESH factory world — CopyFrom
            // then clobbered the live session's overland with null, killing the world map
            // after every death->load. The session's overland survives the restore.
            // A warm reload may switch campaigns, even at the same seed. Only
            // retain a map belonging to the precise saved world and mode.
            var liveOverland = _world.IsShortAdventure == restored.IsShortAdventure
                && object.Equals(_world.WorldProfile, restored.WorldProfile)
                && (_world.TownFacts.Count > 0) == (restored.TownFacts.Count > 0)
                && _world.MainQuest.Delves.Count == restored.MainQuest.Delves.Count ? _world.Overland : null;
            _world.CopyFrom(restored);
            // Words of the world that was left behind must not land in this one.
            EndConversation();
            EndConsult();
            EndEncounter();
            Audio.SpeechDirector.StopConversationSpeech();
            _chosenTrader = default;
            _meleeStrikeSerial = 0;
            _sparedId = default;
            _storySerial++;
            _topicAskCounts.Clear();
            PlayerPortraitHandoff.Restore(_world.PlayerProfile?.PortraitPng);
            WorldDirector.RuntimeMainQuestMirror.FinaleRequested = false; // the last page of the story that was left
            _currentSettlement = default; // derive from the restored player's site
            _questGuidancePlayerPosition = null;
            _world.PlayerTrail.Clear();
            _billboardOriginResolved = false;
            if (_world.Overland == null && liveOverland != null)
                _world.Overland = liveOverland;

            // B02 ('cold Continue loses the world'): saves never persist the overland map -
            // it is a pure seed derivative. On a FRESH process liveOverland is null too, so
            // rebuild through the EXACT SeedWorld pipeline. MUST be the planet path +
            // Generate(GeneratedWorld, ...) overload: the uint overload takes the flat
            // worldgen route and yields a DIFFERENT map for the same seed (B28 interlock).
            if (_world.Overland == null && _world.WorldProfile != null)
            {
                var profile = _world.WorldProfile;
                var parameters = _world.IsShortAdventure
                    ? EmberCrpg.Simulation.Worldgen.WorldgenParameters.ForShortAdventure(profile.Style, profile.Genre)
                    : EmberCrpg.Simulation.Worldgen.WorldgenParameters.For(profile.Style, profile.Genre);
                var generated = EmberCrpg.Presentation.Ember.Worldgen.PlanetWorldService.GetOrGenerate(profile.Seed, parameters);
                GeneratedWorld = generated;
                StartingRegion = SelectStartingRegion(generated, profile.StartLocationKeyword);
                StartingSettlement = generated.StartFor(ParsePreferredSettlementSize(profile.StartLocationKeyword), profile.StartLocationKeyword);
                StartingFaction = SelectStartingFaction(generated, profile.PlayerCallingKeyword);
                var geo = generated.Geography;
                _world.Overland = EmberCrpg.Simulation.Overland.OverlandWorldgen.Generate(
                    generated,
                    new EmberCrpg.Domain.Overland.OverlandParameters(geo.Width, geo.Height),
                    _world.TownFacts.Count == 0 ? EmberCrpg.Domain.Overland.OverlandMap.OldRules : _world.OverlandRules > 0 ? _world.OverlandRules : EmberCrpg.Domain.Overland.OverlandMap.GrownTowns,
                    _world.MainQuest.Delves.Count > 0 ? _world.MainQuest.Delves : null);
                if (_world.TownFacts.Count > 0) _world.Overland.Remember(_world.TownFacts); // its towns stay as they were laid out, whatever this version would make of its past
                UnityEngine.Debug.Log("[Load] B02 overland rebuilt from profile seed=" + profile.Seed
                    + " settlements=" + (_world.Overland?.Settlements.Count ?? 0));
            }

            // EMB-013: the reflection copy above mirrors fields verbatim, so a corrupt/partial save
            // could leave a store or list null and crash the next tick. Re-establish the non-null
            // collection/store invariants explicitly before anything reads the restored world.
            _world.EnsureInvariants();
            // Before v3 one flag opened every guarded way in the world. It was earned at home, so it stays there.
            if (_world.GuardDoorAccessGranted)
            {
                _world.GuardDoorAccessGranted = false;
                if (!StartingSettlement.IsEmpty && !_world.MainQuest.WatchPassages.Contains(StartingSettlement.Value))
                    _world.MainQuest.WatchPassages.Add(StartingSettlement.Value);
            }
            EmberCrpg.Simulation.Living.TownWorkplaces.KeepOldPlans(_world);
            if (!EmberCrpg.Simulation.Overland.JourneyRules.IsSound(_world.Journey, _world.Overland)) _world.Journey = null; // the party stays where it was last seen
            MendTheStory();
            EmberCrpg.Simulation.Living.FamilyStores.MoveIn(_world);
            OpenTown();

            // DET-01: re-derive the composer's hourly/daily tick accumulators from the restored
            // world time (the single source of truth) so save/load is replay-equivalent on a COLD
            // load too — not just a same-session reload. ResetAnchor() alone preserved the in-memory
            // accumulators, which are 0 after a fresh process start, desyncing the composer's hourly
            // cadence (job assignment, schedule stepping, needs decay) and daily cadence (caravan
            // motion, plant growth, price drift) vs a continuous run. RebuildAccumulatorsFrom subsumes the anchor reset
            // (_lastTickIndex = -1) and re-aligns the cadence to absolute game time.
            _tickComposer.RebuildAccumulatorsFrom(_world.Time);
        }
    }
}
