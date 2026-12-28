// DomainSimulationAdapter — worldgen / character-creation / world-hydration (partial-class split, ARCH-02 structural / LOC).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using EmberCrpg.Data.Quests;
using EmberCrpg.Domain.Actors;
using EmberCrpg.Domain.AiDm;
using EmberCrpg.Domain.CharacterCreation;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Inventory;
using EmberCrpg.Domain.Narrative;
using EmberCrpg.Domain.Process;
using EmberCrpg.Domain.Quest;
using EmberCrpg.Domain.World;
using EmberCrpg.Domain.Worldgen;
using EmberCrpg.Presentation.Ember.Forge;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.Worldgen;

namespace EmberCrpg.Presentation.Ember.Adapters
{
    public sealed partial class DomainSimulationAdapter
    {
        public void SeedWorld(string mood, string calling, string startLocation, uint? worldSeed = null)
        {
            // Derive a deterministic uint seed from the three wizard strings
            // by FNV-1a-folding their concatenation. The same wizard inputs
            // therefore always produce the same world, which is what makes
            // "share your seed" a viable replay feature down the line.
            uint seed = worldSeed ?? FoldSeed(mood, calling, startLocation);
            // OYNANABILIRLIK: the runtime chronicle (RuntimeHistorySystem) seeds from RoomSeed;
            // the bootstrap's constant roomSeed:1 made every world's history identical.
            _world.RoomSeed = unchecked((int)seed);
            var style = ParseStyle(mood);
            var genre = ParseGenre(mood, calling, startLocation);
            var preferredSize = ParsePreferredSettlementSize(startLocation);
            var parameters = _world.IsShortAdventure
                ? EmberCrpg.Simulation.Worldgen.WorldgenParameters.ForShortAdventure(style, genre)
                : EmberCrpg.Simulation.Worldgen.WorldgenParameters.For(style, genre);

            // Spherical-planet worldgen (PRD_planetary_worldgen): the deterministic planet pipeline + the
            // PlanetToWorldMapper produce the SAME GeneratedWorld shape the rest of SeedWorld consumes. Cached
            // per seed in PlanetWorldContext so the char-creation reveal builds it once (streamed) and this
            // reuses it; falls through to a synchronous build (behind the loading screen) when not pre-cached.
            var generated = EmberCrpg.Presentation.Ember.Worldgen.PlanetWorldService.GetOrGenerate(
                seed,
                parameters);
            GeneratedWorld = generated;
            StartingRegion = SelectStartingRegion(generated, startLocation);
            StartingSettlement = generated.StartFor(preferredSize, startLocation);
            StartingFaction = SelectStartingFaction(generated, calling);
            _currentSettlement = default;
            _billboardOriginResolved = false; // re-resolve the billboard grid->world origin for this world's starting settlement (lazily, once its site is hydrated)

            _world.WorldProfile = new WorldProfile(
                style,
                genre,
                seed,
                parameters.TargetPopulation,
                parameters.RegionCount,
                parameters.FactionCount,
                parameters.HistoryYears,
                mood,
                calling,
                startLocation);
            // W1: project the deterministic open-world overland map (PRD_overland_map_v1) from the SAME
            // generated world (not a separate Default regen), so the map's settlements ARE the ones the
            // history simulated + NPCs are homed to (fixes the reveal/map settlement-count mismatch and the
            // starting-settlement resolution miss). OverlandWorldgen.Generate(GeneratedWorld, ...) projects.
            // Project the overland map at the GeneratedWorld's OWN geography dimensions. The planet mapper
            // builds a 128x64 grid (vs the flat worldgen's Default), and OverlandWorldgen requires the params to
            // match the geography it carries. Deriving from generated.Geography works for either worldgen source.
            var size = new EmberCrpg.Domain.Overland.OverlandParameters(generated.Geography.Width, generated.Geography.Height);
            if (!_world.IsShortAdventure)
            {
                (_world.MainQuest.Delves, _world.MainQuest.Ferries) = EmberCrpg.Simulation.Overland.DelveSites.Choose(generated, size, StartingSettlement, style);
                if (_world.MainQuest.Delves.Count < EmberCrpg.Simulation.Overland.DelveSites.Pieces)
                    throw new System.InvalidOperationException("This world has no room for its story round the first town. Begin with another seed.");
            }
            _world.Overland = EmberCrpg.Simulation.Overland.OverlandWorldgen.Generate(generated, size, EmberCrpg.Domain.Overland.OverlandMap.DryTowns, _world.IsShortAdventure ? null : _world.MainQuest.Delves);
            _world.Overland.Launch(_world.MainQuest.Ferries);
            _world.TownFacts = new System.Collections.Generic.List<EmberCrpg.Domain.Overland.TownFacts>(_world.Overland.Facts);
            HydrateGeneratedWorld(generated); // after the map: a town is laid out by the tile it stands on
            _tickComposer.RebuildAccumulatorsFrom(_world.Time); // a new day begins at midnight, as it does after a load

            UnityEngine.Debug.Log(
                $"Domain Seeded: seed={seed} style={style} genre={genre} mood='{mood}' calling='{calling}' start='{startLocation}' " +
                $"regions={generated.Regions.Count} settlements={generated.Settlements.Count} " +
                $"npcs={generated.Npcs.Count} pop={generated.TotalPopulation:N0} " +
                $"history={generated.History.Count} startingRegion={StartingRegion} startingSettlement={StartingSettlement} startingFaction={StartingFaction}");

            // F31: arm the three-act main-quest spine (intro narrative + final delve pin).
            ConfigureMainQuest();
        }

