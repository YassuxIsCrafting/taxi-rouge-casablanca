using System.Collections.Generic;
using GTA.Core;
using GTA.Vehicles;
using UnityEngine;

namespace GTA.Traffic
{
    /// <summary>
    /// AI driver of one traffic car. The car stays a kinematic body (cheap, smooth) moved along its lane:
    /// straight legs between intersections, a curve through each intersection. It keeps its distance to whatever
    /// is ahead (cars, the player), waits at the stop line until the intersection is free (one car at a time),
    /// and gives up when the player takes the car (carjacking) or hits it hard (it becomes a physics wreck).
    /// </summary>
    [RequireComponent(typeof(VehicleController))]
    public sealed class TrafficDriver : MonoBehaviour
    {
        const float Accel = 3f, Decel = 7f, Gap = 3.5f;
        static readonly Dictionary<int, TrafficDriver> Reservations = new();
        static readonly List<TrafficNetwork.Option> Opts = new();

        TrafficNetwork _net;
        System.Random _rng;
        VehicleController _car;
        Rigidbody _rb;
        int _lane, _dir;
        // current segment: quadratic Bezier a-c-b (straight when c is the midpoint)
        Vector3 _a, _c, _b; float _len, _s;
        bool _inTurn;
        TrafficNetwork.Node _nextNode;          // node at the end of the current leg (null: road end)
        int _toLane, _toDir; float _toAlong;    // chosen branch at that node
        int _heldNode = -1;
        float _speed, _stuck, _minRoadHalf;
        int _mask;

        public bool Active => enabled && !_finished;
        public bool Finished => _finished;
        public float Speed => _speed;
        public bool WaitingAtNode { get; private set; }
        bool _finished;

        public void Init(TrafficNetwork net, int lane, int dir, float along, int seed, float minRoadHalf = 0f)
        {
            _net = net; _rng = new System.Random(seed); _minRoadHalf = minRoadHalf;
            _car = GetComponent<VehicleController>(); _car.InTraffic = true; _rb = GetComponent<Rigidbody>();
            _mask = LayerMask.GetMask(GameLayers.Vehicle, GameLayers.Player, GameLayers.NPC);
            _lane = lane; _dir = dir;
            StartLeg(along);
            var p = Eval(0f, out var tan);
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(tan, Vector3.up));
            _rb.position = p; _rb.rotation = transform.rotation;
            _speed = _net.lanes[lane].speed * 0.6f;
        }

        void StartLeg(float along)
        {
            _inTurn = false;
            _nextNode = _net.NextNode(_lane, _dir, along);
            float endAlong = _nextNode != null
                ? TrafficNetwork.AlongOf(_net.lanes[_lane], _nextNode) - _dir * _net.StopDistance(_lane, _nextNode)
                : _net.End(_lane, _dir) - _dir * 6f;
            if ((endAlong - along) * _dir < 0.5f) endAlong = along + _dir * 0.5f;
            SetSegment(_net.Point(_lane, _dir, along), _net.Point(_lane, _dir, endAlong), null);
            if (_nextNode != null) ChooseBranch();
        }

        void ChooseBranch()
        {
            _net.Options(_nextNode, _lane, _dir, Opts);
            if (_minRoadHalf > 0f) Opts.RemoveAll(o => _net.lanes[o.road].road.Half < _minRoadHalf);   // buses keep to the wide roads
            if (Opts.Count == 0) { _toLane = -1; return; }
            // straight twice as likely as a given turn
            int total = 0; foreach (var o in Opts) total += o.straight ? 2 : 1;
            int pick = _rng.Next(total);
            foreach (var o in Opts)
            {
                pick -= o.straight ? 2 : 1;
                if (pick < 0) { _toLane = o.road; _toDir = o.dir; break; }
            }
        }

        void SetSegment(Vector3 a, Vector3 b, Vector3? c)
        {
            _a = a; _b = b; _c = c ?? (a + b) * 0.5f; _s = 0f;
            _len = 0f; Vector3 prev = a;
            for (int i = 1; i <= 8; i++) { var p = Bez(i / 8f); _len += Vector3.Distance(prev, p); prev = p; }
            _len = Mathf.Max(_len, 0.01f);
        }

        Vector3 Bez(float t) => (1 - t) * (1 - t) * _a + 2 * (1 - t) * t * _c + t * t * _b;
        Vector3 Eval(float s, out Vector3 tangent)
        {
            float t = Mathf.Clamp01(s / _len);
            tangent = (2 * (1 - t) * (_c - _a) + 2 * t * (_b - _c));
            if (tangent.sqrMagnitude < 1e-6f) tangent = _b - _a;
            tangent.y = 0f; tangent.Normalize();
            return Bez(t);
        }

