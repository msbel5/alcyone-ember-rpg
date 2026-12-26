using EmberCrpg.Domain.Core;
using UnityEngine;
using EmberCrpg.Domain.Configuration;
using EmberCrpg.Presentation.Ember.UI;
using EmberCrpg.Presentation.Ember.Adapters;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Unity.Cinemachine;
using EmberCrpg.Presentation.Ember.Inputs;
using EmberCrpg.Presentation.Ember.UI.InGame;
using EmberCrpg.Presentation.Ember.WorldDirector;

namespace EmberCrpg.Presentation.Ember.Interaction
{
    /// <summary>
    /// AAA Polished raycaster. Triggers Dialog and manages camera focus/damping/DOF.
    /// </summary>
    public sealed class EmberPlayerInteractRaycaster : MonoBehaviour
    {
        private float _interactDistance;

        private Transform _eye;
        private DialogBoxPanel _dialogPanel;
        private CinemachineCamera _vcam;
        private DepthOfField _dof;

        private void Awake()
        {
            var options = EmberRuntimeOptionsProvider.Current.Interaction;
            _interactDistance = options.InteractDistance;
            _eye = transform.Find("EyeCamera") ?? GetComponentInChildren<UnityEngine.Camera>()?.transform;
            _vcam = GetComponentInChildren<CinemachineCamera>(includeInactive: true);
            
            gameObject.layer = 2;
            foreach (Transform t in transform) t.gameObject.layer = 2;

            var volumes = Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
            foreach (var v in volumes)
            {
                if (v.isGlobal && v.sharedProfile != null && v.sharedProfile.TryGet<DepthOfField>(out var dof))
                {
                    _dof = dof;
                    break;
                }
            }
        }

        private void Update()
        {
            if (_eye == null) return;
            if (EmberCrpg.Presentation.Ember.Bootstrap.EmberWorldHost.IsModalOpen())
            {
                Prompt = Hint = string.Empty;
                HasMore = false;
                UpdateDofFocus();
                return;
            }
            else
            {
                if (_dof != null) _dof.active = false;
            }

            bool pressed = EmberInput.Interact, more = EmberInput.Pressed("ways");
            if (!pressed && !more && Time.time < _nextPromptAt) return;
            _nextPromptAt = Time.time + 0.1f;

            bool found = TryFindTarget(out var target);
            HasMore = found && target.Prop != null && target.Prop.HasMore;
            if (more && HasMore)
            {
                Prompt = Hint = string.Empty;
                target.Prop.ShowMore();
                return;
            }
            Hint = (found && target.Prop != null ? target.Prop.Obstacle : null) ?? string.Empty;
            found &= Hint.Length == 0;
            Prompt = found ? target.Describe() : string.Empty;
            if (!pressed || !found) return;
            Prompt = string.Empty;
            if (target.Person != null) OpenDialog(target.Person, target.Point);
            else if (target.Portal != null) target.Portal.Activate();
            else target.Prop.Use();
        }

        private void OnDisable()
        {
            Prompt = Hint = string.Empty;
            HasMore = false;
        }

        /// <summary>What the interact key would do right now, for example "Talk to Fraide"; empty for nothing.</summary>
        public static string Prompt { get; private set; } = string.Empty;
        /// <summary>Why it would do nothing with the thing at hand; empty when it would do something.</summary>
        public static string Hint { get; private set; } = string.Empty;
        /// <summary>The thing at hand has a page of other ways.</summary>
        public static bool HasMore { get; private set; }
        private float _nextPromptAt;

        private struct Target
        {
            public EmberInteractable Person;
            public EmberScenePortal Portal;
            public InteractProp Prop;
            public Vector3 Point;

            public string Describe()
                => Person != null ? (WouldFight(Person) ? "Fight " : "Talk to ") + Person.DisplayName
                    : Portal != null ? "Pass through" : Prop.Prompt;

            private static bool WouldFight(EmberInteractable person) => person.HasActorId
                && EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter && adapter.WouldFight(person.ActorId);
        }

        // One press, one target: what the crosshair is on, else the nearest person in front, else the prop in reach.
        private bool TryFindTarget(out Target target)
        {
            target = default;
            if (Physics.Raycast(_eye.position, _eye.forward, out var hit, _interactDistance, ~(1 << 2)))
            {
                target.Point = hit.point;
                target.Person = hit.collider.GetComponentInParent<EmberInteractable>();
                if (target.Person != null && UnderOneRoof(target.Person.transform.position)) return true;
                target.Portal = hit.collider.GetComponentInParent<EmberScenePortal>();
                if (target.Portal != null) return true;
                var aimed = hit.collider.GetComponentInParent<InteractProp>();
                if (aimed != null && aimed.CanBeAimedAt && aimed.InReach(transform.position) && (aimed.KnowsItsWalls || UnderOneRoof(aimed.transform.position)))
                {
                    target.Prop = aimed;
                    return true;
                }
            }

            // BUYER FIX (Daggerfall rule): a pixel-perfect crosshair is not the price of a conversation.
            // A person comes before a room service, so talking to an innkeeper never also buys a night's rest.
            target.Person = FindNearestInFront();
            if (target.Person != null)
            {
                target.Point = target.Person.transform.position;
                return true;
            }
            target.Prop = InteractProp.Nearest(transform.position, _eye.forward);
            return target.Prop != null;
        }

