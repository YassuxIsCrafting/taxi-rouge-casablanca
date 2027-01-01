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
    /// theirs is a theft the police hears about. Homes: bought at their door, entered, slept in by the bed (to the evening or the
    /// morning, the taxi comes back to the kerb), and the game starts in front of the last one. Added by the HUD, which shows the prompt and reads the key.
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

        /// <summary>The home the player is in (null: outside).</summary>
        public Home Inside { get; private set; }
        public HomeInterior Room { get; private set; }

        const float DoorRange = 3.5f, InDoorRange = 1.5f, BedRange = 2f, Below = 60f;
        CityConfig _config; CityLayout _layout; Material _beaconMaterial;
        PlayerVehicleInteraction _player;
        VehicleController _was, _near;
        readonly HashSet<VehicleController> _stolen = new();
        Home _door; GameObject _beacon; MaterialPropertyBlock _mpb;
        float _nextLook; bool _busy;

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
                if (Array.IndexOf(Environment.GetCommandLineArgs(), "-oldview") < 0)              // -oldview : towards the square, as up to 0.4.0 (measurements)
                    _player.WarpTo(_player.transform.position, Quaternion.Euler(0f, 180f, 0f));      // the camera looks at the street and the taxi
            }
            if (spot != null) yield return ParkTaxi(spot);
            var args = Environment.GetCommandLineArgs(); int at = Array.IndexOf(args, "-home");      // -home villa : shows that home's inside (measurements)
            var shown = at >= 0 && at + 1 < args.Length ? Homes.Find(h => h.id == args[at + 1]) : null;
            if (shown != null) yield return Enter(shown);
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
            ShowBeacon(Inside != null || best < DoorRange + 1.5f ? null : close ?? Destination);          // not over the player at the door
            if (_player.IsDriving || _busy) return;
            if (Inside != null)
            {
                if (Flat(me - Room.bed.position) < BedRange) Prompt = DayNight.Hour is >= 6f and < 18f ? "Dormir jusqu'au soir" : "Dormir jusqu'au matin";
                else if (Flat(me - Room.door.position) < InDoorRange) Prompt = "Sortir";
                return;
            }
            if (close != null && best < DoorRange)
            {
                _door = close;
                Prompt = !Ownership.Owns(close.id) ? $"Acheter : {close.name} · {Dh(close.price)}" : $"Entrer : {close.name}";
                return;
            }
            if (Ownership.HasTaxi) return;
            var car = _player.FindNearestVehicle();
            if (car == null || car.Category != VehicleCategory.Taxi || !car.IsParked || _stolen.Contains(car) || car.GetComponent<TrafficDriver>() != null) return;
            _near = car; Prompt = $"Acheter ce taxi · {Dh(Ownership.TaxiPrice)}";
        }

        /// <summary>The buy key: buys what is here, goes in or out of a home, sleeps by the bed.</summary>
        public void Use()
        {
            if (_player == null || _layout == null || _busy || GameState.Paused) return;
            Look();
            if (Inside != null)
            {
                if (Flat(_player.transform.position - Room.bed.position) < BedRange) StartCoroutine(Sleep(Inside));
                else if (Flat(_player.transform.position - Room.door.position) < InDoorRange) StartCoroutine(Leave());
            }
            else if (_door != null)
            {
                if (Ownership.Owns(_door.id)) { if (Hunted()) Message?.Invoke("Sème d'abord la police !"); else StartCoroutine(Enter(_door)); }
                else if (Ownership.TryBuy(_door.id, _door.price)) Message?.Invoke($"{_door.name} : c'est chez toi ! Entre (B) : ta partie commencera ici.");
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

        IEnumerator Fade(float to, float speed) { while (Dark != to) { Dark = Mathf.MoveTowards(Dark, to, Time.deltaTime * speed); yield return null; } }

        void Hold(bool on)
        {
            _busy = on; if (on) Prompt = "";
            _player.GetComponent<PlayerCharacterController>().SetInputEnabled(!on);
        }

        /// <summary>The room is built under the building, its door under the real one, and only for as long as the player is in it.</summary>
        IEnumerator Enter(Home home)
        {
            var prefab = System.Array.Find(_config.interiors, p => p != null && p.name == "Home_" + home.id);
            if (prefab == null) { Debug.LogError("No interior for " + home.id); yield break; }
            Hold(true);
            yield return Fade(1f, 4f);
            var turn = Quaternion.LookRotation(home.inward);
            Room = Instantiate(prefab, home.door + Vector3.down * Below, turn).GetComponent<HomeInterior>();
            Physics.SyncTransforms();
            Inside = home; DayNight.Indoors = true;
            _player.RoomCamera(true); _player.WarpTo(Room.door.position + home.inward * 0.9f, turn);
            yield return new WaitForSeconds(0.3f);
            yield return Fade(0f, 3f);
            Hold(false);
        }

        IEnumerator Leave()
        {
            Hold(true);
            yield return Fade(1f, 4f);
            var home = Inside; Inside = null; DayNight.Indoors = false;
            _player.RoomCamera(false); _player.WarpTo(home.door, Quaternion.LookRotation(-home.inward));
            Destroy(Room.gameObject); Room = null;
            yield return new WaitForSeconds(0.3f);
            yield return Fade(0f, 3f);
            Hold(false);
        }

        void OnDestroy() { if (Inside != null) DayNight.Indoors = false; }

        IEnumerator Sleep(Home home)
        {
            Hold(true);
            yield return Fade(1f, 1.5f);
            bool day = DayNight.Hour is >= 6f and < 18f;
            DayNight.Hour = day ? 20f : 7f;
            if (Ownership.HasTaxi && !_player.IsDriving) yield return ParkTaxi(home);
            yield return new WaitForSeconds(0.8f);
            Message?.Invoke(day ? "Bonsoir ! Il est 20 h." : "Bonjour ! Il est 7 h.");
            yield return Fade(0f, 1.5f);
            Hold(false);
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
