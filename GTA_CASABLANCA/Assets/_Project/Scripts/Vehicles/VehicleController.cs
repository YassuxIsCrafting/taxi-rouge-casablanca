using System;
using GTA.Core;
using UnityEngine;

namespace GTA.Vehicles
{
    /// <summary>
    /// Arcade car on a Rigidbody with four raycast wheels (GTA-style handling, no WheelCollider):
    /// spring/damper suspension at each wheel, lateral grip that cancels sliding up to a friction limit,
    /// engine / brake / reverse along the wheel's forward, speed-dependent steering, handbrake that
    /// lets the rear slide, a little downforce and self-righting when the car ends upside down.
    /// Parked cars sleep as kinematic bodies (no raycasts, no cost) until a driver gets in.
    /// Local axes: +Z forward, +Y up, origin on the ground between the wheels.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class VehicleController : MonoBehaviour, IVehicle
    {
        [Header("Identity")]
        [SerializeField] VehicleCategory category = VehicleCategory.Taxi;
        [SerializeField] Transform driverSeat;
        [SerializeField] Transform cameraTarget;
        [SerializeField] Transform[] exitPoints;
        [SerializeField] float halfLength = 1.93f, halfWidth = 0.93f;
        [SerializeField] float cameraScale = 1f;        // chase camera distance, relative to the taxi's

        [Header("Wheels (local, at axle height; FL, FR, RL, RR)")]
        [SerializeField] Vector3[] wheels =
        {
            new(-0.76f, 0.55f, 1.27f), new(0.76f, 0.55f, 1.27f), new(-0.76f, 0.55f, -1.22f), new(0.76f, 0.55f, -1.22f),
        };
        [SerializeField] float wheelRadius = 0.33f;
        [SerializeField] int spokes = 5;                // of the modelled rims (VehicleWheels)
        [SerializeField] float restLength = 0.30f;
        [SerializeField] float spring = 38000f;
        [SerializeField] float damper = 4200f;
        [SerializeField] LayerMask groundMask = ~0;

        [Header("Engine")]
        [SerializeField] float maxSpeed = 36f;          // m/s, asymptote (~110 km/h reached in practice)
        [SerializeField] float maxReverseSpeed = 9f;
        [SerializeField] float engineForce = 14000f;    // N, all wheels
        [SerializeField] float brakeForce = 16000f;
        [SerializeField] float rollingResistance = 0.03f;
        [SerializeField] float coastDrag = 0.12f;        // engine braking when off the throttle

        [Header("Handling")]
        [SerializeField] float steerAngleLow = 34f;
        [SerializeField] float steerAngleHigh = 9f;
        [SerializeField] float steerSpeed = 160f;       // deg/s of wheel angle
        [SerializeField] float grip = 1.6f;             // friction coefficient (arcade)
        [SerializeField] float handbrakeRearGrip = 0.45f;
        [SerializeField] float downforce = 2.5f;
        [SerializeField, Tooltip("Race cars: at speed the wheels turn no more than the tyres can hold (times this). 0 = off")] float steerToGrip = 0f;
        [SerializeField, Tooltip("Most a wheel may push up, times the weight it carries (kerbs taken at high speed)")] float maxStrut = 100f;
        [SerializeField] Vector3 centerOfMass = new(0f, 0.35f, 0.05f);

        Rigidbody _rb;
        float _throttle, _steerInput, _brake, _steerAngle;
        bool _handbrake, _hasDriver;
        float _upsideDownTime, _settledTime;
        readonly bool[] _grounded = new bool[4];
        readonly float[] _compression = new float[4];
        readonly float[] _slide = new float[4];

        public VehicleCategory Category => category;
        public float HalfLength => halfLength;
        public float HalfWidth => halfWidth;
        /// <summary>Speed the engine pulls towards, never quite reached (m/s).</summary>
        public float MaxSpeed => maxSpeed;
        /// <summary>The car the player drives, null on foot.</summary>
        public static VehicleController Player { get; set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Forget() => Player = null;
        public float CameraScale => cameraScale;
        public Transform DriverSeat => driverSeat != null ? driverSeat : transform;
        public Transform CameraTarget => cameraTarget != null ? cameraTarget : transform;
        public bool HasDriver => _hasDriver;
        public Rigidbody Body => _rb;
        public float ForwardSpeed => _rb != null ? Vector3.Dot(_rb.linearVelocity, transform.forward) : 0f;
        public float Speed => _rb != null ? _rb.linearVelocity.magnitude : 0f;
        public int GroundedWheels { get { int n = 0; foreach (var g in _grounded) if (g) n++; return n; } }
        /// <summary>Where a wheel (FL, FR, RL, RR) touches the ground; false in the air. Cars moved by the traffic always touch.</summary>
        public bool WheelOnGround(int i, out Vector3 foot)
        {
            foot = transform.TransformPoint(new Vector3(wheels[i].x, 0f, wheels[i].z));
            return _rb.isKinematic || _grounded[i];
        }
        /// <summary>How fast the tyre rubs over the ground instead of rolling (m/s).</summary>
        public float WheelSlide(int i) => _rb.isKinematic ? 0f : _slide[i];
        public int Spokes => spokes;
        /// <summary>Angle of the front wheels (degrees, right positive).</summary>
        public float SteerAngle => _steerAngle;
        /// <summary>The handbrake holds the rear wheels while the car still moves.</summary>
        public bool RearLocked => _handbrake && _hasDriver && !_rb.isKinematic;
        /// <summary>How far the suspension holds a hub above its place at rest (m).</summary>
        public float WheelTravel(int i) => wheels[i].y - restLength - wheelRadius + _compression[i];
        public bool IsParked => _rb != null && _rb.isKinematic;
        /// <summary>Driven by the traffic (set by its driver): it has its lights on at night.</summary>
        public bool InTraffic { get; set; }
        public string Prompt => "Monter (E)";

        /// <summary>Raised the first time a driver gets in (the city uses it to stop respawning this parked car).</summary>
        public event Action<VehicleController> FirstDriven;
        bool _everDriven;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            if (GetComponent<VehicleAudio>() == null) gameObject.AddComponent<VehicleAudio>();
            if (GetComponent<VehicleWheels>() == null) gameObject.AddComponent<VehicleWheels>();
            _rb.mass = Mathf.Max(_rb.mass, 800f);
            _rb.centerOfMass = centerOfMass;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.linearDamping = 0.02f;
            _rb.angularDamping = 0.6f;
            _rb.maxAngularVelocity = 7f;
            Park();
        }

        public bool CanInteract(GameObject interactor) => !_hasDriver;
        public void Interact(GameObject interactor) { }

        public void SetInputs(float throttle, float steering, float brake, bool handbrake)
        {
            _throttle = Mathf.Clamp(throttle, -1f, 1f);
            _steerInput = Mathf.Clamp(steering, -1f, 1f);
            _brake = Mathf.Clamp01(brake);
            _handbrake = handbrake;
        }

        /// <summary>A driver takes the wheel: the car wakes up and simulates.</summary>
        public void SetDriver(bool present)
        {
            _hasDriver = present;
            if (present)
            {
                _rb.isKinematic = false;
                _rb.WakeUp();
                _settledTime = 0f;
                if (!_everDriven) { _everDriven = true; FirstDriven?.Invoke(this); }
            }
            else SetInputs(0f, 0f, 0f, true);
        }

        /// <summary>First free exit point (left door first), else above the car.</summary>
        public Vector3 FindExitPoint(float radius, float height, LayerMask blockers)
        {
            if (exitPoints != null)
                foreach (var e in exitPoints)
                {
                    if (e == null) continue;
                    Vector3 p = e.position;
                    if (!Physics.CheckCapsule(p + Vector3.up * (radius + 0.05f), p + Vector3.up * (height - radius), radius, blockers, QueryTriggerInteraction.Ignore))
                        return p;
                }
            return transform.position + Vector3.up * 2.2f;
        }

        void Park()
        {
            _rb.isKinematic = true;
            SetInputs(0f, 0f, 0f, true);
        }

        void FixedUpdate()
        {
            if (_rb.isKinematic) return;
            float dt = Time.fixedDeltaTime;
            Vector3 up = transform.up, fwd = transform.forward;
            float vForward = Vector3.Dot(_rb.linearVelocity, fwd);
            float speedRatio = Mathf.Clamp01(Mathf.Abs(vForward) / maxSpeed);

            float targetSteer = _steerInput * Mathf.Lerp(steerAngleLow, steerAngleHigh, speedRatio);
            if (steerToGrip > 0f && vForward > 5f)
            {
                float v2 = vForward * vForward, hold = grip * (9.81f + downforce * v2 / _rb.mass);
                float most = Mathf.Atan((wheels[0].z - wheels[2].z) * hold * steerToGrip / v2) * Mathf.Rad2Deg;
                targetSteer = Mathf.Clamp(targetSteer, -most, most);
            }
            _steerAngle = Mathf.MoveTowards(_steerAngle, targetSteer, steerSpeed * dt);
            float massPerWheel = _rb.mass / wheels.Length;

            // engine / brake split: pressing against the motion brakes, otherwise drives (reverse when nearly stopped)
            float drive = 0f, brake = _brake;
            if (Mathf.Abs(_throttle) > 0.01f)
            {
                bool opposing = Mathf.Abs(vForward) > 1f && Mathf.Sign(_throttle) != Mathf.Sign(vForward);
                if (opposing) brake = Mathf.Max(brake, Mathf.Abs(_throttle));
                else if (_throttle > 0f) drive = _throttle * Mathf.Clamp01(1f - vForward / maxSpeed);
                else drive = _throttle * Mathf.Clamp01(1f + vForward / maxReverseSpeed);
            }

            for (int i = 0; i < wheels.Length; i++)
            {
                bool front = i < 2;
                Vector3 origin = transform.TransformPoint(wheels[i]);
                float maxDist = restLength + wheelRadius;
                _grounded[i] = Physics.Raycast(origin, -up, out var hit, maxDist, groundMask, QueryTriggerInteraction.Ignore);
                if (!_grounded[i]) { _compression[i] = 0f; _slide[i] = 0f; continue; }

                // suspension
                float compression = maxDist - hit.distance;
                float compVel = (compression - _compression[i]) / dt;
                _compression[i] = compression;
                float suspension = Mathf.Clamp(compression * spring + compVel * damper, 0f, maxStrut * massPerWheel * 9.81f);
                _rb.AddForceAtPosition(up * suspension, origin);

                // wheel frame on the ground plane
                Quaternion steer = front ? Quaternion.AngleAxis(_steerAngle, up) : Quaternion.identity;
                Vector3 wFwd = Vector3.ProjectOnPlane(steer * fwd, hit.normal).normalized;
                Vector3 wRight = Vector3.Cross(hit.normal, wFwd);
                Vector3 vPoint = _rb.GetPointVelocity(hit.point);
                float vLat = Vector3.Dot(vPoint, wRight), vLong = Vector3.Dot(vPoint, wFwd);

                // lateral grip: cancel sliding, limited by friction (rear slides with the handbrake)
                float mu = grip * (!front && _handbrake ? handbrakeRearGrip : 1f);
                float maxFriction = mu * suspension;
                float lateral = Mathf.Clamp(-vLat * massPerWheel / dt * 0.5f, -maxFriction, maxFriction);

                // longitudinal: drive, brakes, rolling resistance
                float longitudinal = drive * engineForce / wheels.Length;
                float b = brake + (!front && _handbrake ? 1f : 0f);
                _slide[i] = Mathf.Abs(vLat) + Mathf.Abs(vLong) * (!front && _handbrake ? 0.7f : 0.3f * Mathf.InverseLerp(0.7f, 1f, brake));
                // brakes oppose the rolling direction, never more than what stops the wheel this step
                if (b > 0f) longitudinal -= Mathf.Sign(vLong) * Mathf.Min(brakeForce / wheels.Length * b, Mathf.Abs(vLong) * massPerWheel / dt * 0.5f);
                longitudinal -= vLong * (rollingResistance + (Mathf.Abs(_throttle) < 0.01f ? coastDrag : 0f)) * massPerWheel;
                longitudinal = Mathf.Clamp(longitudinal, -maxFriction, maxFriction);

                _rb.AddForceAtPosition(wRight * lateral + wFwd * longitudinal, hit.point);
            }

            if (GroundedWheels > 0) _rb.AddForce(-up * downforce * _rb.linearVelocity.sqrMagnitude);

            // self-righting after a roll
            if (up.y < 0.3f && Speed < 3f) _upsideDownTime += dt; else _upsideDownTime = 0f;
            if (_upsideDownTime > 2f)
            {
                _upsideDownTime = 0f;
                _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero;
                transform.SetPositionAndRotation(transform.position + Vector3.up * 1.5f, Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
            }

            // abandoned and settled: back to a sleeping kinematic body
            if (!_hasDriver && Speed < 0.15f && GroundedWheels == 4) _settledTime += dt; else _settledTime = 0f;
            if (_settledTime > 1.5f) Park();
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            foreach (var w in wheels)
            {
                var o = transform.TransformPoint(w);
                Gizmos.DrawLine(o, o - transform.up * (restLength + wheelRadius));
                Gizmos.DrawWireSphere(o - transform.up * restLength, wheelRadius);
            }
        }
#endif
    }
}
