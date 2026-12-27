using UnityEngine;
using EmberCrpg.Domain.Core;
using EmberCrpg.Domain.Combat;
using EmberCrpg.Domain.Configuration;
using EmberCrpg.Domain.Magic;
using EmberCrpg.Presentation.Ember.Adapters;
using System.Collections;
using EmberCrpg.Presentation.Ember.Bootstrap;
using EmberCrpg.Presentation.Ember.Inputs;
using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Presentation.Ember.WorldDirector;
using EmberCrpg.Simulation.Combat;
using EmberCrpg.Simulation.Magic;

namespace EmberCrpg.Presentation.Ember.Combat
{
    /// <summary>
    /// The spell in the player's hands: they gather it, it leaves them, they recover. It says who stands under the
    /// crosshair when it leaves. Until then a right click or an opened screen calls it off and nothing is spent.
    /// </summary>
    public sealed class EmberPlayerSpellCaster : MonoBehaviour
    {
        private static readonly CombatActionTimingProfile Timing = CombatActionTimingProfile.For(CombatActionKind.Cast);
        private const float SeesMetres = 40f; // someone too far away is told apart from nobody at all
        private const float InHand = 0.16f, InFlight = 0.42f, OverOneself = 0.9f; // how wide the light is

        private Transform _eye;
        private Transform _bolt;
        private Material _boltMaterial;
        private Light _boltLight;
        private EmberPlayerMeleeSwing _sword;

        /// <summary>The hands gather a spell or recover from one.</summary>
        public bool Busy { get; private set; }

        private void Awake()
        {
            _eye = transform.Find("EyeCamera");

            // PLAYTEST FIX ("büyü çok ince bir çizgi/çapraz görünüyor"): the old vfx was a LineRenderer
            // fired along the view axis — edge-on it reads as a hair-thin cross. The bolt is now a
            // CAMERA-FACING glowing quad + its own point light, so it reads as a fireball from any angle.
            var bolt = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bolt.name = "SpellBolt";
            var boltCollider = bolt.GetComponent<Collider>();
            if (boltCollider != null) Destroy(boltCollider);
            // Build-safe shader resolution (the old "magenta after ~1 minute" lesson): Sprites/Default is
            // Always-Included; URP fallbacks keep a null shader from ever reaching the material.
            var boltShader = Shader.Find("Sprites/Default")
                             ?? Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Universal Render Pipeline/Unlit");
            _boltMaterial = new Material(boltShader) { mainTexture = RuntimeMaterialPalette.Round() };
            _boltMaterial.color = new Color(1f, 0.62f, 0.25f, 0.95f);
            bolt.GetComponent<MeshRenderer>().sharedMaterial = _boltMaterial;
            bolt.AddComponent<EmberCrpg.Presentation.Ember.Views.CameraFacingBillboard>();
            _boltLight = bolt.AddComponent<Light>();
            _boltLight.type = LightType.Point;
            _boltLight.color = new Color(1f, 0.55f, 0.2f);
            _boltLight.intensity = 2.4f;
            _boltLight.range = 6f;
            _boltLight.shadows = LightShadows.None;
            _boltLight.cullingMask = ~(1 << RuntimeLantern.HandLayer); // so close it would drown one's own hand
            _bolt = bolt.transform;
            bolt.SetActive(false);
        }

        private void Start()
        {
            _sword = GetComponent<EmberPlayerMeleeSwing>(); // added to the rig after this one
        }

        private void OnDisable()
        {
            Busy = false; // the routines end with the component
            if (_bolt != null) _bolt.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_bolt != null) Destroy(_bolt.gameObject);
        }

        private void Update()
        {
            // F28: the school is eight strong — keys 1-8. The dialog's own number picker and every typed
            // digit stay safe behind the modal check.
            if (Busy || !EmberInput.HasFocus || EmberWorldHost.IsModalOpen()) return;
            for (int i = 0; i < 8; i++)
            {
                if (!EmberInput.NumberKeyDown(i + 1)) continue;
                Cast(i);
                return;
            }
        }

        /// <summary>Begins the gesture, from a key or from the spellbook. What cannot succeed is refused at once.</summary>
        public void Cast(int slot)
        {
            if (Busy || (_sword != null && _sword.IsSwinging)) return;
            if (EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter && adapter.SpellIsReady(slot))
                StartCoroutine(CastRoutine(adapter, slot));
        }

