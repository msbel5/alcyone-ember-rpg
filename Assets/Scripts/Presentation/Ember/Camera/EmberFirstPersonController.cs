using UnityEngine;
using EmberCrpg.Presentation.Ember.Inputs;

namespace EmberCrpg.Presentation.Ember.Camera
{
    /// <summary>
    /// AAA Polished first-person controller.
    /// Implements: smoothed mouse look, WASD acceleration ramp, Sprint, and Frequency-modulated Headbob.
    /// Surface-aware footstep detection stub included.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class EmberFirstPersonController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float _baseSpeed = 4.5f;
        [SerializeField] private float _sprintMultiplier = 1.6f;
        [SerializeField] private float _accelTime = 0.15f;
        [SerializeField] private float _decelTime = 0.1f;
        [SerializeField] private float _gravity = -20f;
        [SerializeField] private float _jumpForce = 7f;

        [Header("Look")]
        [SerializeField] private float _mouseSensitivity = 2.0f; // ~2.0 feels right; 4.5 was too high
        private const float MaxMouseSensitivity = 2.0f; // cap: the 10 scenes baked an over-high 4.5
        [SerializeField] private float _lookSmoothing = 0.02f; // Reduced from 0.05 for snappier feel
        [SerializeField] private float _pitchMinDegrees = -85f;
        [SerializeField] private float _pitchMaxDegrees = 85f;

        [Header("Headbob")]
        [SerializeField] private float _bobFrequency = 1.1f;
        [SerializeField] private float _bobVerticalAmplitude = 0.015f;
        [SerializeField] private float _bobHorizontalAmplitude = 0.008f;

        [Header("Footsteps")]
        [SerializeField] private float _footstepDistance = 2.2f;
        private float _distanceTravelled;


        private Transform _eye;
        private CharacterController _controller;
        
        // State
        private float _yawDegrees;
        private float _pitchDegrees;
        private float _verticalVelocity;
        private bool _captureCursor = true;
        private bool _resumeLook = true;
        
        // Smoothing
        private Vector2 _pendingLook; // degrees the mouse asked for that the view has not turned yet
        private Vector3 _currentMoveVelocity;
        private Vector3 _moveVelocityDamp;
        
        // Bobbing
        private float _bobTimer;
        private Vector3 _eyeBaseLocalPos;
        
        private UnityEngine.Camera _cam;
        private float _baseFov;
        private float _fovVelocity;


        private void Awake()
        {
            _eye = transform.Find("EyeCamera") ?? GetComponentInChildren<UnityEngine.Camera>()?.transform;
            if (_eye != null) 
            {
                _eyeBaseLocalPos = _eye.localPosition;
                _cam = _eye.GetComponent<UnityEngine.Camera>();
                if (_cam != null) _baseFov = _cam.fieldOfView;
            }
            _controller = GetComponent<CharacterController>();
            _yawDegrees = transform.eulerAngles.y;
        }

        private void OnEnable()
        {
            if (_captureCursor)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (_eye == null) _eye = transform.Find("EyeCamera") ?? GetComponentInChildren<UnityEngine.Camera>()?.transform;
        }

        private void OnApplicationFocus(bool focused)
        {
            SuspendControls();
        }

        private void SuspendControls()
        {
            _pendingLook = Vector2.zero;
            _currentMoveVelocity = _moveVelocityDamp = Vector3.zero;
            _resumeLook = true;
        }

