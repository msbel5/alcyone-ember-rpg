using EmberCrpg.Presentation.Ember.Views;
using EmberCrpg.Simulation.WorldDirector;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.WorldDirector
{
    /// <summary>
    /// Somebody who sleeps lies in their own bed, or on a mat they roll out where the plan has one. Only once the
    /// figure has come to the bedside; it gets up on the same side.
    /// </summary>
    public sealed class NightCurfewView : MonoBehaviour
    {
        /// <summary>Upper side of a made bed, over the floor the house stands on.</summary>
        public const float BedTop = 0.49f;
        private const float MatThickness = 0.05f;

        private ActorView _view;
        private SpriteRenderer _sprite;
        private Behaviour _facing;
        private Collider[] _bodies;
        private Vector3 _uprightPosition, _uprightScale;
        private Quaternion _uprightRotation;
        private GameObject _mat;
        private Berth _bed;

        /// <summary>The person lies in bed right now.</summary>
        public bool LiesDown => _bed != null;

        private void LateUpdate()
        {
            if (_view == null)
            {
                _view = GetComponent<ActorView>();
                _sprite = transform.Find("Billboard")?.GetComponent<SpriteRenderer>();
                if (_view == null || _sprite == null) return;
                _facing = _sprite.GetComponent<CameraFacingBillboard>();
                _bodies = GetComponentsInChildren<Collider>(true);
            }
            var bed = _view.HasArrived ? _view.Bed : null;
            if (bed == _bed || _view.HasFallen) return;
            if (_bed != null) GetUp();
            if (bed != null) LieDown(bed);
        }

        private void LieDown(Berth bed)
        {
            _bed = bed;
            _view.ExternalPoseOverride = true; // stops the bob and lean writers
            if (_facing != null) _facing.enabled = false;
            foreach (var body in _bodies) if (body != null) body.enabled = false;
            var board = _sprite.transform;
            (_uprightPosition, _uprightRotation, _uprightScale) = (board.localPosition, board.localRotation, board.localScale);
            float height = _sprite.sprite.bounds.size.y * board.localScale.y;
            board.localScale *= Mathf.Min(1f, (Berth.Length - 0.05f) / height); // a tall hat does not hang out of the bed
            var middle = new Vector3(bed.X, bed.IsBed ? bed.Beside.Floor * EmberCrpg.Simulation.WorldDirector.HouseStair.Storey + BedTop + 0.01f : transform.position.y + MatThickness + 0.01f, bed.Z);
            // On the back, head on the pillow: the builder leaves that end of the blanket bare.
            board.rotation = Quaternion.LookRotation(Vector3.down, bed.AlongX ? Vector3.left : Vector3.back);
            board.position = middle;
            board.position += middle - board.TransformPoint(_sprite.sprite.bounds.center);
            if (!bed.IsBed) RollOut(middle);
        }

        private void RollOut(Vector3 middle)
        {
            _mat = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _mat.name = "SleepingMat";
            Destroy(_mat.GetComponent<Collider>());
            _mat.transform.SetParent(transform, worldPositionStays: true);
            _mat.transform.position = middle - new Vector3(0f, MatThickness / 2f + 0.01f, 0f);
            _mat.transform.localScale = _bed.AlongX ? new Vector3(Berth.Length, MatThickness, Berth.Width) : new Vector3(Berth.Width, MatThickness, Berth.Length);
            _mat.GetComponent<MeshRenderer>().sharedMaterial = RuntimeMaterialPalette.Solid(new Color(0.36f, 0.33f, 0.24f));
        }

        private void GetUp()
        {
            _bed = null;
            if (_mat != null) Destroy(_mat);
            var board = _sprite.transform;
            (board.localPosition, board.localRotation, board.localScale) = (_uprightPosition, _uprightRotation, _uprightScale);
            if (_facing != null) _facing.enabled = true;
            foreach (var body in _bodies) if (body != null) body.enabled = true;
            _view.ExternalPoseOverride = false;
        }
    }
}
