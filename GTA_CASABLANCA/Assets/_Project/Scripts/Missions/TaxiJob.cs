using System;
using System.Collections.Generic;
using GTA.City;
using GTA.Economy;
using GTA.NPC;
using GTA.Player;
using GTA.Traffic;
using GTA.Vehicles;
using UnityEngine;

namespace GTA.Missions
{
    /// <summary>
    /// Taxi rides, the game's first activity. Driving a red taxi puts the player on duty: a client waits at a kerb
    /// somewhere 120-350 m away; stop next to them to pick them up, then drive them to their address before the meter's
    /// time runs out. Fare: 30 DH + 20 DH per 100 m, +25 % tip when early. Leaving the taxi for 15 s cancels the ride.
    /// </summary>
    public sealed class TaxiJob : MonoBehaviour, IMission
    {
        public enum Phase { OffDuty, ToClient, ToDestination }

        public CityConfig config;
        public PedestrianManager peds;
        public Material markerMaterial;
        [Tooltip("Suitcases: one or two stand next to the waiting client, who carries them away at the end of the ride.")]
        public GameObject[] luggage;
        [SerializeField] int seed = 1955;

        public Phase Current { get; private set; }
        public Vector3 Pickup { get; private set; }
        public Vector3 Dropoff { get; private set; }
        public string PickupDistrict { get; private set; }
        public string DropDistrict { get; private set; }
        public float TimeLeft { get; private set; }
        public float TimeBudget { get; private set; }
        public int RidesDone { get; private set; }
        public long LastFare { get; private set; }
        public Vector3? Target => Current == Phase.ToClient ? Pickup : Current == Phase.ToDestination ? Dropoff : null;
        /// <summary>GPS to the current target (null off duty).</summary>
        public RouteMap Route { get; private set; }
        public string Objective { get; private set; } = "";
        public event Action<string> Message;

        public string Id => "taxi";
        public string Title => "Courses de taxi";
        public MissionState State => Current == Phase.OffDuty ? MissionState.Available : MissionState.Active;

        SidewalkNetwork _net;
        TrafficNetwork _roads;
        CityLayout _layout;
        System.Random _rng;
        PlayerVehicleInteraction _player;
        GameObject _client, _marker;
        readonly List<GameObject> _bags = new();
        readonly List<int> _bagKinds = new();
        Vector2 _pickupFacing, _dropWalk;
        float _offTaxi, _cooldown = 1.5f, _routeLength;
        MaterialPropertyBlock _mpb;

        void Start()
        {
            _rng = new System.Random(seed);
            if (config != null) { _layout = CityRuntime.GetLayout(config.seed); _net = SidewalkNetwork.For(_layout); _roads = TrafficNetwork.For(_layout); }
        }

        public void Begin() { if (Current == Phase.OffDuty) _cooldown = 0f; }
        public void Abort() => Cancel(null);

        void Update()
        {
            if (_net == null) return;
            if (_player == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p == null) return; _player = p.GetComponent<PlayerVehicleInteraction>(); if (_player == null) return; }
            var car = _player.CurrentVehicle;
            bool inTaxi = car != null && car.Category == VehicleCategory.Taxi;
            float dt = Time.deltaTime;

            if (Current != Phase.OffDuty)
            {
                if (inTaxi) _offTaxi = 0f;
                else if ((_offTaxi += dt) > 15f) { Cancel("Tu as quitté ton taxi : course annulée."); return; }
            }

            switch (Current)
            {
                case Phase.OffDuty:
                    Objective = inTaxi ? "En service : un client va appeler…" : Ownership.HasTaxi ? "Monte dans ton taxi (E) pour faire des courses." : "Achète un taxi (B) pour faire des courses.";
                    if (inTaxi && (_cooldown -= dt) <= 0f) NewClient(car.transform.position);
                    break;

                case Phase.ToClient:
                    Objective = inTaxi ? $"Va chercher le client · {PickupDistrict}" : "Remonte dans ton taxi !";
                    if (_client == null && Flat(_player.transform.position - Pickup) < 160f) SpawnClient();
                    if (inTaxi && Flat(car.transform.position - Pickup) < 9f && car.Speed < 2.5f) PickUp(car);
                    break;

                case Phase.ToDestination:
                    TimeLeft -= dt;
                    Objective = inTaxi ? $"Dépose le client · {DropDistrict}" : "Remonte dans ton taxi !";
                    if (TimeLeft <= 0f) { Cancel("Trop lent ! Le client descend sans payer."); return; }
                    if (inTaxi && Flat(car.transform.position - Dropoff) < 10f && car.Speed < 2.5f) Deliver();
                    break;
            }
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        public static long Fare(float routeMetres, float timeLeft, float budget)
        {
            long fare = 30 + (long)Mathf.Round(routeMetres / 100f * 20f);
            if (budget > 0f && timeLeft > budget * 0.4f) fare += (long)Mathf.Round(fare * 0.25f);
            return fare;
        }

