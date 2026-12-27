using EmberCrpg.Presentation.Ember.Adapters;
using EmberCrpg.Simulation.Magic;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>What the player's spells do to the scene. Light and haste last as long as the game says, so a load
    /// brings them back with the time they had left and a rest ends them.</summary>
    public static class RuntimeSpellFxMirror
    {
        public static bool LightIsOn => Works(WorldSpellCatalog.LanternGlowTemplateId);
        public static bool HasteIsOn => Works(WorldSpellCatalog.WindStepTemplateId);
        public static bool RecallRequested; // recall_gate moves the body once

        private static bool Works(string spellId)
            => EmberDomainAdapterLocator.Current is DomainSimulationAdapter adapter && adapter.SpellWorks(spellId);
    }

    /// <summary>
    /// F28: rig-side consumer — keeps a warm light alive while lantern_glow lasts, and snaps the
    /// rig to the recorded player spawn when recall_gate fires (the actor already moved in-world).
    /// Attached next to the audio director on the player rig.
    /// </summary>
    public sealed class RuntimeSpellFxView : MonoBehaviour
    {
        private GameObject _orb;

        private void Update()
        {
            bool lightOn = RuntimeSpellFxMirror.LightIsOn;
            if (lightOn && _orb == null)
            {
                // A flame without a lamp goes along at the right hand, where one just sees it.
                _orb = new GameObject("LanternGlowOrb");
                _orb.transform.SetParent(transform, worldPositionStays: false);
                _orb.transform.localPosition = new Vector3(0.5f, 1.32f, 1f);
                RuntimeLantern.On(_orb.transform);
                Debug.Log("[Spell] lantern glow orb lit.");
            }
            else if (!lightOn && _orb != null)
            {
                Destroy(_orb);
                _orb = null;
            }

            if (RuntimeSpellFxMirror.RecallRequested)
            {
                RuntimeSpellFxMirror.RecallRequested = false;
                var spawn = RuntimePlayerSpawn.Position;
                if (spawn != Vector3.zero)
                {
                    var cc = GetComponent<CharacterController>();
                    if (cc != null) cc.enabled = false;
                    transform.position = spawn + Vector3.up * 0.2f;
                    if (cc != null) cc.enabled = true;
                    Debug.Log("[Spell] recall gate: rig snapped to the settlement spawn.");
                }
            }
        }
    }
}
