using GTA.Core;
using UnityEngine;

namespace GTA.NPC
{
    /// <summary>
    /// A pedestrian: walks around blocks on the sidewalk loops, pauses now and then, crosses the street at corners
    /// when no car is coming, steps aside for people in the way, runs from fast cars (and from anything ReactTo
    /// reports), and is knocked over when a car hits it. Kinematic body moved by script (cheap); the Animator gets
    /// the same Speed/Grounded parameters as the player, so the protagonist's clips drive it through Humanoid retargeting.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class PedestrianAgent : MonoBehaviour, INpcAgent
    {
        enum State { Walk, Pause, WaitToCross, Cross }

        const float RunSpeed = 5.2f, FleeTime = 3.5f, MaxFleeOffset = 2.5f;
        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");

        SidewalkNetwork _net;
        System.Random _rng;
        Rigidbody _rb;
        Animator _anim;
        SidewalkNetwork.Loop _loop;
        float _s; int _dir;
        State _state;
        float _walkSpeed, _speed, _timer, _blocked, _sideTimer, _side, _fleeTimer, _downTimer, _nextScan;
        Vector2 _offset, _fleeDir, _crossFrom, _crossTo, _heading;
        SidewalkNetwork.Loop _crossTarget;
        int _groundMask, _peopleMask, _vehicleMask;

        public NpcMood Mood { get; private set; } = NpcMood.Calm;
        public bool IsDown => Mood == NpcMood.Down;
        public bool Finished { get; private set; }
        public float Speed => _speed;
        public bool IsCrossing => _state == State.Cross;

        public void Init(SidewalkNetwork net, SidewalkNetwork.Loop loop, float s, int seed)
        {
            _net = net; _rng = new System.Random(seed); _loop = loop; _s = s;
            _dir = _rng.NextDouble() < 0.5 ? 1 : -1;
            _walkSpeed = 1.25f + (float)_rng.NextDouble() * 0.45f;
            _rb = GetComponent<Rigidbody>(); _rb.isKinematic = true;
            _anim = GetComponentInChildren<Animator>();
            _groundMask = LayerMask.GetMask("Default", GameLayers.Road, GameLayers.Terrain);
            _peopleMask = LayerMask.GetMask(GameLayers.NPC, GameLayers.Player);
            _vehicleMask = LayerMask.GetMask(GameLayers.Vehicle);
            _state = State.Walk;
            var p = SidewalkNetwork.PointOn(_loop, _s, _dir, out _heading);
            Place(p, _heading, true);
        }

        public void ReactTo(Vector3 eventPosition, float intensity)
        {
            if (IsDown) return;
            Vector3 away = transform.position - eventPosition; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = transform.right;
            Flee(new Vector2(away.x, away.z).normalized);
        }

        void Flee(Vector2 dir)
        {
            _fleeDir = dir; _fleeTimer = FleeTime; Mood = NpcMood.Fleeing;
            if (_state == State.Pause || _state == State.WaitToCross) _state = State.Walk;
        }

        void FixedUpdate()
        {
            if (_net == null || Finished) return;
            float dt = Time.fixedDeltaTime;
            if (IsDown)
            {
                _downTimer += dt;
                if (_downTimer > 8f) Finished = true;
                return;
            }
            if (Time.time >= _nextScan) { _nextScan = Time.time + 0.2f; ScanForDanger(); }

            float target = _walkSpeed;
            switch (_state)
            {
                case State.Pause:
                    target = 0f;
                    if ((_timer -= dt) <= 0f) _state = State.Walk;
                    break;
                case State.WaitToCross:
                    target = 0f;
                    if (!CarComing()) _state = State.Cross;
                    else if ((_timer -= dt) <= 0f) { _state = State.Walk; _dir = -_dir; }   // give up, walk back
                    break;
            }
            if (_fleeTimer > 0f) { target = RunSpeed; _fleeTimer -= dt; if (_fleeTimer <= 0f) Mood = NpcMood.Calm; }

            // someone in the way: stop, then step aside
            Vector3 fwd = transform.forward;
            if (target > 0f && Physics.SphereCast(transform.position + Vector3.up * 1f + fwd * 0.35f, 0.3f, fwd, out _, 0.9f, _peopleMask, QueryTriggerInteraction.Ignore))
            {
                _blocked += dt;
                if (_blocked > 1.0f) { _side = _rng.NextDouble() < 0.5 ? 0.8f : -0.8f; _sideTimer = 3f; _blocked = 0f; }
                else target = 0f;
            }
            else _blocked = 0f;

            _speed = Mathf.MoveTowards(_speed, target, (target > _speed ? 4f : 8f) * dt);
            Step(dt);
            _anim.SetFloat(SpeedId, _speed, 0.1f, dt);
            _anim.SetBool(GroundedId, true);
        }

        void Step(float dt)
        {
            Vector2 pos;
            if (_state == State.Cross)
            {
                Vector2 d = _crossTo - _crossFrom; float len = d.magnitude;
                _s += _speed * dt;
                if (_s >= len)
                {
                    _loop = _crossTarget; _s = SidewalkNetwork.SOf(_loop, _crossTo);
                    _dir = _rng.NextDouble() < 0.5 ? 1 : -1; _state = State.Walk;
                    pos = SidewalkNetwork.PointOn(_loop, _s, _dir, out _heading);
                }
                else { _heading = d / len; pos = _crossFrom + _heading * _s; }
            }
            else
            {
                float before = _s;
                int edgeBefore = Edge(before);
                _s += _dir * _speed * dt;
                int edgeAfter = Edge(_s);
                var oldHeading = _heading;
                pos = SidewalkNetwork.PointOn(_loop, _s, _dir, out _heading);
                if (edgeAfter != edgeBefore && _fleeTimer <= 0f) AtCorner(_dir > 0 ? edgeAfter : edgeBefore, oldHeading);
                else if (_state == State.Walk && _fleeTimer <= 0f && _rng.NextDouble() < dt / 25f) { _state = State.Pause; _timer = 1.5f + (float)_rng.NextDouble() * 4f; }
            }

            // flee / step-aside offset away from the path, decaying back when calm
            Vector2 right = new Vector2(_heading.y, -_heading.x);
            Vector2 wanted = Vector2.zero;
            if (_fleeTimer > 0f) wanted = _fleeDir * MaxFleeOffset;
            else if (_sideTimer > 0f) { _sideTimer -= dt; wanted = right * _side; }
            _offset = Vector2.MoveTowards(_offset, wanted, (_fleeTimer > 0f ? RunSpeed : 1.2f) * dt);
            Vector2 look = _fleeTimer > 0f ? _fleeDir : _heading;
            Place(pos + _offset, look, false);
        }

        int Edge(float s)
        {
            float p = Mathf.Repeat(s, _loop.perimeter), w = _loop.r.W, d = _loop.r.D;
            return p < w ? 0 : p < w + d ? 1 : p < 2 * w + d ? 2 : 3;
        }

        void AtCorner(int corner, Vector2 heading)
        {
            if (_state != State.Walk || _rng.NextDouble() > 0.3) return;
            var c = _loop.Corner(corner);
            if (!_net.CrossingFrom(c, heading, out var target, out var landing)) return;
            _crossFrom = c; _crossTo = landing; _crossTarget = target; _s = 0f;
            _state = State.WaitToCross; _timer = 6f;
        }

        bool CarComing()
        {
            Vector2 mid = (_crossFrom + _crossTo) * 0.5f;
            float radius = Vector2.Distance(_crossFrom, _crossTo) * 0.5f + 10f;
            foreach (var c in Physics.OverlapSphere(new Vector3(mid.x, 1f, mid.y), radius, _vehicleMask, QueryTriggerInteraction.Ignore))
            {
                var rb = c.attachedRigidbody;
                if (rb == null) continue;
                if (!rb.isKinematic && rb.linearVelocity.sqrMagnitude > 1f) return true;
                var traffic = rb.GetComponent<GTA.Traffic.TrafficDriver>();
                if (traffic != null && traffic.Active && traffic.Speed > 1f) return true;
            }
            return false;
        }

        /// <summary>Fast car heading this way (the player's car, a wreck): run sideways out of its path.</summary>
        void ScanForDanger()
        {
            foreach (var c in Physics.OverlapSphere(transform.position, 12f, _vehicleMask, QueryTriggerInteraction.Ignore))
            {
                var rb = c.attachedRigidbody;
                if (rb == null || rb.isKinematic) continue;
                Vector3 v = rb.linearVelocity; v.y = 0f;
                if (v.magnitude < 6f) continue;
                Vector3 toMe = transform.position - rb.position; toMe.y = 0f;
                if (Vector3.Dot(v.normalized, toMe.normalized) < 0.5f) continue;        // not coming at me
                Vector3 side = Vector3.Cross(Vector3.up, v.normalized);
                if (Vector3.Dot(side, toMe) < 0f) side = -side;                           // the side I'm already on
                Flee(new Vector2(side.x, side.z).normalized);
                return;
            }
        }

        void Place(Vector2 xz, Vector2 look, bool snap)
        {
            float y = transform.position.y;
            if (Physics.Raycast(new Vector3(xz.x, 3f, xz.y), Vector3.down, out var hit, 6f, _groundMask, QueryTriggerInteraction.Ignore)) y = hit.point.y;
            var pos = new Vector3(xz.x, y, xz.y);
            var rot = look.sqrMagnitude > 0.001f ? Quaternion.LookRotation(new Vector3(look.x, 0f, look.y)) : transform.rotation;
            if (!snap) rot = Quaternion.RotateTowards(transform.rotation, rot, 540f * Time.fixedDeltaTime);
            if (snap) { transform.SetPositionAndRotation(pos, rot); _rb.position = pos; _rb.rotation = rot; }
            else { _rb.MovePosition(pos); _rb.MoveRotation(rot); }
        }

        /// <summary>Hit by a moving car: knocked over (the body becomes physical for a few seconds, then is recycled).</summary>
        void OnCollisionEnter(Collision c)
        {
            if (IsDown || c.rigidbody == null || c.rigidbody.isKinematic || c.relativeVelocity.magnitude < 4f) return;
            Mood = NpcMood.Down;
            EventBus.Publish(new CrimeCommitted(CrimeKind.PedestrianHit, c.rigidbody.gameObject));
            _rb.isKinematic = false;
            _rb.constraints = RigidbodyConstraints.None;
            _rb.linearVelocity = c.rigidbody.linearVelocity * 0.8f + Vector3.up * 2.5f;
            _rb.angularVelocity = Random.onUnitSphere * 6f;
            if (_anim != null) _anim.SetFloat(SpeedId, 0f);
        }
    }
}
