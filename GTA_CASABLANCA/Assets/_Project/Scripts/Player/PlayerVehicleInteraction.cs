using GTA.Core;
using GTA.Vehicles;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GTA.Player
{
    /// <summary>
    /// Getting in and out of vehicles, GTA-style: Interact (E / Y) next to a free car gets in, again gets out
    /// (by the left door, or the first free exit). While driving, Move drives (up = accelerate, down = brake then
    /// reverse, left/right = steer) and Jump is the handbrake. The third-person camera follows the car from
    /// further away and recentres behind it. The car is moved to the player's scene so streaming never unloads it.
    /// </summary>
    [RequireComponent(typeof(PlayerCharacterController))]
    public sealed class PlayerVehicleInteraction : MonoBehaviour
    {
        [SerializeField] InputActionAsset actions;
        [SerializeField] float enterRadius = 3.2f;
        [SerializeField] float maxExitSpeed = 8f;          // m/s
        [SerializeField] float drivingCameraRadius = 7.5f;
        [SerializeField] float drivingCameraPitch = 12f;

        PlayerCharacterController _pc;
        InputAction _interact, _move, _jump;
        VehicleController _vehicle;
        CinemachineCamera _vcam;
        CinemachineOrbitalFollow _orbit;
        ThirdPersonCameraInput _camInput;
        Transform _footFollow;
        float _footRadius, _footPitchCenter;
        Vector3 _footDamping;
        [SerializeField] Vector3 drivingCameraDamping = new(0.15f, 0.3f, 0.15f);

        public VehicleController CurrentVehicle => _vehicle;
        public bool IsDriving => _vehicle != null;

        /// <summary>Driving input override (tests, cutscenes): x = steer, y = throttle. Null = read the Input System.</summary>
        public Vector2? DriveOverride { get; set; }
        public bool HandbrakeOverride { get; set; }

        void Awake()
        {
            _pc = GetComponent<PlayerCharacterController>();
            if (actions != null)
            {
                var map = actions.FindActionMap("Player", true);
                _interact = map.FindAction("Interact", true);
                _move = map.FindAction("Move", true);
                _jump = map.FindAction("Jump", true);
            }
        }

        void OnEnable() { _interact?.Enable(); _move?.Enable(); _jump?.Enable(); }
        void OnDisable() { _interact?.Disable(); }

        void Update()
        {
            bool pressed = _interact != null && _interact.WasPressedThisFrame();
            if (_vehicle == null)
            {
                if (pressed && !_pc.IsInVehicle)
                {
                    var v = FindNearestVehicle();
                    if (v != null) EnterVehicle(v);
                }
                return;
            }
            if (pressed && Mathf.Abs(_vehicle.ForwardSpeed) <= maxExitSpeed) { ExitVehicle(); return; }

            Vector2 m = DriveOverride ?? (_move != null ? _move.ReadValue<Vector2>() : Vector2.zero);
            bool hb = HandbrakeOverride || (DriveOverride == null && _jump != null && _jump.IsPressed());
            _vehicle.SetInputs(m.y, m.x, 0f, hb);
            var audio = _vehicle.GetComponent<VehicleAudio>();
            if (audio != null) { audio.SetThrottle(m.y); audio.Horn(UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.hKey.isPressed); }
        }

        /// <summary>Nearest free vehicle whose colliders are within reach.</summary>
        public VehicleController FindNearestVehicle()
        {
            int mask = LayerMask.GetMask(GameLayers.Vehicle);
            VehicleController best = null; float bestD = float.MaxValue;
            foreach (var c in Physics.OverlapSphere(transform.position + Vector3.up, enterRadius, mask, QueryTriggerInteraction.Ignore))
            {
                var v = c.GetComponentInParent<VehicleController>();
                if (v == null || !v.CanInteract(gameObject)) continue;
                float d = (c.ClosestPoint(transform.position + Vector3.up) - (transform.position + Vector3.up)).sqrMagnitude;
                if (d < bestD) { bestD = d; best = v; }
            }
            return best;
        }

        public void EnterVehicle(VehicleController v)
        {
            if (v == null || _vehicle != null || !v.CanInteract(gameObject)) return;
            _vehicle = VehicleController.Player = v;
            // keep the car alive whatever sector it came from: move it into the player's (persistent) scene
            v.transform.SetParent(null, true);
            if (v.gameObject.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(v.gameObject, gameObject.scene);
            v.SetDriver(true);
            _pc.EnterVehicle(v.DriverSeat);
            SwitchCamera(true);
        }

        public void ExitVehicle()
        {
            if (_vehicle == null) return;
            var v = _vehicle;
            _vehicle = VehicleController.Player = null;
            v.SetDriver(false);
            int blockers = LayerMask.GetMask("Default", GameLayers.Building, GameLayers.Prop, GameLayers.Vehicle);
            Vector3 p = v.FindExitPoint(0.3f, 1.8f, blockers);
            _pc.ExitVehicle(p, Quaternion.LookRotation(v.transform.forward, Vector3.up));
            SwitchCamera(false);
        }

        /// <summary>Moves the player on foot somewhere else in the city, camera included (the ground there may still be loading).</summary>
        public void WarpTo(Vector3 position, Quaternion rotation)
        {
            if (_vehicle != null) return;
            _pc.Teleport(position, rotation);
            if (_vcam == null) _vcam = FindAnyObjectByType<CinemachineCamera>();
            if (_vcam == null) return;
            if (_vcam.TryGetComponent(out CinemachineOrbitalFollow orbit)) orbit.HorizontalAxis.Value = rotation.eulerAngles.y;
            _vcam.PreviousStateIsValid = false;
        }

        /// <summary>Camera closer to the player in rooms, and nothing drawn beyond their walls.</summary>
        public void RoomCamera(bool indoors)
        {
            if (_vcam == null) _vcam = FindAnyObjectByType<CinemachineCamera>();
            if (_vcam == null || !_vcam.TryGetComponent(out CinemachineOrbitalFollow orbit)) return;
            if (_streetRadius <= 0f) { _streetRadius = orbit.Radius; _streetFar = _vcam.Lens.FarClipPlane; }
            orbit.Radius = indoors ? 2.7f : _streetRadius;
            var lens = _vcam.Lens; lens.FarClipPlane = indoors ? 40f : _streetFar; _vcam.Lens = lens;
            _vcam.PreviousStateIsValid = false;
        }
        float _streetRadius, _streetFar;

        void SwitchCamera(bool driving)
        {
            if (_vcam == null) _vcam = FindAnyObjectByType<CinemachineCamera>();
            if (_vcam == null) return;
            if (_orbit == null) _orbit = _vcam.GetComponent<CinemachineOrbitalFollow>();
            if (_camInput == null) _camInput = _vcam.GetComponent<ThirdPersonCameraInput>();
            if (driving)
            {
                _footFollow = _vcam.Follow;
                if (_orbit != null) { _footRadius = _orbit.Radius; _footPitchCenter = _orbit.VerticalAxis.Center; _orbit.Radius = drivingCameraRadius * _vehicle.CameraScale; _orbit.VerticalAxis.Center = drivingCameraPitch;
                    _footDamping = _orbit.TrackerSettings.PositionDamping; _orbit.TrackerSettings.PositionDamping = drivingCameraDamping; }
                _vcam.Follow = _vcam.LookAt = _vehicle.CameraTarget;
                if (_camInput != null) _camInput.RecenterTarget = _vehicle.transform;
            }
            else
            {
                var target = _footFollow != null ? _footFollow : transform;
                _vcam.Follow = _vcam.LookAt = target;
                if (_orbit != null && _footRadius > 0f) { _orbit.Radius = _footRadius; _orbit.VerticalAxis.Center = _footPitchCenter; _orbit.TrackerSettings.PositionDamping = _footDamping; }
                if (_camInput != null) _camInput.RecenterTarget = transform;
            }
        }
    }
}
