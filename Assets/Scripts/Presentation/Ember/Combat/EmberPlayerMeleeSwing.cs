using System.Collections;
using UnityEngine;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Configuration;
using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Presentation.Ember.Bootstrap;
using EmberCrpg.Presentation.Ember.Inputs;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Combat;

namespace EmberCrpg.Presentation.Ember.Combat
{
    /// <summary>
    /// The sword in the player's hand: windup, impact, recovery, and a guard while the other button is held. It
    /// says who stands under the crosshair when the blade comes down. The rules decide what that does.
    /// </summary>
    public sealed class EmberPlayerMeleeSwing : MonoBehaviour
    {
        private static readonly CombatActionTimingProfile Timing = CombatActionTimingProfile.For(CombatActionKind.MeleeSwing);

        private Transform _eye;
        private EmberPlayerSpellCaster _spells;
        private bool _isSwinging;
        private int _focusedAtFrame;

        public bool IsSwinging => _isSwinging;

        private void Awake()
        {
            _eye = transform.Find("EyeCamera");
        }

        private void Start()
        {
            _spells = GetComponent<EmberPlayerSpellCaster>();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) _focusedAtFrame = Time.frameCount;
        }

        private void OnDisable()
        {
            _isSwinging = false; // the routine ends with the component
            Guard(false);
        }

        private void Update()
        {
            // LIVE BUG ('f tusuna basarsam konustugum insana saldiriyor'): every sibling
            // controller yields to the modal predicate - this one polled raw device state.
            bool free = EmberInput.HasFocus && !EmberWorldHost.IsModalOpen() && (_spells == null || !_spells.Busy); // one pair of hands
            // A click with a free cursor belongs to the HUD, and the one that brings the window back to nobody.
            bool mouse = free && EmberInput.HasMouse && Time.frameCount > _focusedAtFrame + 1;
            Guard(mouse && !_isSwinging && EmberInput.GuardHeld);
            if (!_isSwinging && ((mouse && EmberInput.AttackClick) || (free && EmberInput.MeleeSwing)))
                StartCoroutine(SwingRoutine());
        }

        private static void Guard(bool up)
        {
            if (EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter) adapter.PlayerGuards = up;
        }

        private IEnumerator SwingRoutine()
        {
            _isSwinging = true;
            // BUYER FEEL: the cut is HEARD on the attempt, not only on a landed hit.
            RuntimeAudioDirector.PlaySwing(_eye.position);

            float windup = (float)Timing.WindupSeconds;
            for (float t = 0f; t < windup; t += Time.deltaTime)
            {
                Roll(Mathf.Sin(t / windup * Mathf.PI) * 10f);
                yield return null;
            }
            Roll(0f);

            if (!EmberWorldHost.IsModalOpen() && Land()) StartCoroutine(PunchFov()); // BUYER FEEL: a landed hit kicks the lens
            yield return new WaitForSeconds((float)(Timing.ActiveSeconds + Timing.RecoverySeconds));
            _isSwinging = false;
        }

        // Only the roll: the head keeps turning with the mouse while the arm swings.
        private void Roll(float degrees)
        {
            var angles = _eye.localEulerAngles;
            _eye.localEulerAngles = new Vector3(angles.x, angles.y, degrees);
        }

        private bool Land()
        {
            var combat = EmberRuntimeOptionsProvider.Current.Combat;
            var aimed = Physics.Raycast(_eye.position, _eye.forward, out RaycastHit hit, combat.MeleeRange,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                ? hit.collider.GetComponentInParent<ActorView>() : null;
            // Authored scenes name their people instead of numbering them.
            if (aimed != null && !aimed.HasDomainActorId)
                return EmberDomainAdapterLocator.Current?.TryMeleeStrike(aimed.DomainActorKey, combat.MeleeRawDamage) == true;
            return EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter
                && adapter.StrikeAimed(aimed != null ? aimed.DomainActorId : default, combat.MeleeRawDamage);
        }

        // BUYER FEEL: -5 deg FOV for 0.14s on a landed strike - controller-independent impact.
        private IEnumerator PunchFov()
        {
            var cam = _eye != null ? _eye.GetComponent<UnityEngine.Camera>() : null;
            if (cam == null) yield break;
            float baseFov = cam.fieldOfView;
            float elapsed = 0f;
            const float duration = 0.14f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                cam.fieldOfView = baseFov - Mathf.Sin(Mathf.Clamp01(elapsed / duration) * Mathf.PI) * 5f;
                yield return null;
            }
            cam.fieldOfView = baseFov;
        }
    }
}