        // Somebody in a house is spoken to in the house, not through its open door.
        private bool UnderOneRoof(Vector3 person) => InteractProp.UnderOneRoof(transform.position, person);

        private EmberInteractable FindNearestInFront()
        {
            var candidates = Physics.OverlapSphere(_eye.position, _interactDistance, ~(1 << 2));
            EmberInteractable best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < candidates.Length; i++)
            {
                var interactable = candidates[i].GetComponentInParent<EmberInteractable>();
                if (interactable == null || !UnderOneRoof(interactable.transform.position)) continue;
                var to = interactable.transform.position - _eye.position;
                to.y = 0f;
                float dist = to.magnitude;
                var flatForward = _eye.forward; flatForward.y = 0f;
                if (Vector3.Angle(flatForward, to) > 60f) // behind or far off-axis: not intended
                {
                    if (dist > 0.6f) continue;
                    dist += 100f; // but somebody that close is all round the eye, if nobody stands in front
                }
                if (dist >= bestDist) continue;
                // Do not start conversations through a wall or another actor.
                if (Physics.Linecast(_eye.position, candidates[i].bounds.center, out var obstruction, ~(1 << 2))
                    && obstruction.collider.GetComponentInParent<EmberInteractable>() != interactable) continue;
                best = interactable;
                bestDist = dist;
            }
            return best;
        }

        private void UpdateDofFocus()
        {
            if (_dof == null) return;
            _dof.active = true;
            // Simple focus on a fixed distance or raycast hit
            _dof.focusDistance.Override(EmberRuntimeOptionsProvider.Current.Interaction.DofFocusDistance);
        }

        /// <summary>The person the player looks at, or empty.</summary>
        public ActorId Faced => FindNearestInFront() is { HasActorId: true } person ? person.ActorId : default;

        /// <summary>Begins a talk with somebody who was spoken to aloud, with what was said as the first question.</summary>
        public bool TalkTo(ActorId who, string words)
        {
            var target = System.Array.Find(FindObjectsByType<EmberInteractable>(FindObjectsSortMode.None), person => person.HasActorId && person.ActorId.Equals(who));
            if (target == null) return false;
            OpenDialog(target, target.transform.position);
            FindFirstObjectByType<InGameUiController>(FindObjectsInactive.Include)?.AskInTalk(words);
            return true;
        }

        private void OpenDialog(EmberInteractable target, Vector3 hitPoint)
        {
            if (_dialogPanel == null)
                _dialogPanel = FindFirstObjectByType<DialogBoxPanel>(FindObjectsInactive.Include);

            var inGameUi = FindFirstObjectByType<InGameUiController>(FindObjectsInactive.Include);
            if (_dialogPanel != null || inGameUi != null)
            {
                var commands = EmberDomainAdapterLocator.PlayerCommandSink;
                if (commands != null)
                {
                    // Route NPC dialogue to the redesigned in-game DialogView when the new UI controller is
                    // present (it owns the UI-Toolkit stage, frees the cursor + pauses, and polls the source for
                    // the async reply); fall through to the legacy DialogBoxPanel only if it is absent.
                    // TryInteract also opens a conversation. Bind once to avoid charging two greetings.
                    var routedSource = target.HasActorId
                        ? commands.GetDialogSource(target.ActorId)
                        : commands.GetDialogSource(target.DisplayName);
                    if (routedSource == null) return;
                    if (routedSource is DomainSimulationAdapter adapter)
                        adapter.BindInPersonDialogue(target.ActorId, transform, target.transform, _interactDistance);
                    if (inGameUi != null)
                    {
                        if (_dof != null)
                        {
                            float dist = Vector3.Distance(_eye.position, hitPoint);
                            _dof.focusDistance.Override(dist);
                            _dof.active = true;
                        }
                        inGameUi.OpenNpcDialog(routedSource, target.DisplayName,
                            (routedSource as IDialogSourcePortrait)?.GetPortraitName(),
                            target.transform);
                        return;
                    }

                    // DLG-01: prefer the STABLE-id resolution path when the interactable carries an
                    // actor id (set per-actor in the scene or by a runtime spawner). Only fall back to
                    // the brittle display-name lookup for legacy interactables with no id authored.
                    _dialogPanel.Source = routedSource;
                    _dialogPanel.gameObject.SetActive(true);

                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    
                    if (_dof != null)
                    {
                        float dist = Vector3.Distance(_eye.position, hitPoint);
                        _dof.focusDistance.Override(dist);
                        _dof.active = true;
                    }
                }
            }
        }
    }
}