        private void Update()
        {
            if (!EmberInput.HasFocus || EmberCrpg.Presentation.Ember.Bootstrap.EmberWorldHost.IsModalOpen())
            {
                SuspendControls();
                return;
            }
            if (EmberInput.ToggleCursor) ToggleCursor();
            if (!_captureCursor) return;
            // Cursor warps on modal close and alt-tab can appear as huge mouse
            // deltas. Discard the recapture frame before accepting relative input.
            if (_resumeLook || !EmberInput.HasMouse)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                _resumeLook = false;
            }
            else ApplyLook();
            ApplyMove();
            ApplyHeadbob();
        }

        private void ApplyLook()
        {
            if (_eye == null) return;

            // The new input system supplies pixel deltas. Linear conversion keeps
            // equal mouse travel consistent across slow drags and fast flicks.
            float sensitivity = Mathf.Min(_mouseSensitivity, MaxMouseSensitivity)
                * EmberCrpg.Presentation.Ember.UI.Options.RuntimePlayerSettings.MouseSensitivity;
            _pendingLook += EmberInput.Look * (sensitivity * 0.1f);
            // Smoothing only spreads the turn over a few frames. Every pixel is spent exactly once, so the
            // same mouse travel turns the view by the same angle at any frame rate.
            Vector2 step = _pendingLook * (1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.001f, _lookSmoothing)));
            _pendingLook -= step;

            bool inverted = EmberCrpg.Presentation.Ember.UI.Options.RuntimePlayerSettings.InvertLook;
            _yawDegrees += step.x;
            _pitchDegrees = Mathf.Clamp(_pitchDegrees - (inverted ? -step.y : step.y), _pitchMinDegrees, _pitchMaxDegrees);

            transform.rotation = Quaternion.Euler(0f, _yawDegrees, 0f);
            _eye.localRotation = Quaternion.Euler(_pitchDegrees, 0f, 0f);
        }

        private const float SittingLower = 0.55f;
        private System.Action _gotUp;
        private Vector3 _stoodAt;

        /// <summary>The body goes to the seat and the eye sinks. The first step gets it up again.</summary>
        public void SitDown(Vector3 seat, System.Action gotUp)
        {
            _stoodAt = transform.position;
            _gotUp = gotUp;
            _currentMoveVelocity = _moveVelocityDamp = Vector3.zero;
            _controller.enabled = false;
            transform.position = seat;
            _eyeBaseLocalPos += Vector3.down * SittingLower;
        }

        public bool IsSitting => _gotUp != null;

        public void StandUp()
        {
            if (!IsSitting) return;
            _gotUp = null;
            transform.position = _stoodAt;
            _controller.enabled = true;
            _eyeBaseLocalPos += Vector3.up * SittingLower;
        }

        private void ApplyMove()
        {
            float horizontal = EmberInput.Move.x;
            float vertical = EmberInput.Move.y;
            if (IsSitting)
            {
                if (EmberInput.Move.sqrMagnitude < 0.01f && !EmberInput.JumpKeyDown) return;
                var gotUp = _gotUp;
                StandUp();
                gotUp();
                return;
            }
            bool isSprinting = EmberInput.Sprint && vertical > 0.1f;

            Vector3 targetInput = (transform.forward * vertical + transform.right * horizontal).normalized;
            float targetSpeed = _baseSpeed * (isSprinting ? _sprintMultiplier : 1f);
            if (EmberCrpg.Presentation.Ember.WorldDirector.WorldCombatFeedbackFeed.WebSeconds > 0f)
                targetSpeed *= 0.5f;
            // Wind Step quickens the stride, on top of a sprint.
            if (EmberCrpg.Presentation.Ember.WorldDirector.RuntimeSpellFxMirror.HasteIsOn)
                targetSpeed *= 1.5f;
            
            if (targetInput.magnitude < 0.1f) targetSpeed = 0f;

            _currentMoveVelocity = Vector3.SmoothDamp(_currentMoveVelocity, targetInput * targetSpeed, ref _moveVelocityDamp, targetSpeed > 0.1f ? _accelTime : _decelTime);

            if (_controller.isGrounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -1f;
                if (EmberInput.JumpKeyDown)
                {
                    _verticalVelocity = _jumpForce;
                }
            }
            _verticalVelocity += _gravity * Time.deltaTime;

            Vector3 motion = _currentMoveVelocity;
            motion.y = _verticalVelocity;
            // Proof teleports disable the CharacterController; Move on a disabled controller logs a
            // warning per frame (595× in one lookaround) and does nothing — skip honestly instead.
            if (_controller.enabled)
            {
                bool stood = _controller.isGrounded && _verticalVelocity <= 0f;
                _controller.Move(motion * Time.deltaTime);
                // Down a stair the feet stay on it. Without this somebody who ran flew off its head and struck the ceiling with their own.
                float down = _controller.stepOffset + new Vector2(motion.x, motion.z).magnitude * Time.deltaTime;
                if (stood && !_controller.isGrounded && Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, down + 0.1f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    _controller.Move(Vector3.down * down);
            }
            
            // FOV Kick logic
            if (_cam != null)
            {
                float targetFov = isSprinting ? _baseFov * 1.15f : _baseFov;
                _cam.fieldOfView = Mathf.SmoothDamp(_cam.fieldOfView, targetFov, ref _fovVelocity, 0.2f);
            }

            // Footsteps stub
            if (_controller.isGrounded && _currentMoveVelocity.magnitude > 0.5f)
            {
                _distanceTravelled += _currentMoveVelocity.magnitude * Time.deltaTime;
                if (_distanceTravelled >= _footstepDistance)
                {
                    _distanceTravelled = 0f;
                    EmitFootstep();
                }
            }
        }

        private void EmitFootstep()
        {
            // Raycast down for surface detection stub
            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 2f))
            {
                // In P11 we will use hit.collider to determine surface type
                // Debug.Log($"Footstep on {hit.collider.name}");
            }
        }

        private void ApplyHeadbob()
        {
            if (_eye == null) return;

            float speed = _currentMoveVelocity.magnitude;
            if (!_controller.isGrounded || speed < 0.1f)
            {
                _bobTimer = 0f;
                _eye.localPosition = Vector3.Lerp(_eye.localPosition, _eyeBaseLocalPos, Time.deltaTime * 5f);
                return;
            }

            float multiplier = EmberInput.Sprint ? 1.2f : 1.0f;
            _bobTimer += Time.deltaTime * _bobFrequency * multiplier;

            float vBob = Mathf.Sin(_bobTimer * 2f * Mathf.PI) * _bobVerticalAmplitude * multiplier;
            float hBob = Mathf.Cos(_bobTimer * Mathf.PI) * _bobHorizontalAmplitude * multiplier;

            _eye.localPosition = _eyeBaseLocalPos + new Vector3(hBob, vBob, 0f);
        }

        public void SyncYaw(float yaw)
        {
            _yawDegrees = yaw;
            transform.rotation = Quaternion.Euler(0f, _yawDegrees, 0f);
        }

        private void ToggleCursor()
        {
            SuspendControls();
            _captureCursor = !_captureCursor;
            Cursor.lockState = _captureCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !_captureCursor;
        }
    }
}

