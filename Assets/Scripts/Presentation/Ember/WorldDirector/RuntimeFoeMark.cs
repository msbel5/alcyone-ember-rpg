using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// The line a foe has chosen, on the floor for as long as one can still step out of it: from where it crouches to where it comes
    /// down, brighter the nearer that is. It shows what the rules have fixed and decides nothing. It counts the time of the game,
    /// so a pause holds it.
    /// </summary>
    public sealed class RuntimeFoeMark : MonoBehaviour
    {
        private const float Wide = EmberCrpg.Simulation.Combat.FoeLeap.Lane, Past = EmberCrpg.Simulation.Combat.FoeLeap.Past;
        private static readonly Color Warning = new Color(1f, 0.32f, 0.12f);
        private float _left, _whole;
        private Material _paint;

        /// <param name="ground">A spot on the floor both ends lie on.</param>
        public static void Show(Vector3 from, Vector3 to, float ground, float seconds)
        {
            var way = to - from;
            way.y = 0f;
            if (way.sqrMagnitude < 0.01f) return;
            var mark = new GameObject("FoeMark").AddComponent<RuntimeFoeMark>();
            mark._left = mark._whole = seconds;
            mark._paint = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave, renderQueue = 3100 };
            float length = way.magnitude + Past;
            mark.transform.SetPositionAndRotation(new Vector3(from.x, ground + 0.07f, from.z), Quaternion.LookRotation(way));
            // A pale field with two bright borders: it can be read without its colour.
            mark.Strip(new Vector3(0f, 0f, length / 2f), Wide, length, 0.3f);
            mark.Strip(new Vector3(-Wide / 2f, 0.005f, length / 2f), 0.09f, length, 1f);
            mark.Strip(new Vector3(Wide / 2f, 0.005f, length / 2f), 0.09f, length, 1f);
            mark.Strip(new Vector3(0f, 0.005f, length), Wide, 0.09f, 1f);
        }

        private void Strip(Vector3 at, float wide, float length, float strength)
        {
            var strip = new GameObject("Strip");
            strip.transform.SetParent(transform, worldPositionStays: false);
            strip.transform.localPosition = at;
            float x = wide / 2f, z = length / 2f;
            var colour = new Color(1f, 1f, 1f, strength);
            var mesh = new Mesh
            {
                hideFlags = HideFlags.DontSave,
                vertices = new[] { new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z) },
                colors = new[] { colour, colour, colour, colour },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            strip.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shown = strip.AddComponent<MeshRenderer>();
            shown.sharedMaterial = _paint;
            shown.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void Update()
        {
            _left -= Time.deltaTime;
            if (_left <= 0f || WorldCombatFeedbackFeed.WindupId == 0UL) // it has come down, or was called off
            {
                Destroy(gameObject);
                return;
            }
            _paint.color = new Color(Warning.r, Warning.g, Warning.b, Mathf.Lerp(0.85f, 0.35f, _left / _whole));
        }

        private void OnDestroy()
        {
            foreach (var strip in GetComponentsInChildren<MeshFilter>()) Destroy(strip.sharedMesh);
            Destroy(_paint);
        }
    }
}