        public void ApplyCharacterCreation(string playerName, string classId, string birthsignId)
            => ApplyCharacterCreation(new EmberWorldGenIntent("", "", "", playerName, classId, birthsignId, null));

        public void ApplyCharacterCreation(EmberWorldGenIntent intent)
        {
            if (intent == null || _world.Actors == null || !_world.Actors.TryFirstByRole(ActorRole.Player, out var player) || player == null)
                return;

            _world.OpeningHistory = intent.OpeningHistory ?? System.Array.Empty<string>();
            var playerName = intent.PlayerName;
            var klass = CharacterCreationCatalog.GetClass(intent.CharacterClassId);
            var sign = CharacterCreationCatalog.GetBirthsign(intent.BirthsignId);
            var profile = new PlayerCreationProfile(klass.Id, sign.Id, intent.AlignmentId, intent.BackgroundId,
                intent.SkillIds, intent.AttributeRolls, intent.AnswerChoiceIds, intent.WorldSeed, intent.PortraitSeed,
                intent.PortraitJson, intent.PortraitPng);
            var stats = PlayerCreationProfile.StartingStats(klass, sign, profile.AttributeRolls);
            var vitals = new ActorVitals(
                new VitalStat(30 + stats.End / 2, 30 + stats.End / 2),
                new VitalStat(30 + stats.Mig / 2, 30 + stats.Mig / 2),
                new VitalStat(20 + stats.Mnd / 2, 20 + stats.Mnd / 2));

            var replacement = new ActorRecord(
                player.Id,
                string.IsNullOrWhiteSpace(playerName) ? player.Name : playerName.Trim(),
                ActorRole.Player,
                stats,
                vitals,
                player.Position,
                // PLAYTEST FIX ("siniflar anlamli degil"): combat numbers now come FROM the class
                // stats instead of copying the role defaults every class shared.
                accuracy: EmberCrpg.Simulation.World.ClassCombatProfileService.DeriveAccuracy(stats),
                dodge: EmberCrpg.Simulation.World.ClassCombatProfileService.DeriveDodge(stats),
                armor: EmberCrpg.Simulation.World.ClassCombatProfileService.DeriveArmor(stats),
                baseDamage: EmberCrpg.Simulation.World.ClassCombatProfileService.DeriveBaseDamage(stats),
                topicIds: player.TopicIds,
                jobPreferences: player.JobPreferences,
                scheduleState: player.ScheduleState,
                needs: player.Needs,
                mood: player.Mood,
                memory: player.Memory);
            _world.PlayerClassName = klass.Name; // persists through saves; the character sheet reads it back
            _world.PlayerProfile = profile;
            PlayerPortraitHandoff.Bind(_world);
            _world.ReplaceActorView(ActorRole.Player, replacement);
            _lastCombatLine = $"{replacement.Name} begins as {klass.Name} under {sign.Name}.";
        }

    }
}
