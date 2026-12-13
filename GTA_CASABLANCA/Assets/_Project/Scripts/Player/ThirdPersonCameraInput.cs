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
        InputAction _look;

        void Awake()
        {
            if (orbital == null) orbital = GetComponent<CinemachineOrbitalFollow>();
            _look = actions != null ? actions.FindActionMap("Player", true).FindAction("Look", true) : null;
        }

        void OnEnable() { _look?.Enable(); Lock(true); }
        void OnDisable() { _look?.Disable(); Lock(false); }

        static void Lock(bool on)
        {
            if (!Application.isPlaying) return;
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

        void Update()
        {
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Lock(false);
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) Lock(true);
            if (_look == null || orbital == null) return;

            Vector2 d = _look.ReadValue<Vector2>();
            bool fromMouse = _look.activeControl != null && _look.activeControl.device is Pointer;
            Vector2 delta = fromMouse ? d * mouseSensitivity : d * (stickSensitivity * Time.deltaTime);
            if (fromMouse && Cursor.lockState != CursorLockMode.Locked) delta = Vector2.zero;

            orbital.HorizontalAxis.Value = Mathf.Repeat(orbital.HorizontalAxis.Value + delta.x + 180f, 360f) - 180f;
            float v = orbital.VerticalAxis.Value + (invertY ? delta.y : -delta.y);
            orbital.VerticalAxis.Value = Mathf.Clamp(v, orbital.VerticalAxis.Range.x, orbital.VerticalAxis.Range.y);
        }
    }
}
