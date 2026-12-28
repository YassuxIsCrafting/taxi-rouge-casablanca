using System;
using System.Collections.Generic;
using GTA.City;
using GTA.Core;
using GTA.Economy;
using GTA.Player;
using GTA.Traffic;
using GTA.Vehicles;
using UnityEngine;

namespace GTA.Police
{
    /// <summary>
    /// Runs the wanted level in City_Main: listens to crimes on the EventBus, sends one police car per star out of the
    /// streets around the player, tracks who can see them, and either loses them or arrests them (stopped with a police
    /// car next to them for 3 s: a fine, and the chase is over).
    /// </summary>
    public sealed class PoliceManager : MonoBehaviour
    {
        public CityConfig config;
        public GameObject policePrefab;
        [SerializeField] float minSpawn = 90f, maxSpawn = 180f, despawn = 260f;
        [SerializeField] int seed = 77;

        const float ArrestRange = 8.5f, ArrestSpeed = 2.5f, ArrestTime = 3f;

        public readonly WantedLevel Wanted = new();
        readonly List<PoliceCar> _cars = new();
        TrafficNetwork _net;
        System.Random _rng;
        PlayerVehicleInteraction _player;
        PlayerCharacterController _pc;
        Vector3 _routeGoal, _lastPos;
        float _nextLook, _nextRoute, _nextSpawn, _arrest;
        int _spawned;
        bool _seen;

        public event Action<string> Message;
        public IReadOnlyList<PoliceCar> Cars => _cars;
        public TrafficNetwork Net => _net;
        public RouteMap Route { get; private set; }
        public Vector3 LastKnown { get; private set; }
        public Vector3 SuspectPosition { get; private set; }
        public Vector3 SuspectVelocity { get; private set; }
        public bool SuspectInCar => _player != null && _player.CurrentVehicle != null;
        /// <summary>0 to 1 while the police is arresting the player.</summary>
        public float ArrestProgress => Mathf.Clamp01(_arrest / ArrestTime);
        public bool SeenNow => _seen;
        public int BuildingMask { get; private set; }
        public int ObstacleMask { get; private set; }

        void Awake()
        {
            BuildingMask = LayerMask.GetMask(GameLayers.Building);
            ObstacleMask = LayerMask.GetMask(GameLayers.Vehicle, GameLayers.NPC, GameLayers.Player, GameLayers.Building, GameLayers.Prop);
            _rng = new System.Random(seed);
        }

        void Start() { if (config != null) _net = TrafficNetwork.For(CityRuntime.GetLayout(config.seed)); }
        void OnEnable() { EventBus.Subscribe<CrimeCommitted>(OnCrime); Wanted.Changed += OnStars; }
        void OnDisable() { EventBus.Unsubscribe<CrimeCommitted>(OnCrime); Wanted.Changed -= OnStars; }

        public bool IsSuspect(Collider c)
        {
            if (_player == null) return false;
            var car = _player.CurrentVehicle;
            return car != null ? c.attachedRigidbody == car.Body : c.transform.IsChildOf(_player.transform);
        }

        void OnCrime(CrimeCommitted crime)
        {
            if (_player == null || _player.CurrentVehicle == null || crime.car != _player.CurrentVehicle.gameObject) return;
            Track(0f);
            LastKnown = SuspectPosition; _lastHeading = SuspectVelocity;
            Wanted.Report(crime.kind);
        }

        int _before;
        void OnStars(int stars)
        {
            if (stars > _before)
                Message?.Invoke(_before == 0 ? "La police te recherche ! Sème-la, ou arrête-toi." : $"Avis de recherche : {stars} étoiles");
            _before = stars;
            if (stars == 0) { foreach (var c in _cars) if (c != null) c.StandDown(); Route = null; _arrest = 0f; _seen = false; }
        }

        void Track(float dt)
        {
            var car = _player.CurrentVehicle;
            Vector3 p = car != null ? car.transform.position : _player.transform.position;
            if (car != null) SuspectVelocity = car.Body.linearVelocity;
            else if (dt > 0f) SuspectVelocity = Vector3.Lerp(SuspectVelocity, Vector3.ClampMagnitude((p - _lastPos) / dt, 12f), 0.2f);
            _lastPos = SuspectPosition = p;
        }

        void Update()
        {
            if (_net == null || policePrefab == null) return;
            if (_player == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player"); if (p == null) return;
                _player = p.GetComponent<PlayerVehicleInteraction>(); _pc = p.GetComponent<PlayerCharacterController>();
                _lastPos = p.transform.position;
                if (_player == null) return;
            }
            float dt = Time.deltaTime; if (dt <= 0f) return;
            Track(dt);
            Recycle();
            if (Wanted.Stars > 0)
            {
                if (Time.time >= _nextLook)
                {
                    _nextLook = Time.time + 0.2f; _seen = false;
                    foreach (var c in _cars) if (c != null && c.Look(SuspectPosition)) _seen = true;
                }
                if (_seen) { LastKnown = SuspectPosition; _lastHeading = SuspectVelocity; }
                else Search();
                UpdateRoute();
                if (Dispatched < Wanted.Stars && Time.time >= _nextSpawn) TrySpawn();
                UpdateArrest(dt);
            }
            if (Wanted.Tick(dt, _seen)) Message?.Invoke("Tu as semé la police.");
        }