        private IEnumerator CastRoutine(DomainSimulationAdapter adapter, int slot)
        {
            Busy = true;
            var spell = WorldSpellCatalog.Find(adapter.SpellSlots[slot]);
            RuntimeAudioDirector.PlaySpellGathers(_eye.position);
            Show(Tint(spell));
            float windup = (float)Timing.WindupSeconds;
            bool calledOff = false;
            for (float t = 0f; t < windup && !calledOff; t += Time.deltaTime)
            {
                _bolt.position = Hand();
                _bolt.localScale = Vector3.one * (InHand * t / windup);
                _boltLight.intensity = 1.2f * t / windup;
                yield return null;
                calledOff = !EmberInput.HasFocus || EmberWorldHost.IsModalOpen() || EmberInput.SecondaryClick;
            }

            if (calledOff) adapter.LogCombat($"You let {spell.DisplayName} go. Nothing is spent.");
            else if (Release(adapter, slot, spell, out var lands))
            {
                RuntimeAudioDirector.PlaySpellLeaves(_eye.position);
                yield return Fly(Tint(spell), lands);
            }
            _bolt.gameObject.SetActive(false);
            if (!calledOff) yield return new WaitForSeconds((float)(Timing.ActiveSeconds + Timing.RecoverySeconds));
            Busy = false;
        }

        // The rules act the moment the spell leaves the hand. The light only shows where it went.
        private bool Release(DomainSimulationAdapter adapter, int slot, SpellDefinition spell, out Vector3 lands)
        {
            float reach = spell.TargetKind == SpellTargetKind.CasterSelf ? 0f
                : spell.TargetKind == SpellTargetKind.Touch ? EmberRuntimeOptionsProvider.Current.Combat.MeleeRange : SeesMetres;
            lands = Hand();
            ActorId aimed = default;
            if (reach > 0f && Physics.Raycast(_eye.position, _eye.forward, out RaycastHit hit, reach,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var seen = hit.collider.GetComponentInParent<ActorView>();
                if (seen != null)
                {
                    aimed = seen.HasDomainActorId ? seen.DomainActorId : adapter.ActorNamed(seen.DomainActorKey);
                    lands = hit.point;
                }
            }
            return adapter.TryCastSpell(slot, aimed);
        }

        /// <summary>F28 proof hook: casts through the same rules at a named target and flies the tinted bolt, because
        /// the driver cannot press number keys. Returns whether the cast fired.</summary>
        public bool ProofCast(int slotIndex, ActorId target)
        {
            if (!(EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter)
                || !adapter.TryCastSpell(slotIndex, target) || _eye == null) return false;
            StopAllCoroutines();
            Busy = false;
            StartCoroutine(Fly(Tint(WorldSpellCatalog.Find(adapter.SpellSlots[slotIndex])), Hand() + _eye.forward * 8f));
            return true;
        }

        private Vector3 Hand() => _eye.position + _eye.forward * 0.6f - _eye.up * 0.15f;

        // F28: the bolt wears its school — flame orange / frost ice-blue / spark white-gold, healing green, the rest amber.
        private static Color Tint(SpellDefinition spell)
        {
            switch (spell.TemplateId)
            {
                case WorldSpellCatalog.FrostLanceTemplateId: return new Color(0.45f, 0.80f, 1f);
                case WorldSpellCatalog.SparkArcTemplateId: return new Color(1f, 0.95f, 0.55f);
                case WorldSpellCatalog.MendingTouchTemplateId: return new Color(0.55f, 0.95f, 0.60f);
                case WorldSpellCatalog.WindStepTemplateId: return new Color(0.75f, 0.95f, 0.95f);
                default: return new Color(1f, 0.58f, 0.22f); // the flame family
            }
        }

        private void Show(Color tint)
        {
            _boltMaterial.color = new Color(tint.r, tint.g, tint.b, 0.95f);
            _boltLight.color = tint;
            _bolt.position = Hand();
            _bolt.localScale = Vector3.zero;
            _bolt.gameObject.SetActive(true);
        }

        private IEnumerator Fly(Color tint, Vector3 to)
        {
            Show(tint);
            Vector3 from = Hand();
            bool stays = (to - from).sqrMagnitude < 0.01f; // for oneself: it spreads and is gone
            const float duration = 0.28f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                _bolt.position = Vector3.Lerp(from, to, t);
                _bolt.localScale = Vector3.one * Mathf.Lerp(InHand, stays ? OverOneself : InFlight, t);
                _boltLight.intensity = 2.4f * (1f - t * 0.6f);
                var c = _boltMaterial.color; c.a = stays ? 0.6f * (1f - t) : 0.95f * (1f - t * 0.4f); _boltMaterial.color = c;
                yield return null;
            }
            _bolt.gameObject.SetActive(false);
        }
    }
}
