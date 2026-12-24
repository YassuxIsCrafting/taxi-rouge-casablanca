using System.Collections.Generic;
using GTA.City;
using GTA.Core;
using GTA.Vehicles;
using UnityEngine;

namespace GTA.Traffic
{
    /// <summary>
    /// Keeps a ring of AI traffic around the player: spawns cars on lanes between minSpawn and maxSpawn metres away
    /// (only where the streamed ground already has colliders, never on top of another car), and recycles cars that
    /// drove off too far, reached a dead end or got stuck. Carjacked and wrecked cars are left alone (never despawned
    /// while someone drives them). Lives in City_Main next to the WorldStreamer.
    /// </summary>
    public sealed class TrafficManager : MonoBehaviour
    {
        public CityConfig config;
        [SerializeField] int maxCars = 32;
        [SerializeField] float minSpawn = 70f, maxSpawn = 220f, despawn = 280f;
        [SerializeField] int spawnPerSecond = 6;
        [SerializeField] int seed = 2026;

        readonly List<TrafficDriver> _cars = new();
        readonly List<GameObject> _wrecks = new();
        TrafficNetwork _net;
        System.Random _rng;
        Transform _player;
        float _budget;
        int _spawned;

        public int ActiveCount { get { int n = 0; foreach (var c in _cars) if (c != null && c.Active) n++; return n; } }
        public IReadOnlyList<TrafficDriver> Cars => _cars;
        public int MaxCars { get => maxCars; set => maxCars = value; }

        void Start()
        {
            TrafficDriver.ClearReservations();
            _rng = new System.Random(seed);
            if (config != null) _net = TrafficNetwork.For(CityRuntime.GetLayout(config.seed));
        }

        void Update()
        {
            if (_net == null || config == null || config.taxiPrefab == null) return;
            if (_player == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p == null) return; _player = p.transform; }
            Vector3 me = _player.position;

            for (int i = _cars.Count - 1; i >= 0; i--)
            {
                var d = _cars[i];
                if (d == null) { _cars.RemoveAt(i); continue; }
                var car = d.GetComponent<VehicleController>();
                if (car.HasDriver) { _cars.RemoveAt(i); continue; }                // the player took it: not traffic any more
                if (!d.Active) { _cars.RemoveAt(i); _wrecks.Add(d.gameObject); continue; }
                if (Flat(d.transform.position - me) > despawn) { Destroy(d.gameObject); _cars.RemoveAt(i); }
            }
            for (int i = _wrecks.Count - 1; i >= 0; i--)
            {
                var w = _wrecks[i];
                if (w == null) { _wrecks.RemoveAt(i); continue; }
                var car = w.GetComponent<VehicleController>();
                if (!car.HasDriver && Flat(w.transform.position - me) > despawn) { Destroy(w); _wrecks.RemoveAt(i); }
            }

            _budget = Mathf.Min(_budget + spawnPerSecond * Time.deltaTime, spawnPerSecond);
            int tries = 0;
            while (ActiveCount < maxCars && _budget >= 1f && tries++ < 12)
                if (TrySpawn(me)) _budget -= 1f;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        bool TrySpawn(Vector3 me)
        {
            _net.RandomPoint(_rng, out int lane, out int dir, out float along);
            Vector3 p = _net.Point(lane, dir, along);
            float d = Flat(p - me);
            if (d < minSpawn || d > maxSpawn) return false;
            var n = _net.NextNode(lane, dir, along, -1000f);   // keep clear of intersections
            if (n != null && Mathf.Abs(TrafficNetwork.AlongOf(_net.lanes[lane], n) - along) < _net.StopDistance(lane, n) + 4f) return false;
            if (!Physics.Raycast(p + Vector3.up * 5f, Vector3.down, 10f, LayerMask.GetMask(GameLayers.Road), QueryTriggerInteraction.Ignore)) return false; // sector not loaded
            if (Physics.CheckSphere(p + Vector3.up, 6f, LayerMask.GetMask(GameLayers.Vehicle, GameLayers.Player), QueryTriggerInteraction.Ignore)) return false;

            var model = config.PickCar(_rng, false, _net.lanes[lane].road.Half);
            var go = config.SpawnCar(model, _rng, p, Quaternion.identity, transform);
            go.name = $"Traffic_{_spawned}";
            var driver = go.AddComponent<TrafficDriver>();
            driver.Init(_net, lane, dir, along, seed * 7919 + _spawned++, model != null ? model.minRoadHalf : 0f);
            _cars.Add(driver);
            return true;
        }
    }
}
