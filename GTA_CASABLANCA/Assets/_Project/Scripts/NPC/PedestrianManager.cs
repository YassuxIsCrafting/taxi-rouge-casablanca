using System.Collections.Generic;
using GTA.City;
using GTA.Core;
using UnityEngine;

namespace GTA.NPC
{
    /// <summary>
    /// Keeps a crowd around the player: pedestrians spawn on sidewalk loops between minSpawn and maxSpawn metres
    /// away (only where the streamed ground already exists), and are recycled when far away or after being knocked
    /// down. Lives in City_Main.
    /// </summary>
    public sealed class PedestrianManager : MonoBehaviour
    {
        public CityConfig config;
        public GameObject[] prefabs;
        [SerializeField] int maxPeds = 40;
        [SerializeField] float minSpawn = 25f, maxSpawn = 110f, despawn = 150f;
        [SerializeField] int spawnPerSecond = 8;
        [SerializeField] int seed = 1912;

        readonly List<PedestrianAgent> _peds = new();
        SidewalkNetwork _net;
        System.Random _rng;
        Transform _player;
        float _budget;
        int _spawned;

        public IReadOnlyList<PedestrianAgent> Pedestrians => _peds;
        public int Count => _peds.Count;
        public int MaxPeds { get => maxPeds; set => maxPeds = value; }

        void Start()
        {
            _rng = new System.Random(seed);
            if (config != null) _net = SidewalkNetwork.For(CityRuntime.GetLayout(config.seed));
        }

        void Update()
        {
            if (_net == null || prefabs == null || prefabs.Length == 0) return;
            if (_player == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p == null) return; _player = p.transform; }
            Vector3 me = _player.position;
            for (int i = _peds.Count - 1; i >= 0; i--)
            {
                var a = _peds[i];
                if (a == null) { _peds.RemoveAt(i); continue; }
                float d = Flat(a.transform.position - me);
                if (d > despawn || (a.Finished && d > 20f)) { Destroy(a.gameObject); _peds.RemoveAt(i); }
            }
            _budget = Mathf.Min(_budget + spawnPerSecond * Time.deltaTime, spawnPerSecond);
            int tries = 0;
            while (_peds.Count < maxPeds && _budget >= 1f && tries++ < 16)
                if (TrySpawn(me)) _budget -= 1f;
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        bool TrySpawn(Vector3 me)
        {
            var loop = _net.RandomLoop(_rng, out float s);
            var xz = SidewalkNetwork.PointOn(loop, s, 1, out _);
            var p = new Vector3(xz.x, 0.2f, xz.y);
            float d = Flat(p - me);
            if (d < minSpawn || d > maxSpawn) return false;
            if (!Physics.Raycast(p + Vector3.up * 3f, Vector3.down, 6f, LayerMask.GetMask(GameLayers.Road), QueryTriggerInteraction.Ignore)) return false;
            if (Physics.CheckSphere(p + Vector3.up, 1.2f, LayerMask.GetMask(GameLayers.NPC, GameLayers.Player, GameLayers.Building), QueryTriggerInteraction.Ignore)) return false;
            var prefab = prefabs[_rng.Next(prefabs.Length)];
            var go = Instantiate(prefab, p, Quaternion.identity, transform);
            go.name = $"Ped_{_spawned}";
            go.transform.localScale = Vector3.one * (0.94f + (float)_rng.NextDouble() * 0.12f);
            var agent = go.GetComponent<PedestrianAgent>();
            agent.Init(_net, loop, s, seed * 31 + _spawned++);
            _peds.Add(agent);
            return true;
        }
    }
}
