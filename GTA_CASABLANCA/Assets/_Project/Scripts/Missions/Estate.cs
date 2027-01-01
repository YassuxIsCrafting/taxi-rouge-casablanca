using System;
using System.Collections;
using System.Collections.Generic;
using GTA.City;
using GTA.Core;
using GTA.Economy;
using GTA.Player;
using GTA.Traffic;
using GTA.Vehicles;
using UnityEngine;

namespace GTA.Missions
{
    /// <summary>
    /// What money buys. The player's taxi: one waits for sale by the start, any parked one can be bought too; taking one that is not
    /// theirs is a theft the police hears about. Homes: bought at their door, slept in (to the evening or the morning, the taxi
    /// comes back to the kerb), and the game starts in front of the last one. Added by the HUD, which shows the prompt and reads the key.
    /// </summary>
    public sealed class Estate : MonoBehaviour
    {
        public List<Home> Homes { get; private set; } = new();
        /// <summary>The player's taxi, or the one for sale by the start.</summary>
        public VehicleController Taxi { get; private set; }
        /// <summary>What the buy key does here ("" : nothing).</summary>
        public string Prompt { get; private set; } = "";
        /// <summary>GPS to the home picked in the menu.</summary>
        public RouteMap Route { get; private set; }
        public Home Destination { get; private set; }
        /// <summary>Black over the screen while sleeping, 0 to 1.</summary>
        public float Dark { get; private set; }
        public event Action<string> Message;
        /// <summary>Set by the HUD: the police is after the player.</summary>
        public Func<bool> Hunted = () => false;

        const float DoorRange = 3.5f;
        CityConfig _config; CityLayout _layout; Material _beaconMaterial;
        PlayerVehicleInteraction _player;
        VehicleController _was, _near;
        readonly HashSet<VehicleController> _stolen = new();
        Home _door; GameObject _beacon; MaterialPropertyBlock _mpb;
        float _nextLook; bool _asleep;

        public void Init(CityConfig config, Material beacon)
        {
            _config = config; _beaconMaterial = beacon;
            if (config == null) return;
            _layout = CityRuntime.GetLayout(config.seed);
            Homes = HomeListings.For(_layout);
        }

        IEnumerator Start()
        {
            while (_player == null)
            {
                var p = GameObject.FindGameObjectWithTag("Player"); if (p != null) _player = p.GetComponent<PlayerVehicleInteraction>();
                if (_player == null) yield return null;
            }
            if (_layout == null) yield break;
            var home = Homes.Find(h => h.id == Ownership.LastHome);
            if (home != null) _player.WarpTo(home.door, Quaternion.LookRotation(-home.inward));
            Home spot = home;
            if (spot == null)
            {
                var s = _layout.spawn; var block = _layout.blocks.Find(b => b.rect.Contains(s.x, s.z));
                if (block != null) spot = HomeListings.At(block, 0, s.x);
                _player.WarpTo(_player.transform.position, Quaternion.Euler(0f, 180f, 0f));          // the camera looks at the street and the taxi
            }
            if (spot != null) yield return ParkTaxi(spot);
        }

