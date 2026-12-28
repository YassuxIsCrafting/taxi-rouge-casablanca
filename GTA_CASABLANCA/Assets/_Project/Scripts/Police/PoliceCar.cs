using System.Collections.Generic;
using GTA.Core;
using GTA.Traffic;
using GTA.Vehicles;
using UnityEngine;

namespace GTA.Police
{
    /// <summary>
    /// A police car driven with the same physics and controls as the player's: it follows the streets (on the right) to
    /// where the player was last seen, heads straight for them once in sight, steers around traffic, backs up when stuck,
    /// and pulls up next to a stopped suspect. Light bar and siren run during a chase.
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public sealed class PoliceCar : MonoBehaviour
    {
        [SerializeField] Material lightOn, lightOff;
        [SerializeField] int leftSlot, rightSlot;

        const float SightRange = 80f, DirectRange = 40f, FootGap = 6f;

        PoliceManager _manager;
        VehicleController _car;
        MeshRenderer _renderer;
        Material[] _phaseA, _phaseB, _dark;
        AudioSource _siren;
        readonly List<Vector2> _trace = new();
        readonly List<Vector3> _path = new();
        float _nextPath, _stuck, _reverse, _reverseSteer, _nextRam;
        int _at, _shown = -1;

        public bool Seen { get; private set; }
        public bool Chasing { get; private set; }
        /// <summary>Seconds spent getting nowhere: the manager replaces the car when it is out of the way.</summary>
        public float LostTime { get; private set; }
        public float CalmTime { get; private set; }
        public VehicleController Car => _car;
        public bool SirenOn => _siren != null && _siren.isPlaying;

        public void Init(PoliceManager manager, int index)
        {
            _manager = manager; Chasing = true;
            _nextPath = Time.time + index * 0.13f;
            _car.SetDriver(true);
        }

        void Awake()
        {
            _car = GetComponent<VehicleController>();
            _renderer = GetComponentInChildren<MeshRenderer>();
            Material[] With(Material l, Material r) { var m = _renderer.sharedMaterials; m[leftSlot] = l; m[rightSlot] = r; return m; }
            _phaseA = With(lightOn, lightOff); _phaseB = With(lightOff, lightOn); _dark = With(lightOff, lightOff);
            _siren = gameObject.AddComponent<AudioSource>();
            _siren.clip = ProceduralAudio.Siren; _siren.loop = true; _siren.playOnAwake = false; _siren.volume = 0.45f;
            _siren.spatialBlend = 1f; _siren.rolloffMode = AudioRolloffMode.Linear; _siren.minDistance = 6f; _siren.maxDistance = 140f; _siren.dopplerLevel = 0.4f;
        }

        /// <summary>The chase is over: lights off, pull up.</summary>
        public void StandDown() { Chasing = false; Seen = false; }

        void Update()
        {
            int phase = !Chasing ? 0 : (int)(Time.time * 5f) % 2 + 1;
            if (phase != _shown) { _shown = phase; _renderer.sharedMaterials = phase == 0 ? _dark : phase == 1 ? _phaseA : _phaseB; }
            if (Chasing && !_siren.isPlaying) { _siren.time = Random.value * _siren.clip.length; _siren.Play(); }
            else if (!Chasing && _siren.isPlaying) _siren.Stop();
            if (!Chasing) CalmTime += Time.deltaTime;
        }

        /// <summary>Is the suspect in view (range, no building in between)?</summary>
        public bool Look(Vector3 suspect)
        {
            Vector3 eye = transform.position + Vector3.up * 1.4f, to = suspect + Vector3.up;
            Seen = Chasing && (to - eye).sqrMagnitude < SightRange * SightRange
                   && !Physics.Linecast(eye, to, _manager.BuildingMask, QueryTriggerInteraction.Ignore);
            return Seen;
        }

        void FixedUpdate()
        {
            if (_manager == null) return;
            float dt = Time.fixedDeltaTime, speed = _car.ForwardSpeed;
            if (!Chasing) { _car.SetInputs(0f, 0f, 1f, true); return; }

            Vector3 me = transform.position, suspect = _manager.SuspectPosition;
            float dist = Flat(suspect - me).magnitude;
            Vector3 aim; float want;
            if (Seen && dist < DirectRange)
            {
                Vector3 v = _manager.SuspectVelocity;
                aim = suspect + v * Mathf.Min(0.6f, dist / 25f);
                float gap = _manager.SuspectInCar ? _car.HalfLength + 3.6f : FootGap;
                // close in, match the speed, and stop beside someone who has stopped
                want = Mathf.Min(33f, v.magnitude + Mathf.Sqrt(2f * 5f * Mathf.Max(0f, dist - gap)));
                _nextPath = 0f;
            }
            else
            {
                if (Time.time >= _nextPath) { _nextPath = Time.time + 0.7f; BuildPath(); }
                want = Follow(me, speed, out aim);
            }

            Vector3 local = transform.InverseTransformPoint(new Vector3(aim.x, me.y, aim.z));
            float angle = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
            want = Mathf.Min(want, Mathf.Lerp(33f, 6f, Mathf.Abs(angle) / 60f));
            float steer = Mathf.Clamp(angle / 28f, -1f, 1f);
            Avoid(speed, dist, ref steer, ref want);

            // stuck against something: back up, wheels the other way
            if (_reverse > 0f)
            {
                _reverse -= dt;
                _car.SetInputs(-0.8f, _reverseSteer, 0f, false);
                return;
            }
            bool blocked = want > 2.5f && Mathf.Abs(speed) < 0.8f;
            _stuck = blocked ? _stuck + dt : 0f;
            LostTime = want > 2.5f && Mathf.Abs(speed) < 3f ? LostTime + dt : Mathf.Max(0f, LostTime - 2f * dt);
            if (_stuck > 1.2f) { _stuck = 0f; _reverse = 1.4f; _reverseSteer = steer >= 0f ? -1f : 1f; }

            float throttle = Mathf.Clamp((want - speed) * 0.35f, -1f, 1f);
            if (want < 0.5f && speed < 1f) _car.SetInputs(0f, steer, 1f, true);
            else _car.SetInputs(speed < 1f ? Mathf.Max(0f, throttle) : throttle, steer, 0f, false);
        }

        // ---- streets --------------------------------------------------------------------------------------

        /// <summary>Lane line to the last known position: the GPS route, shifted to the right-hand side of every street.</summary>
        void BuildPath()
        {
            _path.Clear(); _at = 0;
            var route = _manager.Route;
            if (route == null || float.IsInfinity(route.Trace(transform.position, _trace))) return;
            for (int i = _trace.Count - 1; i > 0; i--) if ((_trace[i] - _trace[i - 1]).sqrMagnitude < 0.25f) _trace.RemoveAt(i);
            // first point = the car itself: start from the road's centre line next to it
            int first = _trace.Count > 2 ? 1 : 0;
            for (int i = first; i < _trace.Count; i++)
            {
                Vector2 side = Vector2.zero;
                if (i > first) side += Side(_trace[i - 1], _trace[i]);
                if (i < _trace.Count - 1 && !(i > first && Straight(i))) side += Side(_trace[i], _trace[i + 1]);
                var p = _trace[i] + side;
                _path.Add(new Vector3(p.x, 0f, p.y));
            }
        }

        bool Straight(int i) => Vector2.Dot((_trace[i] - _trace[i - 1]).normalized, (_trace[i + 1] - _trace[i]).normalized) > 0.9f;

        Vector2 Side(Vector2 a, Vector2 b)
        {
            var d = b - a; bool h = Mathf.Abs(d.x) > Mathf.Abs(d.y);
            if (Mathf.Min(Mathf.Abs(d.x), Mathf.Abs(d.y)) > 1f) return Vector2.zero;      // not along a street
            var mid = (a + b) * 0.5f;
            foreach (var l in _manager.Net.lanes)
            {
                var r = l.road;
                if (r.horizontal != h || Mathf.Abs((h ? mid.y : mid.x) - r.c) > 0.6f) continue;
                float along = h ? mid.x : mid.y;
                if (along < r.a0 - 1f || along > r.a1 + 1f) continue;
                d.Normalize();
                return new Vector2(d.y, -d.x) * l.offset;
            }
            return Vector2.zero;
        }

        /// <summary>Point to steer at, a little further along the path, and the speed the next corner allows.</summary>
        float Follow(Vector3 me, float speed, out Vector3 aim)
        {
            if (_path.Count < 2) { aim = _manager.LastKnown; return Mathf.Min(8f, Flat(aim - me).magnitude * 0.5f); }
            float bestD = float.MaxValue, bestT = 0f; int seg = _at;
            for (int i = _at; i < Mathf.Min(_at + 3, _path.Count - 1); i++)
            {
                Vector3 a = _path[i], ab = Flat(_path[i + 1] - a);
                float t = Mathf.Clamp01(Vector3.Dot(Flat(me - a), ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
                float d = Flat(me - a - ab * t).sqrMagnitude;
                if (d < bestD) { bestD = d; seg = i; bestT = t; }
            }
            _at = seg;
            float ahead = 6f + Mathf.Max(0f, speed) * 0.5f, max = 30f;
            float toCorner = Flat(_path[seg + 1] - _path[seg]).magnitude * (1f - bestT);
            aim = _path[seg + 1];
            float left = ahead, run = toCorner;
            bool placed = false;
            if (left <= run) { aim = Vector3.Lerp(_path[seg], _path[seg + 1], bestT) + Flat(_path[seg + 1] - _path[seg]).normalized * left; placed = true; }
            for (int i = seg + 1; i < _path.Count; i++)
            {
                bool end = i == _path.Count - 1;
                float turn = end ? 90f : Vector3.Angle(Flat(_path[i] - _path[i - 1]), Flat(_path[i + 1] - _path[i]));
                if (turn > 25f) max = Mathf.Min(max, Mathf.Sqrt((end ? 4f : 60f) + 2f * 6f * Mathf.Max(0f, run - 4f)));
                if (end) { if (!placed) aim = _path[i]; break; }
                float len = Flat(_path[i + 1] - _path[i]).magnitude;
                if (!placed && left <= run + len) { aim = _path[i] + Flat(_path[i + 1] - _path[i]).normalized * (left - run); placed = true; }
                run += len;
                if (run > 120f && placed) break;
            }
            return max;
        }

        /// <summary>Something ahead that is not the suspect: go round it on the freer side.</summary>
        void Avoid(float speed, float suspectDist, ref float steer, ref float want)
        {
            Vector3 fwd = transform.forward, from = transform.position + Vector3.up * 0.8f + fwd * (_car.HalfLength + 0.5f);
            float reach = 5f + Mathf.Max(0f, speed) * 0.8f;
            if (!Physics.SphereCast(from, 0.75f, fwd, out var hit, reach, _manager.ObstacleMask, QueryTriggerInteraction.Ignore)) return;
            if (hit.rigidbody == _car.Body || _manager.IsSuspect(hit.collider) || hit.distance > suspectDist) return;
            float Free(float a) => Physics.SphereCast(from, 0.75f, Quaternion.Euler(0f, a, 0f) * fwd, out var h, reach + 4f, _manager.ObstacleMask, QueryTriggerInteraction.Ignore) ? h.distance : reach + 4f;
            float l = Free(-22f), r = Free(22f);
            float push = Mathf.Lerp(0.9f, 0.3f, hit.distance / reach);
            steer = Mathf.Clamp(steer + (l > r ? -push : push), -1f, 1f);
            if (Mathf.Max(l, r) < 5f) want = Mathf.Min(want, 3f + hit.distance);
            else want = Mathf.Min(want, 9f + hit.distance);
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        void OnCollisionEnter(Collision c)
        {
            if (_manager == null || Time.time < _nextRam || c.relativeVelocity.magnitude < 7f || !_manager.IsSuspect(c.collider)) return;
            // only the player's fault when they were the faster one
            if (_manager.SuspectVelocity.magnitude < Mathf.Abs(_car.ForwardSpeed) + 2f || c.rigidbody == null) return;
            _nextRam = Time.time + 3f;
            EventBus.Publish(new CrimeCommitted(CrimeKind.PoliceRammed, c.rigidbody.gameObject));
        }
    }
}
