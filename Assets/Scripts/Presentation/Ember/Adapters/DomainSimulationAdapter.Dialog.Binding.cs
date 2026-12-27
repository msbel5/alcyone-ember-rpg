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
        internal EmberCrpg.Simulation.Forge.NpcLikeness SpeakerLikeness { get; private set; }

        public IDialogSource GetDialogSource(string actorName)
        {
            // Only a scene label has no id. Two people can share a name, so the game never guesses which one it is.
            var named = _world.Actors?.Records.Where(a => a != null
                && string.Equals(a.Name, actorName, System.StringComparison.Ordinal)).Take(2).ToList();
            if (named != null && named.Count > 1)
                return NobodyAnswers($"More than one {actorName} lives here. Step up to the one you mean.");
            if (named != null && named.Count == 1) return GetDialogSource(named[0].Id);

            var npc = SeedOfUnplaced(actorName);
            BeginConversation(default, npc != null ? npc.Id : default, actorName, npc);
            return this;
        }

        // ----- IPlayerCommandSink (DLG-01) -----
        public IDialogSource GetDialogSource(ActorId id)
        {
            // DLG-01: resolve by the stable ActorId rather than by display-name string.
            if (id.IsEmpty || _world.Actors == null || !_world.Actors.TryGet(id, out var actor) || actor == null)
            {
                UnityEngine.Debug.LogWarning(
                    $"DLG-01: GetDialogSource({id}) found no actor in WorldState.Actors; " +
                    "refusing to fall back to global world topics.");
                return NobodyAnswers("There is no one here to talk to.");
            }

            var npc = SeedOf(id); // an authored actor has none, and never borrows a namesake's

            // F2/encounters: an outlaw doesn't talk. A hostile binds a WORLD ENCOUNTER, and null tells the
            // caller that no conversation opens over the fight. A guard who wants a fine names it first.
            if (!WantsFine(actor) && TryBeginWorldEncounter(actor, npc))
                return null;

            BeginConversation(actor.Id, npc != null ? npc.Id : default, actor.Name, npc);
            return this;
        }

        // A lookup that missed must say so. It never drops the player into the shared topic menu.
        private IDialogSource NobodyAnswers(string line)
        {
            EndConversation();
            _suppressGlobalTopicFallback = true;
            _currentDialogLine = line;
            _currentPortrait = "portrait_npc_placeholder";
            return this;
        }

        // Told from the figure in the street, so that the painted face is the one the player walked up to.
        private EmberCrpg.Simulation.Forge.NpcLikeness LikenessOf(ActorId id)
        {
            if (id.IsEmpty || _world.WorldProfile == null || !_world.Actors.TryGet(id, out var person) || person == null) return null;
            var npc = ResolveNpcForActor(person);
            string role = ResolveGeneratedSpriteRole(person);
            int nature = _world.PlayerProfile?.PersonalitySeed ?? 0;
            return new EmberCrpg.Simulation.Forge.NpcLikeness(_world.WorldProfile, nature, person.Id.Value, role,
                EmberCrpg.Presentation.Ember.Views.EmberGeneratedActorSpawner.FigureOf(role,
                    EmberCrpg.Simulation.Forge.NpcLikeness.VisualSeed(_world.WorldProfile.Seed, nature, person.Id.Value)),
                npc == null ? null : LandOf(npc.Home));
        }

        private ActorRecord Speaker => !_activeDialogActorId.IsEmpty && _world.Actors != null
            && _world.Actors.TryGet(_activeDialogActorId, out var actor) ? actor : null;

        /// <summary>
        /// DLG-01/EMB-020/EMB-045: single funnel that binds the active speaker, portrait, and the
        /// per-actor topic set into the one <see cref="ConversationState"/> the dialog surface reads.
        /// When <paramref name="npc"/> is non-null the topics come from THEIR role + faction (not the
        /// global menu) and a persona greeting is fired; otherwise the shared world topics back the
        /// conversation. Both <see cref="GetDialogSource(string)"/> and
        /// <see cref="GetDialogSource(ActorId)"/> route through here so the two paths can never drift.
        /// </summary>
        private void BeginConversation(ActorId actorId, NpcId npcId, string actorName, NpcSeedRecord npc)
        {
            ClearInPersonDialogue();
            _conversationSerial++;   // a new conversation invalidates any in-flight reply from the previous one
            _suppressGlobalTopicFallback = false;
            _activeDialogActorId = actorId;
            _activeDialogNpcId = npcId;
            _activeDialogActor = actorName ?? string.Empty;
            _world.TalkingTo = actorId;
            _speakerHealth = Speaker?.Vitals.Health.Current ?? 0;
            BrokenOffBecause = AnswerNote = null;
            SpeakerLikeness = LikenessOf(actorId);
            _currentPortrait = SpeakerLikeness?.Key ?? ResolveConversationPortraitKey(npc, _activeDialogActor);
            _knownBeforeVisit = false;
            _oathOffered = false;
            _offer = null;
            _workOffer = null;

            // PLAYTEST FIX ("benimle tanistigini hatirlamiyor"): the first conversation is an event in this
            // person's life. The mark outlives the event, which a long history may push out.
            if (Speaker != null)
            {
                _world.NpcMemory ??= new EmberCrpg.Domain.Memory.NpcMemoryStore();
                var memory = _world.NpcMemory.GetOrCreate(actorId);
                _knownBeforeVisit = memory.HasDialogueSeen("met_player")
                    || memory.Events.Any(known => known.EventType == "met_player");
                memory.MarkDialogueSeen("met_player");
                if (!_knownBeforeVisit)
                    Remember("met_player", EmberCrpg.Simulation.Living.CompanionService.FindPlayer(_world)?.Name ?? "the traveller");
            }

            _conversation = new ConversationState(actorId, npcId, _activeDialogActor, _currentPortrait, null);
            _topicsStale = true;

            if (WantsFine(Speaker))
            {
                _currentDialogLine = DemandLine(); // the law speaks from the record, never from a model
                return;
            }

            if (OpenMatter is { } matter)
            {
                _currentDialogLine = matter.Says; // why they stand here, in words that are true
                return;
            }

            var shared = StoryGreeting();
            if (shared != null)
            {
                _currentDialogLine = shared; // what they went through together is told from the record as well
                return;
            }

            // BUG-DIALOG-EMPTY: a real sentence is there at once. The model may only replace it.
            _currentDialogLine = LocalGreeting(npc);
            GenerateGreeting(_activeDialogActor, npc);
        }

        // Bumped whenever the active conversation changes (begins or ends). Async greeting / topic-answer
        // replies capture this BEFORE their off-thread LLM call and discard their result if it changed — so a
        // late reply from a conversation the player already left can't overwrite the current line. This is the
        // other half of the Oracle bleed: even after EndConversation, an in-flight NPC answer would otherwise
        // still land in the Oracle's dialog ("then the previous NPC suddenly answers too").
        private int _conversationSerial;
        private bool _knownBeforeVisit;
        private UnityEngine.Transform _speakingPlayer;
        private UnityEngine.Transform _speakingActor;
        private int _speakingRange;
        private int _speakerHealth;

        /// <summary>Danger ended the talk: the window closes and says why.</summary>
        public string BrokenOffBecause { get; private set; }

        private void WatchOverTalk()
        {
            BrokenOffBecause ??= EmberCrpg.Simulation.Living.TalkRules.Interruption(_world, _speakerHealth);
            _speakerHealth = Speaker?.Vitals.Health.Current ?? 0;
        }

        // Resolve the actual, possibly re-positioned billboard relative to the FPS body.
        // The simulation player can be parked at the plaza while the camera walks elsewhere.
        internal void BindInPersonDialogue(ActorId targetId, UnityEngine.Transform player,
            UnityEngine.Transform target, float distance)
        {
            if (_activeDialogActorId.IsEmpty || (!targetId.IsEmpty && !targetId.Equals(_activeDialogActorId))) return;
            _speakingPlayer = player;
            _speakingActor = target;
            _speakingRange = UnityEngine.Mathf.CeilToInt(distance);
        }

        private void ClearInPersonDialogue()
        {
            _speakingPlayer = _speakingActor = null;
            _speakingRange = 0;
        }

        private GridPosition InPersonPlayerPosition(ActorRecord actor)
        {
            if (actor != null && actor.Id.Equals(_activeDialogActorId) && _speakingPlayer != null && _speakingActor != null)
            {
                var delta = _speakingPlayer.position - _speakingActor.position;
                return actor.Position.Translate(UnityEngine.Mathf.RoundToInt(delta.x), UnityEngine.Mathf.RoundToInt(delta.z));
            }
            return TryGetGuidancePlayerPosition(out var position) ? position : default;
        }

        private int InPersonReachCells(ActorRecord actor)
            => actor != null && actor.Id.Equals(_activeDialogActorId) && _speakingActor != null && _speakingPlayer != null
                ? _speakingRange : EmberCrpg.Simulation.Living.CompanionService.RecruitReachCells;

        /// <summary>
        /// Ends the active conversation so a later dialog context (e.g. the Oracle) cannot inherit this NPC's
        /// speaker, line, or topics — and bumps the serial so any in-flight async reply is dropped.
        /// </summary>
        public void EndConversation()
        {
            ClearInPersonDialogue();
            _knownBeforeVisit = false;
            _conversationSerial++;
            _conversation = ConversationState.None;
            _oathOffered = false; // a closed talk gives no word
            _offer = null;
            _workOffer = null;
            _activeDialogActor = string.Empty;
            _activeDialogActorId = default;
            _activeDialogNpcId = default;
            _world.TalkingTo = default;
            BrokenOffBecause = null;
            _currentDialogLine = string.Empty;
            SupersedeDialogRequest();
            _suppressGlobalTopicFallback = false;
        }

        private static string ResolveConversationPortraitKey(NpcSeedRecord npc, string actorName)
        {
            // Why: dialog portraits must stay on portrait-specific keys so the panel never reuses a world billboard body sprite.
            if (npc != null && !string.IsNullOrWhiteSpace(npc.PortraitAssetPath))
                return DialogPortraitKey.Normalize(npc.PortraitAssetPath);

            if (npc != null)
            {
                switch (npc.Role)
                {
                    case NpcRole.Merchant: return DialogPortraitKey.Normalize("merchant");
                    case NpcRole.Scholar: return DialogPortraitKey.Normalize("sage");
                    case NpcRole.Priest: return DialogPortraitKey.Normalize("sage");
                    case NpcRole.Guard: return DialogPortraitKey.Normalize("knight");
                    case NpcRole.Noble: return DialogPortraitKey.Normalize("knight");
                    case NpcRole.Outlaw: return DialogPortraitKey.Normalize("warrior");
                    case NpcRole.Artisan: return DialogPortraitKey.Normalize("blacksmith");
                    case NpcRole.Farmer: return DialogPortraitKey.Normalize("innkeeper");
                }
            }

            return DialogPortraitKey.Normalize(actorName);
        }

    }
}