        /// <summary>Puts the taxi at the first free place along the kerb, once the street is there.</summary>
        IEnumerator ParkTaxi(Home at)
        {
            int road = LayerMask.GetMask(GameLayers.Road), cars = LayerMask.GetMask(GameLayers.Vehicle);
            while (!Physics.Raycast(at.kerb + Vector3.up * 5f, Vector3.down, 10f, road, QueryTriggerInteraction.Ignore)) yield return new WaitForSeconds(0.2f);
            yield return new WaitForSeconds(0.5f);                                  // the parked cars come just after the ground
            var turn = Quaternion.LookRotation(at.along);
            for (int i = 0; i < 12; i++)
            {
                var p = at.kerb + at.along * ((i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 6f);
                if (!Physics.Raycast(p + Vector3.up * 5f, Vector3.down, 10f, road, QueryTriggerInteraction.Ignore)) continue;
                if (Physics.CheckBox(p + Vector3.up * 0.9f, new Vector3(1.1f, 0.6f, 2.5f), turn, cars, QueryTriggerInteraction.Ignore)) continue;
                if (Taxi != null && Taxi != _player.CurrentVehicle) Destroy(Taxi.gameObject);
                var go = Instantiate(_config.taxiPrefab, p, turn);
                go.name = "PlayerTaxi"; Taxi = go.GetComponent<VehicleController>();
                yield break;
            }
        }

        void Update()
        {
            if (_player == null || _layout == null) return;
            var car = _player.CurrentVehicle;
            if (car != _was) { _was = car; if (car != null) CheckTheft(car); }
            if (Destination != null && Flat(_player.transform.position - Destination.door) < 12f) { Destination = null; Route = null; }
            if (Time.time < _nextLook) return;
            _nextLook = Time.time + 0.1f;
            Look();
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
        static string Dh(long n) => $"{n:N0} DH".Replace(',', ' ');

        bool Mine(VehicleController car) => Ownership.HasTaxi && car == Taxi;

        void CheckTheft(VehicleController car)
        {
            if (car.Category != VehicleCategory.Taxi || Mine(car)) return;
            if (!_stolen.Add(car) || car.GetComponent<TrafficDriver>() != null) return;      // traffic reports its own carjacking
            Message?.Invoke("Ce taxi n'est pas à toi : c'est un vol !");
            EventBus.Publish(new CrimeCommitted(CrimeKind.Carjacking, car.gameObject));
        }

        void Look()
        {
            _near = null; _door = null; Prompt = "";
            var me = _player.transform.position; Home close = null; float best = 120f;
            foreach (var h in Homes) { float d = Flat(me - h.door); if (d < best) { best = d; close = h; } }
            ShowBeacon(best < DoorRange + 1.5f ? null : close ?? Destination);          // not over the player at the door
            if (_player.IsDriving || _asleep) return;
            if (close != null && best < DoorRange)
            {
                _door = close;
                Prompt = !Ownership.Owns(close.id) ? $"Acheter : {close.name} · {Dh(close.price)}" : DayNight.Hour is >= 6f and < 18f ? "Dormir jusqu'au soir" : "Dormir jusqu'au matin";
                return;
            }
            if (Ownership.HasTaxi) return;
            var car = _player.FindNearestVehicle();
            if (car == null || car.Category != VehicleCategory.Taxi || !car.IsParked || _stolen.Contains(car) || car.GetComponent<TrafficDriver>() != null) return;
            _near = car; Prompt = $"Acheter ce taxi · {Dh(Ownership.TaxiPrice)}";
        }

        /// <summary>The buy key: buys what is here, or goes to sleep at home.</summary>
        public void Use()
        {
            if (_player == null || _layout == null || _asleep || GameState.Paused) return;
            Look();
            if (_door != null)
            {
                if (Ownership.Owns(_door.id)) { if (Hunted()) Message?.Invoke("Sème d'abord la police !"); else StartCoroutine(Sleep(_door)); }
                else if (Ownership.TryBuy(_door.id, _door.price)) Message?.Invoke($"{_door.name} : c'est chez toi ! Ta partie commencera ici.");
                else Missing(_door.price);
            }
            else if (_near != null)
            {
                if (Ownership.TryBuyTaxi()) TakeOver(_near); else Missing(Ownership.TaxiPrice);
            }
            Look();
        }

        void Missing(long price) => Message?.Invoke($"Il te manque {Dh(price - PlayerMoney.Wallet.Balance)}.");

        void TakeOver(VehicleController car)
        {
            CityRuntime.TakeSpot(car.transform.position);                            // no second one when the street streams in again
            car.transform.SetParent(null, true);
            if (car.gameObject.scene != gameObject.scene) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(car.gameObject, gameObject.scene);
            if (Taxi != null && Taxi != car) Destroy(Taxi.gameObject);              // the one for sale by the start
            Taxi = car; car.name = "PlayerTaxi";
            Message?.Invoke("Le taxi est à toi ! Monte (E) : les clients t'appellent.");
        }

        IEnumerator Sleep(Home home)
        {
            _asleep = true; Prompt = "";
            var pc = _player.GetComponent<PlayerCharacterController>(); pc.SetInputEnabled(false);
            while (Dark < 1f) { Dark = Mathf.MoveTowards(Dark, 1f, Time.deltaTime * 1.5f); yield return null; }
            bool day = DayNight.Hour is >= 6f and < 18f;
            DayNight.Hour = day ? 20f : 7f;
            if (Ownership.HasTaxi && !_player.IsDriving) yield return ParkTaxi(home);
            yield return new WaitForSeconds(0.8f);
            Message?.Invoke(day ? "Bonsoir ! Il est 20 h." : "Bonjour ! Il est 7 h.");
            while (Dark > 0f) { Dark = Mathf.MoveTowards(Dark, 0f, Time.deltaTime * 1.5f); yield return null; }
            pc.SetInputEnabled(true); _asleep = false;
        }

        public void GoTo(Home home)
        {
            Destination = home; Route = new RouteMap(TrafficNetwork.For(_layout), home.kerb);
            Message?.Invoke($"GPS : {home.name} · {home.district}");
        }

        void ShowBeacon(Home home)
        {
            if (home == null) { if (_beacon != null) _beacon.SetActive(false); return; }
            if (_beacon == null)
            {
                _beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);        // gameplay beacon like the taxi's, not scenery
                _beacon.name = "HomeBeacon"; Destroy(_beacon.GetComponent<Collider>());
                _beacon.transform.localScale = new Vector3(1.8f, 4f, 1.8f);
                var r = _beacon.GetComponent<MeshRenderer>(); if (_beaconMaterial != null) r.sharedMaterial = _beaconMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; _mpb = new MaterialPropertyBlock();
            }
            _beacon.SetActive(true); _beacon.transform.position = home.door + Vector3.up * 3.9f;
            _mpb.SetColor("_BaseColor", Ownership.Owns(home.id) ? new Color(0.25f, 1f, 0.45f, 0.3f) : new Color(0.3f, 0.72f, 1f, 0.35f));
            _beacon.GetComponent<MeshRenderer>().SetPropertyBlock(_mpb);
        }
    }
}
