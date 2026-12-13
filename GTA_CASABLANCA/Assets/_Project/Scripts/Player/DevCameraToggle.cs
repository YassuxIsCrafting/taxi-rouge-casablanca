using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GTA.Player
{
    /// <summary>F1 switches between the player camera (Cinemachine) and the free development camera.</summary>
    public sealed class DevCameraToggle : MonoBehaviour
    {
        [SerializeField] CinemachineBrain brain;
        [SerializeField] DevFlyCamera devCamera;
        [SerializeField] PlayerCharacterController player;
        [SerializeField] ThirdPersonCameraInput cameraInput;
        bool _dev;

        void Start() => Apply();

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f1Key.wasPressedThisFrame) { _dev = !_dev; Apply(); }
        }

        void Apply()
        {
            if (brain != null) brain.enabled = !_dev;
            if (devCamera != null) devCamera.enabled = _dev;
            if (player != null) player.SetInputEnabled(!_dev);
            if (cameraInput != null) cameraInput.enabled = !_dev;
        }
    }
}
