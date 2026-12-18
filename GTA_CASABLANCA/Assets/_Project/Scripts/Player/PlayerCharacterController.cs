using UnityEngine;
using UnityEngine.InputSystem;

namespace GTA.Player
{
    /// <summary>
    /// Third-person on-foot controller (CharacterController + Input System). Camera-relative movement,
    /// walk by default / run with Sprint, jump, gravity, smooth turning. Drives the Animator
    /// (Speed, Grounded, VerticalSpeed). Waits for streamed ground under the spawn before applying gravity.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerCharacterController : MonoBehaviour, IPlayerCharacter
    {
        [Header("Input (Player map of InputSystem_Actions)")]
        [SerializeField] InputActionAsset actions;

        [Header("Movement")]
        [SerializeField] float walkSpeed = 1.7f;
        [SerializeField] float runSpeed = 5.2f;
        [SerializeField] float acceleration = 10f;
        [SerializeField] float turnSpeed = 720f;     // deg/s
        [SerializeField] float jumpHeight = 1.1f;
        [SerializeField] float gravity = -20f;
        [SerializeField] float airControl = 0.35f;

        [Header("References")]
        [SerializeField] Animator animator;
        [SerializeField] Transform cameraTransform;

        [Header("Spawn")]
        [SerializeField, Tooltip("Freeze until a collider exists under the player (sector still streaming).")] bool waitForGround = true;
        [SerializeField] LayerMask groundMask = ~0;

        CharacterController _cc;
        InputAction _move, _jump, _sprint;
        Vector3 _horizontalVelocity;
        float _verticalVelocity;
        bool _groundReady;
        bool _inputEnabled = true;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int VerticalSpeedId = Animator.StringToHash("VerticalSpeed");

        public Transform Transform => transform;
        public bool IsInVehicle { get; private set; }
        public bool IsGrounded => _cc != null && _cc.isGrounded;
        public float HorizontalSpeed => new Vector3(_cc.velocity.x, 0, _cc.velocity.z).magnitude;
        public bool GroundReady => _groundReady;

        /// <summary>Movement input override (tests, cutscenes, AI). Null = read the Input System.</summary>
        public Vector2? MoveOverride { get; set; }
        public bool SprintOverride { get; set; }
        /// <summary>World-space move direction override (AI, cutscenes, tests). Takes precedence over MoveOverride.</summary>
        public Vector3? MoveWorldOverride { get; set; }

        bool _jumpRequested;
        /// <summary>Queues a jump for the next grounded frame (tests, AI, cutscenes).</summary>
        public void RequestJump() => _jumpRequested = true;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (actions != null)
            {
                var map = actions.FindActionMap("Player", true);
                _move = map.FindAction("Move", true);
                _jump = map.FindAction("Jump", true);
                _sprint = map.FindAction("Sprint", true);
            }
            _groundReady = !waitForGround;
        }

        void OnEnable() { _move?.Enable(); _jump?.Enable(); _sprint?.Enable(); }
        void OnDisable() { _move?.Disable(); _jump?.Disable(); _sprint?.Disable(); }

        public void SetInputEnabled(bool enabled) => _inputEnabled = enabled;

        /// <summary>Sits the character in a vehicle seat: no collision, hidden model, follows the seat.</summary>
        public void EnterVehicle(Transform seat)
        {
            IsInVehicle = true;
            _cc.enabled = false;
            _horizontalVelocity = Vector3.zero; _verticalVelocity = 0f;
            transform.SetParent(seat, false);
            transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity;
            if (animator != null) animator.gameObject.SetActive(false);
        }

        /// <summary>Leaves the vehicle at a world position (on foot again, snapped to the ground below).</summary>
        public void ExitVehicle(Vector3 position, Quaternion rotation)
        {
            transform.SetParent(null, true);
            if (animator != null) animator.gameObject.SetActive(true);
            IsInVehicle = false;
            Teleport(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            _cc.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _cc.enabled = true;
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;
            _groundReady = !waitForGround;
        }

        void Update()
        {
            if (IsInVehicle) return;
            if (!_groundReady)
            {
                // Sector scenes stream asynchronously: hold the player until the ground below has colliders.
                if (Physics.Raycast(transform.position + Vector3.up * 2f, Vector3.down, out var hit, 500f, groundMask, QueryTriggerInteraction.Ignore))
                {
                    Teleport(hit.point + Vector3.up * 0.05f, transform.rotation);
                    _groundReady = true;
                }
                UpdateAnimator(0f, true);
                return;
            }

            Vector2 input = MoveOverride ?? (_inputEnabled && _move != null ? _move.ReadValue<Vector2>() : Vector2.zero);
            bool sprint = SprintOverride || (_inputEnabled && _sprint != null && _sprint.IsPressed());
            input = Vector2.ClampMagnitude(input, 1f);

            // Camera-relative direction on the ground plane.
            Transform cam = cameraTransform != null ? cameraTransform : (Camera.main != null ? Camera.main.transform : null);
            Vector3 fwd = cam != null ? Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.01f) fwd = transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 wishDir = fwd * input.y + right * input.x;
            if (MoveWorldOverride is Vector3 world)
            {
                wishDir = Vector3.ProjectOnPlane(world, Vector3.up).normalized;
                input = Vector2.up;
            }
            float targetSpeed = (sprint ? runSpeed : walkSpeed) * input.magnitude;

            bool grounded = _cc.isGrounded;
            float control = grounded ? 1f : airControl;
            Vector3 targetVel = wishDir.normalized * targetSpeed;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVel, acceleration * control * Time.deltaTime * Mathf.Max(1f, targetSpeed));

            if (wishDir.sqrMagnitude > 0.0001f)
            {
                var targetRot = Quaternion.LookRotation(wishDir.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRot, turnSpeed * Time.deltaTime);
            }

            if (grounded)
            {
                if (_verticalVelocity < 0f) _verticalVelocity = -2f; // keep snapped on slopes/kerbs
                if (_jumpRequested || (_inputEnabled && _jump != null && _jump.WasPressedThisFrame()))
                {
                    _verticalVelocity = Mathf.Sqrt(2f * jumpHeight * -gravity);
                    _jumpRequested = false;
                }
            }
            _verticalVelocity += gravity * Time.deltaTime;

            _cc.Move((_horizontalVelocity + Vector3.up * _verticalVelocity) * Time.deltaTime);
            UpdateAnimator(new Vector3(_cc.velocity.x, 0, _cc.velocity.z).magnitude, _cc.isGrounded);
        }

        void UpdateAnimator(float speed, bool grounded)
        {
            if (animator == null) return;
            animator.SetFloat(SpeedId, speed, 0.1f, Time.deltaTime);
            animator.SetBool(GroundedId, grounded);
            animator.SetFloat(VerticalSpeedId, _verticalVelocity);
        }
    }
}
