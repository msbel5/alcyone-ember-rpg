using System.Collections.Generic;
using System.Linq;
using EmberCrpg.Presentation.Ember.Views;
using UnityEngine;
using UnityEngine.Rendering;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// The shadow of a painted figure. Its picture turns with whoever looks at it, and a shadow that did the same would wander over
    /// the ground. So the outline of the picture stands there a second time, looks to the sun and is seen by the sun alone.
    /// </summary>
    public sealed class RuntimeFigureShadow : MonoBehaviour
    {
        private static readonly Dictionary<Sprite, Mesh> Outlines = new Dictionary<Sprite, Mesh>();

        private SpriteRenderer _picture;
        private BeastTurn _turn;
        private Sprite _of;
        private MeshFilter _outline;
        private MeshRenderer _drawn;

        public bool IsThrown => _drawn.enabled;

        internal static void Of(SpriteRenderer picture, Transform feet)
        {
            var shadow = new GameObject("Shadow").AddComponent<RuntimeFigureShadow>();
            shadow.transform.SetParent(feet, worldPositionStays: false);
            shadow._picture = picture;
            shadow._outline = shadow.gameObject.AddComponent<MeshFilter>();
            shadow._drawn = shadow.gameObject.AddComponent<MeshRenderer>();
            shadow._drawn.sharedMaterial = RuntimeMaterialPalette.Solid(Color.black);
            shadow._drawn.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            shadow._drawn.enabled = false;
        }

        private void LateUpdate()
        {
            if (_picture == null) return;
            var sun = RuntimeFigureLight.Sun;
            // Whoever lies down lies on theirs. A body in the round, where one stands for the picture, throws its own.
            bool thrown = _picture.enabled && sun != null && sun.isActiveAndEnabled && _picture.transform.up.y > 0.7f;
            var from = thrown ? -sun.transform.forward : default;
            from.y = 0f;
            if (thrown && _turn == null) _turn = _picture.GetComponent<BeastTurn>();
            var seen = !thrown ? null : _turn != null ? _turn.SeenFrom(from) ?? _picture.sprite : _picture.sprite;
            thrown &= seen != null && from.sqrMagnitude > 0.0001f;
            if (_drawn.enabled != thrown) _drawn.enabled = thrown;
            if (!thrown) return;
            if (_of != seen) _outline.sharedMesh = OutlineOf(_of = seen);
            transform.SetPositionAndRotation(_picture.transform.position, Quaternion.LookRotation(from));
            transform.localScale = _picture.transform.localScale;
        }

        private static Mesh OutlineOf(Sprite picture)
        {
            if (Outlines.TryGetValue(picture, out var known) && known != null) return known;
            var both = picture.triangles.Select(corner => (int)corner).ToArray(); // whichever way round, the sun sees one of them
            var mesh = new Mesh { name = picture.name + " outline", hideFlags = HideFlags.DontSave, vertices = picture.vertices.Select(spot => (Vector3)spot).ToArray(), triangles = both.Concat(both.Reverse()).ToArray() };
            return Outlines[picture] = mesh;
        }
    }

    /// <summary>The body the player never sees of themselves, for the sun alone. Without it the arm with the lamp threw the only
    /// shadow there was.</summary>
    public sealed class RuntimeOwnShadow : MonoBehaviour
    {
        private const float Hips = 0.88f, Stride = 1.5f, Swing = 26f;
        private readonly Transform[] _legs = new Transform[2];
        private GameObject _leftArm;
        private Vector3 _last;
        private float _gone, _stirs;

        private void Start()
        {
            var cloth = RuntimeMaterialPalette.Solid(Color.black);
            Transform Part(string name, Vector3 at, System.Action<RuntimeBoxBatch> shape)
            {
                var part = new GameObject(name).transform;
                part.SetParent(transform, worldPositionStays: false);
                part.localPosition = at;
                var batch = new RuntimeBoxBatch();
                shape(batch);
                foreach (var piece in batch.Build(part)) piece.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                return part;
            }
            Part("OwnTrunk", Vector3.zero, body => body.AddRound("OwnBody", Vector3.zero, cloth, 8, false, (0f, 0.78f), (0.17f, 0.8f), (0.19f, 0.95f), (0.16f, 1.12f), (0.2f, 1.38f), (0.19f, 1.46f), (0.09f, 1.52f), (0.085f, 1.57f), (0.125f, 1.65f), (0.13f, 1.74f), (0.09f, 1.83f), (0f, 1.87f)));
            for (int side = 0; side < 2; side++)
            {
                float hand = side == 0 ? -1f : 1f;
                _legs[side] = Part("OwnLeg", new Vector3(0.1f * hand, Hips, 0f), leg =>
                {
                    leg.AddBeam("OwnBody", Vector3.zero, new Vector3(0f, -Hips, 0f), 0.17f, 0.1f, cloth);
                    leg.AddBeam("OwnBody", new Vector3(0f, 0.04f - Hips, -0.05f), new Vector3(0f, 0.04f - Hips, 0.2f), 0.09f, 0.08f, cloth);
                });
                var arm = Part("OwnArm", new Vector3(0.21f * hand, 1.43f, 0f), limb => limb.AddBeam("OwnBody", Vector3.zero, new Vector3(0.05f * hand, -0.64f, 0.08f), 0.13f, 0.12f, cloth));
                if (side == 0) _leftArm = arm.gameObject;
            }
            _last = transform.position;
        }

        private void LateUpdate()
        {
            var way = transform.position - _last;
            way.y = 0f;
            _last = transform.position;
            float far = way.magnitude;
            if (far < 2f) _gone += far;
            _stirs = Mathf.MoveTowards(_stirs, far > 0.001f ? 1f : 0f, Time.deltaTime * 6f);
            float ahead = Mathf.Sin(_gone / Stride * Mathf.PI * 2f) * Swing * _stirs;
            _legs[0].localRotation = Quaternion.Euler(ahead, 0f, 0f);
            _legs[1].localRotation = Quaternion.Euler(-ahead, 0f, 0f);
            bool raised = TryGetComponent<RuntimeLanternView>(out var lamp) && lamp.IsHeld; // that arm is held out, and throws its own
            if (_leftArm.activeSelf == raised) _leftArm.SetActive(!raised);
        }
    }
}