        int Dispatched { get { int n = 0; foreach (var c in _cars) if (c != null && c.Chasing) n++; return n; } }

        /// <summary>A car got to where the player was last seen and found nobody: look in the streets around, first the way they were going.</summary>
        void Search()
        {
            if (Time.time < _nextSearch) return;
            _nextSearch = Time.time + 0.5f;
            bool there = false;
            foreach (var c in _cars) if (c != null && c.Chasing && Flat(c.transform.position - LastKnown) < 18f) there = true;
            if (!there) return;
            Vector3 from = LastKnown, heading = new Vector3(_lastHeading.x, 0f, _lastHeading.z);
            for (int k = 0; k < 600; k++)
            {
                _net.RandomPoint(_rng, out int lane, out int dir, out float along);
                Vector3 p = _net.Point(lane, dir, along), to = p - from;
                float d = Flat(to);
                if (d < 40f || d > 130f || (heading.magnitude > 2f && k < 400 && Vector3.Dot(to, heading) < 0f)) continue;
                LastKnown = p; _lastHeading = Vector3.zero;
                return;
            }
        }

        Vector3 _lastHeading; float _nextSearch;

        void UpdateRoute()
        {
            if (Route != null && (Time.time < _nextRoute || (LastKnown - _routeGoal).sqrMagnitude < 15f * 15f)) return;
            _nextRoute = Time.time + 0.6f; _routeGoal = LastKnown;
            Route = new RouteMap(_net, LastKnown);
        }

        void UpdateArrest(float dt)
        {
            bool held = false;
            if (SuspectVelocity.magnitude < ArrestSpeed)
                foreach (var c in _cars)
                    if (c != null && c.Seen && Flat(c.transform.position - SuspectPosition) < ArrestRange && Mathf.Abs(c.Car.ForwardSpeed) < 4f) held = true;
            _arrest = held ? _arrest + dt : Mathf.Max(0f, _arrest - 2f * dt);
            if (_arrest >= ArrestTime) Arrest();
        }

        void Arrest()
        {
            long fine = Math.Min(WantedLevel.Fine(Wanted.Stars), PlayerMoney.Wallet.Balance);
            if (_player.IsDriving) _player.ExitVehicle();
            PlayerMoney.Wallet.TrySpend(fine);
            Wanted.Clear();
            Message?.Invoke(fine > 0 ? $"Arrêté ! Amende : {fine} DH" : "Arrêté ! Plus un dirham en poche : simple avertissement.");
        }

        // ---- cars -----------------------------------------------------------------------------------------

        void Recycle()
        {
            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                var c = _cars[i];
                if (c == null) { _cars.RemoveAt(i); continue; }
                float d = Flat(c.transform.position - SuspectPosition);
                bool gone = d > despawn || (c.Chasing ? c.LostTime > 9f && d > 45f : c.CalmTime > 6f && (d > 45f || c.CalmTime > 40f && d > 15f));
                if (gone) { Destroy(c.gameObject); _cars.RemoveAt(i); }
            }
        }

        void TrySpawn()
        {
            int road = LayerMask.GetMask(GameLayers.Road), bodies = LayerMask.GetMask(GameLayers.Vehicle, GameLayers.Player, GameLayers.NPC);
            for (int k = 0; k < 40; k++)
            {
                _net.RandomPoint(_rng, out int lane, out int dir, out float along);
                Vector3 p = _net.Point(lane, dir, along);
                float d = Flat(p - SuspectPosition);
                if (d < minSpawn || d > maxSpawn) continue;
                var r = _net.lanes[lane].road;
                if (Vector3.Dot(TrafficNetwork.Heading(r, dir), SuspectPosition - p) < 0f) { dir = -dir; p = _net.Point(lane, dir, along); }   // facing the player
                if (!Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var ground, 10f, road, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckSphere(p + Vector3.up, 6f, bodies, QueryTriggerInteraction.Ignore)) continue;
                var go = Instantiate(policePrefab, ground.point + Vector3.up * 0.05f, Quaternion.LookRotation(TrafficNetwork.Heading(r, dir)), transform);
                go.name = $"Police_{_spawned}";
                var car = go.GetComponent<PoliceCar>();
                car.Init(this, _spawned++);
                _cars.Add(car);
                _nextSpawn = Time.time + 1.5f;
                return;
            }
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