        void FixedUpdate()
        {
            if (_net == null || _finished) return;
            if (_car.HasDriver)                                  // carjacked
            {
                Release(); _finished = true; _car.InTraffic = false; enabled = false;
                EventBus.Publish(new CrimeCommitted(CrimeKind.Carjacking, gameObject));
                return;
            }
            float dt = Time.fixedDeltaTime;
            float cruise = _net.lanes[_lane].speed;
            float remaining = _len - _s;

            // obstacle ahead: cars, the player
            float allowed = cruise;
            Vector3 fwd = transform.forward;
            Vector3 front = transform.position + Vector3.up * 0.8f + fwd * (_car.HalfLength + 0.27f);
            float look = _speed * 1.5f + 10f;
            if (Physics.BoxCast(front, new Vector3(_car.HalfWidth - 0.13f, 0.4f, 0.1f), fwd, out var hit, transform.rotation, look, _mask, QueryTriggerInteraction.Ignore)
                && hit.collider.attachedRigidbody != _rb)
                allowed = Mathf.Min(allowed, Mathf.Sqrt(2f * Decel * Mathf.Max(0f, hit.distance - Gap)));

            // intersection: hold it before entering, otherwise stop at the line
            WaitingAtNode = false;
            if (!_inTurn && _nextNode != null && _toLane >= 0 && remaining < 25f && _heldNode != _nextNode.id)
            {
                if (!TryReserve(_nextNode.id))
                {
                    float longer = Mathf.Max(0f, _car.HalfLength - 1.93f);          // the nose stops at the line, not the centre
                    allowed = Mathf.Min(allowed, Mathf.Sqrt(2f * Decel * Mathf.Max(0f, remaining - 0.5f - longer)));
                    WaitingAtNode = remaining < 3f + longer;
                }
            }
            if (_inTurn) allowed = Mathf.Min(allowed, 7f);

            _speed = _speed < allowed ? Mathf.Min(allowed, _speed + Accel * dt) : Mathf.Max(allowed, _speed - Decel * 1.5f * dt);
            _s += _speed * dt;

            if (_s >= _len) Advance();
            if (_finished) return;
            var pos = Eval(_s, out var tan);
            _rb.MovePosition(pos);
            _rb.MoveRotation(Quaternion.LookRotation(tan, Vector3.up));

            _stuck = _speed < 0.3f ? _stuck + dt : 0f;
            if (_stuck > 20f) Finish();   // gridlock safety: the manager recycles the car
        }

        void Advance()
        {
            float over = _s - _len;
            if (_inTurn)
            {
                Release();
                _lane = _toLane; _dir = _toDir;
                StartLeg(_toAlong);
            }
            else if (_nextNode != null && _toLane >= 0)
            {
                _net.Turn(_nextNode, _lane, _dir, _toLane, _toDir, out var a, out var c, out var b, out _toAlong);
                SetSegment(a, b, c);
                _inTurn = true;
            }
            else { Finish(); return; }     // end of the road: recycled by the manager
            _s = Mathf.Min(over, _len);
        }

        bool TryReserve(int node)
        {
            if (Reservations.TryGetValue(node, out var owner) && owner != null && owner != this && owner.Active) return false;
            Release();
            Reservations[node] = this; _heldNode = node;
            return true;
        }

        void Release()
        {
            if (_heldNode >= 0 && Reservations.TryGetValue(_heldNode, out var o) && o == this) Reservations.Remove(_heldNode);
            _heldNode = -1;
        }

        void Finish() { Release(); _finished = true; _car.InTraffic = false; }

        /// <summary>Hit hard by something dynamic (the player's car): the AI gives up and the car becomes a physics wreck.</summary>
        void OnCollisionEnter(Collision c)
        {
            if (_finished || c.rigidbody == null || c.rigidbody.isKinematic || c.relativeVelocity.magnitude < 3f) return;
            if (c.relativeVelocity.magnitude > 8f) EventBus.Publish(new CrimeCommitted(CrimeKind.CarRammed, c.rigidbody.gameObject));
            Vector3 v = transform.forward * _speed;
            Release(); _finished = true; _car.InTraffic = false;
            _rb.isKinematic = false;
            _rb.linearVelocity = v;
            enabled = false;
        }

        void OnDisable() => Release();
        public static void ClearReservations() => Reservations.Clear();
    }
}
