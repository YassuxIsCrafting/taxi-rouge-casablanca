using System;
using UnityEngine;

namespace GTA.Vehicles
{
    /// <summary>
    /// Turns the four wheels of the model (objects named Wheel_*, see Tools/Blender/car_wheels.py): they roll by the distance
    /// the car really covers, the front ones steer, all follow the suspension, the rear ones lock with the handbrake.
    /// Works the same for the player, the police and the traffic (moved without physics: the steering is read from the curve).
    /// </summary>
    public sealed class VehicleWheels : MonoBehaviour
    {
        const float MostSteer = 28f, Teleport = 12f;

        sealed class Wheel { public Transform t; public Quaternion toParent, rest; public Vector3 home, up; public float radius, spin, drop; public bool front; public Transform caliper; public Quaternion caliperRest; }

        VehicleController _car;
        Renderer _body;
        readonly Wheel[] _wheels = new Wheel[4];     // FL, FR, RL, RR
        Vector3 _lastPos; Quaternion _lastRot;
        float _steer, _base = 2.5f;
        int _count;

        public int Count => _count;
        public Transform Get(int i) => _wheels[i]?.t;
        /// <summary>Degrees rolled since the start, forwards positive.</summary>
        public float Spin(int i) => _wheels[i].spin;
        public float Radius(int i) => _wheels[i].radius;
        public float SteerAngle => _steer;
        /// <summary>Most a wheel turns between two images (degrees): near half the gap between two spokes it would seem to stop, then to go backwards.</summary>
        public float MostPerFrame => 158f / _car.Spokes;

        void Awake()
        {
            _car = GetComponent<VehicleController>();
            _body = GetComponentInChildren<MeshRenderer>();
            var inv = Quaternion.Inverse(transform.rotation);
            foreach (var f in GetComponentsInChildren<MeshFilter>())
            {
                if (!f.name.StartsWith("Wheel_", StringComparison.Ordinal) || f.sharedMesh == null) continue;
                var t = f.transform; var at = transform.InverseTransformPoint(t.position);
                var parent = inv * t.parent.rotation; var e = f.sharedMesh.bounds.extents;
                var w = new Wheel { t = t, toParent = Quaternion.Inverse(parent), rest = inv * t.rotation, home = t.localPosition, front = at.z > 0f, radius = Mathf.Max(e.y, e.z) };
                w.up = t.parent.InverseTransformVector(transform.up);
                _wheels[(at.z > 0f ? 0 : 2) + (at.x > 0f ? 1 : 0)] = w; _count++;
            }
            if (_count != 4) { enabled = false; return; }
            foreach (var f in GetComponentsInChildren<MeshFilter>())
            {
                if (!f.name.StartsWith("Caliper_", StringComparison.Ordinal)) continue;
                var at = transform.InverseTransformPoint(f.transform.position); var w = _wheels[(at.z > 0f ? 0 : 2) + (at.x > 0f ? 1 : 0)];
                w.caliper = f.transform; w.caliperRest = inv * f.transform.rotation;
            }
            _base = Mathf.Abs(transform.InverseTransformPoint(_wheels[0].t.position).z - transform.InverseTransformPoint(_wheels[2].t.position).z);
        }

        void OnEnable() { _lastPos = transform.position; _lastRot = transform.rotation; }

        void LateUpdate()
        {
            Vector3 pos = transform.position, move = pos - _lastPos; var rot = transform.rotation;
            bool simulated = !_car.IsParked;
            if (!simulated && move.sqrMagnitude < 1e-8f && Mathf.Abs(_steer) < .01f) return;      // parked: costs nothing
            float roll = Vector3.Dot(move, rot * Vector3.forward), yaw = Mathf.DeltaAngle(_lastRot.eulerAngles.y, rot.eulerAngles.y);
            _lastPos = pos; _lastRot = rot;
            if (move.sqrMagnitude > Teleport * Teleport) return;
            if (!_body.isVisible) return;

            float dt = Time.deltaTime, want = simulated ? _car.SteerAngle
                : Mathf.Abs(roll) > .004f ? Mathf.Atan(_base * yaw * Mathf.Deg2Rad / roll) * Mathf.Rad2Deg : _steer;
            want = Mathf.Clamp(want, -MostSteer, MostSteer);
            _steer = simulated ? want : Mathf.MoveTowards(_steer, want, 90f * dt);

            var steer = Quaternion.AngleAxis(_steer, Vector3.up);
            float most = MostPerFrame;
            for (int i = 0; i < 4; i++)
            {
                var w = _wheels[i];
                if (w.front || !_car.RearLocked) w.spin = Mathf.Repeat(w.spin + Mathf.Clamp(roll / w.radius * Mathf.Rad2Deg, -most, most), 360000f);
                w.drop = Mathf.MoveTowards(w.drop, simulated ? Mathf.Clamp(_car.WheelTravel(i), -.09f, .06f) : 0f, 1.5f * dt);
                var turn = Quaternion.AngleAxis(w.spin % 360f, Vector3.right) * w.rest;
                var hub = w.home + w.up * w.drop;
                w.t.SetLocalPositionAndRotation(hub, w.toParent * (w.front ? steer * turn : turn));
                if (w.caliper != null) w.caliper.SetLocalPositionAndRotation(hub, w.toParent * (w.front ? steer * w.caliperRest : w.caliperRest));     // steers, does not turn
            }
        }
    }
}
