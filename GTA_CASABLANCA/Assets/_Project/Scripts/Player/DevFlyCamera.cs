using UnityEngine;
using UnityEngine.InputSystem;

namespace GTA.Player
{
    /// <summary>
    /// Development-only free camera to explore the city before the player character exists.
    /// Right mouse = look, WASD = move, Q/E = down/up, Shift = fast, scroll = speed.
    /// </summary>
    public sealed class DevFlyCamera : MonoBehaviour
    {
        [SerializeField] float speed = 60f;
        [SerializeField] float fastMultiplier = 6f;
        [SerializeField] float lookSensitivity = 0.15f;
        float _yaw, _pitch;

        void Start()
        {
            var e = transform.eulerAngles;
            _yaw = e.y; _pitch = e.x > 180 ? e.x - 360 : e.x;
        }

        void Update()
        {
            var kb = Keyboard.current; var mouse = Mouse.current;
            if (kb == null || mouse == null) return;

            if (mouse.rightButton.isPressed)
            {
                var d = mouse.delta.ReadValue();
                _yaw += d.x * lookSensitivity;
                _pitch = Mathf.Clamp(_pitch - d.y * lookSensitivity, -89f, 89f);
                transform.rotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }

            float scroll = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f) speed = Mathf.Clamp(speed * (scroll > 0 ? 1.15f : 1f / 1.15f), 2f, 2000f);

            Vector3 move = Vector3.zero;
            if (kb.wKey.isPressed) move += transform.forward;
            if (kb.sKey.isPressed) move -= transform.forward;
            if (kb.dKey.isPressed) move += transform.right;
            if (kb.aKey.isPressed) move -= transform.right;
            if (kb.eKey.isPressed) move += Vector3.up;
            if (kb.qKey.isPressed) move -= Vector3.up;
            float s = speed * (kb.leftShiftKey.isPressed ? fastMultiplier : 1f);
            transform.position += move * (s * Time.unscaledDeltaTime);
        }
    }
}