        // ---- stops ----------------------------------------------------------------------------------------

        /// <summary>A kerb next to a sidewalk loop, on a road, at distance [min, max] from `from`.</summary>
        bool PickStop(Vector3 from, float min, float max, out Vector3 kerb, out Vector2 sidewalk, out string district)
        {
            for (int i = 0; i < 400; i++)
            {
                var loop = _net.RandomLoop(_rng, out float s);
                var z = loop.block.zone;
                if (z == Zone.Medina || z == Zone.Park || z == Zone.Place) continue;
                var p = SidewalkNetwork.PointOn(loop, s, 1, out var heading);
                // skip corners (crossings, turning cars)
                float edgeS = Mathf.Repeat(s, loop.perimeter);
                bool nearCorner = false;
                for (int c = 0; c < 4; c++) if (Mathf.Abs(edgeS - SidewalkNetwork.CornerS(loop, c)) < 10f) nearCorner = true;
                if (nearCorner) continue;
                var outward = new Vector2(heading.y, -heading.x);           // loops run counter-clockwise: right = outside
                var k = p + outward * (loop.block.sidewalk * 0.5f + 2.2f);
                bool onRoad = false;
                foreach (var r in _layout.roads) if (r.Rect.Contains(k.x, k.y)) { onRoad = true; break; }
                if (!onRoad) continue;
                float d = Vector2.Distance(k, new Vector2(from.x, from.z));
                if (d < min || d > max) continue;
                kerb = new Vector3(k.x, 0.1f, k.y); sidewalk = p; district = CityZones.Name(z);
                _pickupFacing = -outward;
                return true;
            }
            kerb = default; sidewalk = default; district = ""; return false;
        }

        void NewClient(Vector3 from)
        {
            if (!PickStop(from, 120f, 350f, out var kerb, out var sw, out var district)) { _cooldown = 2f; return; }
            var route = new RouteMap(_roads, kerb);
            if (float.IsInfinity(route.Trace(from, null))) { _cooldown = 0.5f; return; }      // no road there: try another kerb
            Route = route;
            Pickup = kerb; PickupDistrict = district; _clientSpot = sw; _clientFacing = _pickupFacing;
            Current = Phase.ToClient;
            ShowMarker(Pickup, new Color(1f, 0.82f, 0.2f, 0.35f));
            Message?.Invoke($"Un client t'attend · {district}");
        }

        Vector2 _clientSpot, _clientFacing;

        void SpawnClient()
        {
            if (peds == null || peds.prefabs == null || peds.prefabs.Length == 0) return;
            var y = Ground(_clientSpot);
            _client = Instantiate(peds.prefabs[_rng.Next(peds.prefabs.Length)], new Vector3(_clientSpot.x, y, _clientSpot.y),
                Quaternion.LookRotation(new Vector3(-_clientFacing.x, 0f, -_clientFacing.y)));   // facing the street
            _client.name = "TaxiClient";
            MakeProp(_client);
            if (luggage == null || luggage.Length == 0) return;
            var t = _client.transform; var turn = t.rotation * Quaternion.Euler(0f, 12f, 0f);
            for (int i = 0, n = _rng.Next(1, 3); i < n; i++)
            {
                int kind = _rng.Next(luggage.Length);
                var at = t.position + t.right * 0.58f + t.forward * 0.12f - turn * new Vector3(0.05f, 0f, 0.25f) * i;     // back to back, a hand apart
                var bag = Instantiate(luggage[kind], new Vector3(at.x, Ground(new Vector2(at.x, at.z)), at.z), turn);
                bag.name = "TaxiLuggage"; _bags.Add(bag); _bagKinds.Add(kind);
            }
        }

