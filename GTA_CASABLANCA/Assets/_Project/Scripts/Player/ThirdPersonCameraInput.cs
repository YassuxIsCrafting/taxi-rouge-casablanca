using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GTA.Player
{
    /// <summary>
    /// Feeds the Look action (mouse delta / right stick) into a CinemachineOrbitalFollow and locks the cursor.
    /// Escape releases the cursor, a click captures it again.
    /// </summary>
    public sealed class ThirdPersonCameraInput : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;
        [SerializeField] CinemachineOrbitalFollow orbital;
        [SerializeField] float mouseSensitivity = 0.12f;
        [SerializeField] float stickSensitivity = 140f; // deg/s
        [SerializeField] bool invertY;

        [Header("Auto-recentre behind the target (GTA-style)")]
        [SerializeField] Transform recenterTarget;
        [SerializeField] float recenterDelay = 1.2f;      // seconds without look input
        [SerializeField] float recenterSpeed = 110f;      // deg/s
        [SerializeField] float recenterMinSpeed = 0.5f;   // target must be moving (m/s)
        static readonly int FoliageFocus = Shader.PropertyToID("_FoliageFocus");
        CinemachineCamera _vcam;
        InputAction _look;
        float _lastLookTime = -10f;
        Vector3 _lastTargetPos;

        public Transform RecenterTarget { get => recenterTarget; set => recenterTarget = value; }

        void Awake()
        {
            if (orbital == null) orbital = GetComponent<CinemachineOrbitalFollow>();
            _vcam = GetComponent<CinemachineCamera>();
            _look = actions != null ? actions.FindActionMap("Player", true).FindAction("Look", true) : null;
        }

        void OnEnable() { _look?.Enable(); Lock(true); }
        void OnDisable() { _look?.Disable(); Lock(false); Shader.SetGlobalVector(FoliageFocus, Vector4.zero); }

        /// <summary>Tells the tree shader where to open the leaves: they have no collider, so the camera can be behind or inside them.</summary>
        void LateUpdate()
        {
            var t = _vcam != null ? _vcam.Follow : null;
            Vector3 p = t != null ? t.position : Vector3.zero;
            Shader.SetGlobalVector(FoliageFocus, new Vector4(p.x, p.y, p.z, t != null ? 1f : 0f));
        }

        static void Lock(bool on)
        {
            if (!Application.isPlaying) return;
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void Update()
        {
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (GTA.Core.GameState.Paused) return;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) Lock(true);
            if (_look == null || orbital == null) return;

            Vector2 d = _look.ReadValue<Vector2>();
            bool fromMouse = _look.activeControl != null && _look.activeControl.device is Pointer;
            Vector2 delta = fromMouse ? d * (mouseSensitivity * GTA.Core.GameSettings.MouseSensitivity) : d * (stickSensitivity * Time.deltaTime);
            if (fromMouse && Cursor.lockState != CursorLockMode.Locked) delta = Vector2.zero;

            if (delta.sqrMagnitude > 0.0001f) _lastLookTime = Time.time;
            orbital.HorizontalAxis.Value = Mathf.Repeat(orbital.HorizontalAxis.Value + delta.x + 180f, 360f) - 180f;
            Recenter();
            float v = orbital.VerticalAxis.Value + ((invertY ^ GTA.Core.GameSettings.InvertY) ? delta.y : -delta.y);
            orbital.VerticalAxis.Value = Mathf.Clamp(v, orbital.VerticalAxis.Range.x, orbital.VerticalAxis.Range.y);
        }

        void Recenter()
        {
            if (recenterTarget == null || Time.deltaTime <= 0f) return;
            Vector3 p = recenterTarget.position;
            float speed = new Vector3(p.x - _lastTargetPos.x, 0f, p.z - _lastTargetPos.z).magnitude / Time.deltaTime;
            _lastTargetPos = p;
            if (Time.time - _lastLookTime < recenterDelay || speed < recenterMinSpeed) return;
            float yaw = recenterTarget.eulerAngles.y;
            float h = Mathf.MoveTowardsAngle(orbital.HorizontalAxis.Value, yaw, recenterSpeed * Time.deltaTime);
            orbital.HorizontalAxis.Value = Mathf.Repeat(h + 180f, 360f) - 180f;
            orbital.VerticalAxis.Value = Mathf.MoveTowards(orbital.VerticalAxis.Value, orbital.VerticalAxis.Center, recenterSpeed * 0.25f * Time.deltaTime);
        }
    }
}
