using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Views
{
    /// <summary>
    /// Shows an animal from the side one stands on. It turns with the way it goes and steps while it moves. The pictures
    /// are made one after the other beside the game, the one that is needed first, and kept for every other of its kind.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BeastTurn : MonoBehaviour
    {
        private const float StepMetres = 0.28f;

        private static readonly Dictionary<(string Kind, int Side, int Pose, int Coat), Sprite> Made = new Dictionary<(string, int, int, int), Sprite>();
        private static readonly Dictionary<(string Kind, int Side, int Pose, int Coat), Task<(Color32[] Dots, int Width, int Height)>> Underway = new Dictionary<(string, int, int, int), Task<(Color32[], int, int)>>();

        private string _kind;
        private SpriteRenderer _renderer;
        private Vector3 _heading = Vector3.forward, _last;
        private float _gone;

        public static bool Knows(string kind) => BeastSculptor.Knows(kind);
        /// <summary>The way it looks.</summary>
        public Vector3 Heading => _heading;
        /// <summary>0 as all of its kind are drawn, or a coat of its own.</summary>
        public int Coat { get; set; }

        /// <param name="mover">The body whose way it follows. The picture itself always faces the player.</param>
        public static BeastTurn Attach(GameObject picture, string kind, Vector3 heading)
        {
            var turn = picture.AddComponent<BeastTurn>();
            turn._kind = kind;
            turn._renderer = picture.GetComponent<SpriteRenderer>();
            turn._heading = heading.sqrMagnitude > 0.01f ? heading.normalized : Vector3.forward;
            turn._last = picture.transform.position;
            turn.Show();
            return turn;
        }

        /// <summary>It looks that way until it moves again.</summary>
        public void LookTo(Vector3 heading)
        {
            heading.y = 0f;
            if (heading.sqrMagnitude > 0.0001f) _heading = heading.normalized;
        }

        private void Update()
        {
            var way = transform.position - _last;
            way.y = 0f;
            _last = transform.position;
            float far = way.magnitude;
            if (far > 0.0005f && far < 2f)
            {
                _heading = Vector3.Slerp(_heading, way / far, 0.25f).normalized;
                _gone += far;
            }
            Show();
        }

        private void Show()
        {
            var camera = UnityEngine.Camera.main;
            var sprite = SeenFrom(camera != null ? camera.transform.position - transform.position : Vector3.back);
            if (sprite != null && _renderer.sprite != sprite) _renderer.sprite = sprite;
        }

        /// <summary>Its picture for whoever stands that way from it, the player or the sun. Null while it is being made.</summary>
        internal Sprite SeenFrom(Vector3 way)
        {
            way.y = 0f;
            var left = -Vector3.Cross(Vector3.up, _heading);
            float angle = Mathf.Atan2(Vector3.Dot(way, left), Vector3.Dot(way, _heading));
            int side = (Mathf.RoundToInt(angle / (Mathf.PI * 2f) * BeastSculptor.Sides) + BeastSculptor.Sides) % BeastSculptor.Sides;
            return Picture(_kind, side, (int)(_gone / StepMetres) % BeastSculptor.Poses, Coat);
        }

        // Null while it is being made. Then whatever is there already stays.
        private static Sprite Picture(string kind, int side, int pose, int coat)
        {
            var key = (kind, side, pose, coat);
            if (Made.TryGetValue(key, out var sprite) && sprite != null) return sprite;
            TakeWhatIsDone(); // also what nobody asks for any more, or it would keep the others waiting for ever
            if (Made.TryGetValue(key, out sprite) && sprite != null) return sprite;
            if (Underway.Count < 2 && !Underway.ContainsKey(key)) // two at a time leave the game its cores
                Underway.Add(key, Task.Run(() => (BeastSculptor.Look(kind, side, pose, out int width, out int height, coat), width, height)));
            return Made.TryGetValue((kind, side, 1 - pose, coat), out var other) ? other : null;
        }

        // One of them in a picture of the game.
        private static void TakeWhatIsDone()
        {
            var key = default((string Kind, int Side, int Pose, int Coat));
            Task<(Color32[] Dots, int Width, int Height)> work = null;
            foreach (var row in Underway) if (row.Value.IsCompleted) { (key, work) = (row.Key, row.Value); break; }
            if (work == null) return;
            Underway.Remove(key);
            if (work.IsFaulted) throw work.Exception;
            var (kind, side, pose, coat) = key;
            var (dots, wide, high) = work.Result;
            var picture = new Texture2D(wide, high, TextureFormat.RGBA32, mipChain: true) { name = $"{kind} {side}/{pose}/{coat}", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            picture.SetPixels32(dots);
            var sprite = Sprite.Create(picture, new Rect(0f, 0f, wide, high), new Vector2(0.5f, BeastSculptor.FootOf(kind)), BeastSculptor.PixelsPerMetre(kind)); // its outline is its shadow, and read before the dots are gone
            picture.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            sprite.hideFlags = HideFlags.DontSave;
            Made[key] = sprite;
        }
    }
}