        static void MakeProp(GameObject go)
        {
            var agent = go.GetComponent<PedestrianAgent>(); if (agent != null) Destroy(agent);
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        static float Ground(Vector2 xz) =>
            Physics.Raycast(new Vector3(xz.x, 4f, xz.y), Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : 0.15f;

        void PickUp(VehicleController car)
        {
            if (_client != null) Destroy(_client);
            ClearBags();       // into the boot
            if (!PickStop(Pickup, 350f, 1000f, out var kerb, out var sw, out var district))
                PickStop(Pickup, 200f, 1400f, out kerb, out sw, out district);
            Dropoff = kerb; DropDistrict = district; _dropWalk = sw;
            Route = new RouteMap(_roads, Dropoff);
            _routeLength = Route.Trace(Pickup, null);
            if (float.IsInfinity(_routeLength)) _routeLength = Vector3.Distance(Pickup, Dropoff) * 1.35f;
            TimeBudget = TimeLeft = _routeLength / 10f + 25f;
            Current = Phase.ToDestination;
            ShowMarker(Dropoff, new Color(0.25f, 1f, 0.45f, 0.35f));
            Message?.Invoke($"Client à bord · direction {district}");
        }

        void Deliver()
        {
            LastFare = Fare(_routeLength, TimeLeft, TimeBudget);
            PlayerMoney.Wallet.Add(LastFare);
            RidesDone++;
            bool tip = TimeLeft > TimeBudget * 0.4f;
            // the client gets out and walks to the sidewalk
            if (peds != null && peds.prefabs != null && peds.prefabs.Length > 0)
            {
                var go = Instantiate(peds.prefabs[_rng.Next(peds.prefabs.Length)], new Vector3(Dropoff.x, Ground(new Vector2(Dropoff.x, Dropoff.z)), Dropoff.z), Quaternion.identity);
                MakeProp(go);
                go.AddComponent<WalkOff>().to = new Vector3(_dropWalk.x, 0f, _dropWalk.y);
                for (int i = 0; i < _bagKinds.Count; i++) go.AddComponent<Carried>().Take(Instantiate(luggage[_bagKinds[i]], go.transform), i == 0);
            }
            Message?.Invoke(tip ? $"Course payée : +{LastFare} DH (pourboire compris)" : $"Course payée : +{LastFare} DH");
            EndRide(4f);
        }

        void Cancel(string why)
        {
            if (Current == Phase.OffDuty) return;
            if (why != null) Message?.Invoke(why);
            EndRide(8f);
        }

        void ClearBags() { foreach (var b in _bags) if (b != null) Destroy(b); _bags.Clear(); }

        void EndRide(float cooldown)
        {
            if (_client != null) Destroy(_client);
            ClearBags(); _bagKinds.Clear();
            if (_marker != null) _marker.SetActive(false);
            Route = null;
            Current = Phase.OffDuty; _cooldown = cooldown; _offTaxi = 0f; TimeLeft = 0f;
        }

        void ShowMarker(Vector3 at, Color color)
        {
            if (_marker == null)
            {
                _marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);     // gameplay beacon, not scenery
                _marker.name = "TaxiMarker";
                Destroy(_marker.GetComponent<Collider>());
                _marker.transform.localScale = new Vector3(4f, 25f, 4f);
                var r = _marker.GetComponent<MeshRenderer>();
                if (markerMaterial != null) r.sharedMaterial = markerMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _mpb = new MaterialPropertyBlock();
            }
            _marker.SetActive(true);
            _marker.transform.position = new Vector3(at.x, 24f, at.z);
            _mpb.SetColor("_BaseColor", color);
            _marker.GetComponent<MeshRenderer>().SetPropertyBlock(_mpb);
        }

        /// <summary>A suitcase hanging from a hand, upright whatever the arm does.</summary>
        sealed class Carried : MonoBehaviour
        {
            const float Handle = 0.475f;       // height of the handle above the suitcase's feet
            Transform _hand, _bag; float _side;
            public void Take(GameObject bag, bool right)
            {
                _side = right ? 0.06f : -0.06f;
                _bag = bag.transform; bag.name = "TaxiLuggage";
                var a = GetComponentInChildren<Animator>();
                _hand = a != null && a.isHuman ? a.GetBoneTransform(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand) : null;
                if (_hand == null) { Destroy(bag); enabled = false; }
            }
            void LateUpdate()
            {
                _bag.SetPositionAndRotation(_hand.position + transform.right * _side - Vector3.up * (Handle + 0.08f), transform.rotation * Quaternion.Euler(0f, 90f, 0f));
            }
        }

        /// <summary>Tiny helper: a dropped-off client walks to the sidewalk, then disappears.</summary>
        sealed class WalkOff : MonoBehaviour
        {
            public Vector3 to;
            float _t;
            void Start() { to.y = transform.position.y; var a = GetComponentInChildren<Animator>(); if (a != null) a.SetFloat("Speed", 1.3f); }
            void Update()
            {
                var d = to - transform.position; d.y = 0f;
                if (d.magnitude > 0.3f) { transform.rotation = Quaternion.LookRotation(d); transform.position += d.normalized * 1.3f * Time.deltaTime; }
                else { var a = GetComponentInChildren<Animator>(); if (a != null) a.SetFloat("Speed", 0f); }
                if ((_t += Time.deltaTime) > 8f) Destroy(gameObject);
            }
        }
    }
}
