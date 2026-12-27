using TMPro;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>
    /// PLAYTEST FIX ("npclerin ne yaptigi anlasilmiyor"): a small readable verb floating over a
    /// civilian billboard - "working", "eating", "resting" - fed per tick from the simulation via
    /// ActorViewState.Activity (ScheduleSystem truth, unlike the hour-guessing pose icons).
    /// Culled past 22 m so the street does not become a wall of words. Hidden by walls like the person below it,
    /// which a legacy TextMesh is not, and by the roof: a side room is lower than the word.
    /// </summary>
    public sealed class NpcActivityLabelView : MonoBehaviour
    {
        private const float VisibleMeters = 22f, High = 2.6f;
        private TextMeshPro _label;
        private Renderer _renderer;
        private float _nextCullCheck;

        public void Bind()
        {
            var go = new GameObject("ActivityLabel");
            go.transform.SetParent(transform, worldPositionStays: false);
            _label = go.AddComponent<TextMeshPro>();
            _label.rectTransform.pivot = new Vector2(0.5f, 0f);
            _label.rectTransform.sizeDelta = new Vector2(3f, 0.3f);
            go.transform.localPosition = new Vector3(0f, High, 0f);
            _label.fontSize = 1.7f; // tenths of a metre
            _label.alignment = TextAlignmentOptions.Bottom;
            _label.color = new Color(0.95f, 0.90f, 0.75f, 0.85f);
            _renderer = go.GetComponent<MeshRenderer>();
            // NO CameraFacingBillboard here: its convention points +Z at the camera, which
            // MIRRORS the glyphs ("idling" read "gnilbi" in the live playtest). We face
            // the camera ourselves below with the text-readable convention.
        }

        /// <summary>W32 DOC5 agentcheck: the ACTUAL text — render-layer truth, not the pushed value.</summary>
        public string RenderedText => _label != null ? _label.text : null;

        public void SetActivity(string activity)
        {
            if (_label != null && _label.text != (activity ?? string.Empty))
                _label.text = activity ?? string.Empty;
        }

        /// <summary>Whoever looks stands under the same roof, or both are in the open. What floats over a head asks this first.</summary>
        internal static bool InSight(Transform who)
            => UnityEngine.Camera.main is { } eye && Interaction.InteractProp.UnderOneRoof(eye.transform.position, who.position);

        private void Update()
        {
            var cam = UnityEngine.Camera.main; // fully qualified: an Ember.Camera namespace shadows the type
            if (cam == null || _label == null) return;
            // Readable-facing: +Z points AWAY from the camera so the glyphs are not mirrored.
            _label.transform.rotation =
                Quaternion.LookRotation(_label.transform.position - cam.transform.position);
            if (_renderer == null || Time.unscaledTime < _nextCullCheck) return;
            _nextCullCheck = Time.unscaledTime + 0.6f;
            // Under a low ceiling the word hangs lower, or it would be in the boards.
            float room = Physics.Raycast(transform.position + Vector3.up * 1.5f, Vector3.up, out var ceiling, 1.8f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? 1.5f + ceiling.distance - 0.34f : High;
            _label.transform.localPosition = new Vector3(0f, Mathf.Clamp(room, 2f, High), 0f);
            bool near = (cam.transform.position - transform.position).sqrMagnitude < VisibleMeters * VisibleMeters && InSight(transform);
            if (_renderer.enabled != near) _renderer.enabled = near;
        }
    }
}
