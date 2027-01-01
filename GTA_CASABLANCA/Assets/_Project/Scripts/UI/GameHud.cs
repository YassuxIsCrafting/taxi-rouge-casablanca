using GTA.City;
using GTA.Core;
using GTA.Economy;
using GTA.Missions;
using GTA.Player;
using GTA.Police;
using GTA.Traffic;
using GTA.Vehicles;
using UnityEngine;
using UnityEngine.UI;

namespace GTA.UI
{
    /// <summary>
    /// In-game HUD, built in code on Start: money and wanted stars (top right), objective + meter (top centre), messages, a
    /// round rotating minimap drawn from the city plan with the player's arrow and the objective's blip (bottom left), the
    /// district name over it, and the speed dial while driving (bottom right).
    /// </summary>
    public sealed class GameHud : MonoBehaviour
    {
        public CityConfig config;
        public TaxiJob job;
        public PoliceManager police;

        const float MapSize = 300f, MetresShown = 420f, MapPxPerMetre = 0.2f;   // texture: 5 m per pixel
        Text _money, _objective, _timer, _toast, _district, _speed;
        RectTransform _mapImage, _arrow, _blip;
        readonly System.Collections.Generic.List<RectTransform> _routeLines = new();
        readonly System.Collections.Generic.List<Vector2> _routePoints = new();
        RouteMap _shownRoute; float _routeCheck;
        CityLayout _layout;
        PlayerVehicleInteraction _player;
        Transform _cam;
        float _toastTime, _zoneCheck;
        long _shownMoney = -1;

        public string MoneyText => _money != null ? _money.text : "";
        public string ObjectiveText => _objective != null ? _objective.text : "";
        public string DistrictText => _district != null ? _district.text : "";
        /// <summary>Road distance left to the objective, in metres (0 without one).</summary>
        public float RouteMetres { get; private set; }
        public int RouteLineCount { get { int n = 0; foreach (var l in _routeLines) if (l.gameObject.activeSelf) n++; return n; } }
        /// <summary>Stars lit on screen.</summary>
        public int StarsShown { get; private set; }
        public string ToastText => _toast != null && _toast.enabled ? _toast.text : "";

        void Start()
        {
            if (config != null) _layout = CityRuntime.GetLayout(config.seed);
            _estate = gameObject.AddComponent<Estate>();
            _estate.Init(config, job != null ? job.markerMaterial : null);
            _estate.Message += Toast;
            if (police != null) _estate.Hunted = () => police.Wanted.Stars > 0;
            Build();
            if (job != null) job.Message += Toast;
            if (police != null) police.Message += Toast;
            PlayerMoney.Wallet.Changed += OnMoney;
            gameObject.AddComponent<PauseMenu>();
            _amb = gameObject.AddComponent<AudioSource>(); _amb.clip = ProceduralAudio.Ambience; _amb.loop = true; _amb.volume = 0.35f; _amb.spatialBlend = 0f; _amb.Play();
            _sfx = gameObject.AddComponent<AudioSource>(); _sfx.spatialBlend = 0f;
            Toast(Ownership.HasTaxi ? "Échap : pause, commandes et immobilier" : "Un taxi est à vendre juste à côté · Échap : pause et commandes");
            if (GameBootstrap.IsSmokeTest) StartCoroutine(SmokeReport());
        }

        System.Collections.IEnumerator SmokeReport()
        {
            for (int i = 1; i <= 3; i++)
            {
                float t0 = Time.realtimeSinceStartup; int f0 = Time.frameCount;
                yield return new WaitForSecondsRealtime(10f);
                float fps = (Time.frameCount - f0) / (Time.realtimeSinceStartup - t0);
                var p = GameObject.FindGameObjectWithTag("Player");
                bool ground = p != null && Physics.Raycast(p.transform.position + Vector3.up, Vector3.down, 5f);
                Debug.Log($"SMOKE {i}: fps={fps:F0} quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} drawn={RenderDefinition.Drawn.x}x{RenderDefinition.Drawn.y} view={GameSettings.ViewNames[GameSettings.ViewLevel]} cells={GTA.City.CityDetailStreamer.Loaded}/{GTA.City.CityDetailStreamer.Total} memory={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576}MB cars={FindObjectsByType<GTA.Vehicles.VehicleController>().Length} renderers={FindObjectsByType<Renderer>().Length} playerGround={ground} objective='{ObjectiveText}' money='{MoneyText}' district='{DistrictText}'");
            }
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath, "smoke.png"));
            yield return new WaitForSecondsRealtime(2f);
            Debug.Log("SMOKE DONE");
            Application.Quit();
        }

        void OnMoney(long o, long n)
        {
            if (n <= o || _toast == null) return;
            _sfx.PlayOneShot(ProceduralAudio.Chime, 0.8f);
            if (job == null) Toast($"+{n - o} DH");
        }

        AudioSource _amb, _sfx;

        void OnDestroy() { if (job != null) job.Message -= Toast; if (police != null) police.Message -= Toast; PlayerMoney.Wallet.Changed -= OnMoney; }

        public void Toast(string msg) { _toast.text = msg; _toast.enabled = true; _toastTime = 4f; }

        // ---- layout ---------------------------------------------------------------------------------------

        void Build()
        {
            var root = UiKit.Canvas(transform, "HUD Canvas", 10, false);
            Vector2 topRight = Vector2.one, top = new(0.5f, 1f);

            _moneyPill = UiKit.Pill(root, "Money", topRight, new Vector2(-40, -36), 64);
            UiKit.Icon(_moneyPill, "IconCoin", UiKit.Gold, 36);
            _money = UiKit.Label(_moneyPill, "Amount", "", 36, UiKit.Cream, TextAnchor.MiddleRight, true);

            _objectivePill = UiKit.Pill(root, "Objective", top, new Vector2(0, -36), 64);
            _objectiveIcon = UiKit.Icon(_objectivePill, "IconTaxi", UiKit.Gold, 38);
            _objective = UiKit.Label(_objectivePill, "Text", "", 28, UiKit.Cream, TextAnchor.MiddleCenter);
            _timerPill = UiKit.Pill(root, "Timer", top, new Vector2(0, -110), 52);
            _timerIcon = UiKit.Icon(_timerPill, "IconClock", UiKit.Cream, 28); _clock = _timerIcon.sprite; _pin = UiKit.Sprite("IconPin");
            _timer = UiKit.Label(_timerPill, "Text", "", 28, UiKit.Gold, TextAnchor.MiddleCenter, true);

            _toastPill = UiKit.Pill(root, "Toast", new Vector2(0.5f, 0.74f), Vector2.zero, 70);
            _toastGroup = _toastPill.gameObject.AddComponent<CanvasGroup>(); _toastGroup.alpha = 0f;
            _toast = UiKit.Label(_toastPill, "Text", "", 32, UiKit.Gold, TextAnchor.MiddleCenter, true);
            _toast.enabled = false;

            _promptPill = UiKit.Pill(root, "Prompt", new Vector2(0.5f, 0f), new Vector2(0, 150), 64);
            UiKit.Label(_promptPill, "Key", "B", 32, UiKit.Gold, TextAnchor.MiddleCenter, true);
            _prompt = UiKit.Label(_promptPill, "Text", "", 28, UiKit.Cream, TextAnchor.MiddleCenter);
            _dark = UiKit.Picture(root, "Sleep", null, Color.clear, 0); UiKit.Fill(_dark.rectTransform);

            // wanted stars, under the money
            for (int i = 0; i < _stars.Length; i++)
            {
                _stars[i] = UiKit.Picture(root, "Star", "Star", Color.white, 40f); _stars[i].enabled = false;
                UiKit.Place(_stars[i].rectTransform, topRight, new Vector2(-46 - i * 46, -112), new Vector2(40, 40));
            }

            // speed dial: three quarters of a ring, filled up to 160 km/h, more for the race cars
            _dial = UiKit.Picture(root, "Speed", "Disc", UiKit.Night, 0).rectTransform;
            UiKit.Place(_dial, new Vector2(1, 0), new Vector2(-44, 40), new Vector2(210, 210));
            Arc("Track", new Color(1f, 1f, 1f, 0.14f)).fillAmount = 0.75f;
            _gauge = Arc("Gauge", UiKit.Gold);
            _speed = UiKit.Label(_dial, "Value", "", 64, UiKit.Cream, TextAnchor.MiddleCenter, true);
            _speed.rectTransform.anchoredPosition = new Vector2(0, 8);
            UiKit.Label(_dial, "Unit", "km/h", 22, UiKit.Dim, TextAnchor.MiddleCenter).rectTransform.anchoredPosition = new Vector2(0, -42);
            _dial.gameObject.SetActive(false);

            // round minimap
            var rim = UiKit.Picture(root, "Minimap", "Disc", new Color(0.04f, 0.05f, 0.075f, 0.85f), 0).rectTransform;
            UiKit.Place(rim, Vector2.zero, new Vector2(40, 40), new Vector2(MapSize + 16, MapSize + 16));
            var disc = UiKit.Picture(rim, "Mask", "Disc", Color.white, MapSize + 9f);
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var frame = disc.rectTransform;
            var tex = _layout != null ? DrawMap(_layout) : Texture2D.grayTexture;
            _mapImage = new GameObject("Map", typeof(RectTransform), typeof(RawImage)).GetComponent<RectTransform>();
            _mapImage.SetParent(frame, false);
            var raw = _mapImage.GetComponent<RawImage>(); raw.texture = tex; raw.raycastTarget = false;
            _mapImage.anchorMin = _mapImage.anchorMax = new Vector2(0.5f, 0.5f);
            float scale = MapSize / (MetresShown * MapPxPerMetre);
            _mapImage.sizeDelta = new Vector2(tex.width, tex.height) * scale;
            _canvas = root.GetComponent<Canvas>();
            foreach (var h in _estate.Homes) { var b = Dot(frame, "Home", UiKit.Blue, 24f); b.GetComponent<Image>().sprite = UiKit.Sprite("IconHome"); _homeBlips.Add(b); }
            _taxiBlip = Dot(frame, "Taxi", UiKit.Gold, 26f); _taxiBlip.GetComponent<Image>().sprite = UiKit.Sprite("IconTaxi");
            _blip = Dot(frame, "Blip", UiKit.Gold, 20f);
            _arrow = Dot(frame, "Player", Color.white, 34f); _arrow.GetComponent<Image>().sprite = UiKit.Sprite("Arrow");
            UiKit.Fill(UiKit.Picture(rim, "Ring", "Ring", new Color(1f, 0.96f, 0.88f, 0.85f), 0).rectTransform);
            _north = UiKit.Picture(rim, "North", "Disc", UiKit.Red, 30).rectTransform;
            UiKit.Label(_north, "N", "N", 18, Color.white, TextAnchor.MiddleCenter, true);

            var place = UiKit.Pill(root, "District", new Vector2(0, 0), new Vector2(MapSize + 74, 48), 48);
            UiKit.Icon(place, "IconPin", UiKit.Red, 26);
            _district = UiKit.Label(place, "Text", "", 25, UiKit.Cream, TextAnchor.MiddleLeft, true);
        }

        Estate _estate; RectTransform _promptPill, _taxiBlip; Text _prompt; Image _dark;
        readonly System.Collections.Generic.List<RectTransform> _homeBlips = new();
        public string PromptText => _prompt != null ? _prompt.text : "";

        /// <summary>The ride's GPS first, then the one to a home.</summary>
        RouteMap CurrentRoute => job != null && job.Route != null ? job.Route : _estate.Route;

        /// <summary>Buy key and its prompt, the taxi and the homes on the minimap (owned ones stay on its edge), the night's sleep.</summary>
        void UpdateEstate(Vector3 me, float yaw, VehicleController car)
        {
            var kb = UnityEngine.InputSystem.Keyboard.current; var pad = UnityEngine.InputSystem.Gamepad.current;
            if (kb != null && kb.bKey.wasPressedThisFrame || pad != null && pad.rightShoulder.wasPressedThisFrame) _estate.Use();
            _prompt.text = _estate.Prompt; Set(_promptPill, _prompt.text != "");
            _dark.color = new Color(0f, 0f, 0f, _estate.Dark);
            _amb.volume = _estate.Inside != null ? 0.07f : 0.35f;                     // the street, heard from inside
            for (int i = 0; i < _homeBlips.Count; i++)
            {
                var h = _estate.Homes[i]; bool mine = Ownership.Owns(h.id);
                OnMap(_homeBlips[i], h.door, me, yaw, mine || h == _estate.Destination);
                _homeBlips[i].GetComponent<Image>().color = mine ? UiKit.Green : UiKit.Blue;
            }
            if (_estate.Taxi == null || _estate.Taxi == car) Set(_taxiBlip, false);
            else OnMap(_taxiBlip, _estate.Taxi.transform.position, me, yaw, Ownership.HasTaxi);
        }

        static void OnMap(RectTransform blip, Vector3 at, Vector3 me, float yaw, bool keep)
        {
            var d = at - me;
            Vector2 v = Quaternion.Euler(0, 0, yaw) * new Vector3(d.x, d.z, 0f) * (MapSize / MetresShown);
            Set(blip, keep || v.magnitude < MapSize * 0.47f);
            blip.anchoredPosition = Vector2.ClampMagnitude(v, MapSize * 0.47f);
        }

        RectTransform _moneyPill, _objectivePill, _timerPill, _toastPill, _dial, _north;
        CanvasGroup _toastGroup; Image _objectiveIcon, _gauge;
        float _moneyPulse; Canvas _canvas; Image _timerIcon; Sprite _clock, _pin;

        Image Arc(string name, Color color)
        {
            var i = UiKit.Picture(_dial, name, "Gauge", color, 190);
            i.type = Image.Type.Filled; i.fillMethod = Image.FillMethod.Radial360; i.fillOrigin = (int)Image.Origin360.Bottom; i.fillClockwise = true;
            i.rectTransform.localEulerAngles = new Vector3(0, 0, -45f);      // starts at the lower left
            return i;
        }

        static RectTransform Dot(Transform parent, string name, Color color, float size)
            => UiKit.Picture(parent, name, name == "Route" ? null : "Disc", color, size).rectTransform;

        /// <summary>Messages pop up and fade out; the money jumps when it changes; the panels hide when empty.</summary>
        void Animate(VehicleController car)
        {
            float dt = Time.deltaTime;
            float a = _toast.enabled && _toastTime > 0.3f ? 1f : 0f;
            _toastGroup.alpha = Mathf.MoveTowards(_toastGroup.alpha, a, dt * 5f);
            _toastPill.localScale = Vector3.one * Mathf.Lerp(0.88f, 1f, Mathf.SmoothStep(0f, 1f, _toastGroup.alpha));
            _moneyPulse = Mathf.MoveTowards(_moneyPulse, 0f, dt * 2.5f);
            _moneyPill.localScale = Vector3.one * (1f + 0.18f * _moneyPulse * _moneyPulse);
            Set(_objectivePill, _objective.text != ""); Set(_timerPill, _timer.text != ""); Set(_dial, car != null);
            if (car != null) _gauge.fillAmount = Mathf.Lerp(_gauge.fillAmount, 0.75f * Mathf.Clamp01(car.Speed * 3.6f / Mathf.Max(160f, car.MaxSpeed * 2.9f)), 1f - Mathf.Exp(-10f * dt));
        }

        static void Set(RectTransform rt, bool on) { if (rt.gameObject.activeSelf != on) rt.gameObject.SetActive(on); }

        /// <summary>Stars (blinking while the police has lost sight), arrest warning, police cars on the minimap.</summary>
        void UpdatePolice(Vector3 me, float yaw)
        {
            int stars = police.Wanted.Stars; StarsShown = stars;
            bool lit = police.SeenNow || police.Wanted.Escape <= 0.08f || Mathf.Repeat(Time.time * 2.5f, 1f) < 0.55f;
            for (int i = 0; i < _stars.Length; i++)
            {
                _stars[i].enabled = stars > 0;
                _stars[i].color = i < stars ? new Color(1f, 0.8f, 0.15f, lit ? 1f : 0.35f) : new Color(0f, 0f, 0f, 0.35f);
            }
            if (police.ArrestProgress > 0.05f) { _objective.text = "Arrestation en cours : fuis !"; _objectiveIcon.color = UiKit.Red; }
            int used = 0;
            foreach (var c in police.Cars)
            {
                if (c == null || !c.Chasing) continue;
                if (used == _policeBlips.Count) _policeBlips.Add(Dot(_blip.parent, "Police", Color.blue, 18f));
                var b = _policeBlips[used++]; b.gameObject.SetActive(true);
                var d = c.transform.position - me;
                b.anchoredPosition = Vector2.ClampMagnitude(Quaternion.Euler(0, 0, yaw) * new Vector3(d.x, d.z, 0f) * (MapSize / MetresShown), MapSize * 0.47f);
                b.GetComponent<Image>().color = (int)(Time.time * 4f) % 2 == 0 ? new Color(0.2f, 0.45f, 1f) : new Color(1f, 0.25f, 0.2f);
            }
            for (int i = used; i < _policeBlips.Count; i++) _policeBlips[i].gameObject.SetActive(false);
        }

        readonly Image[] _stars = new Image[WantedLevel.MaxStars];
        readonly System.Collections.Generic.List<RectTransform> _policeBlips = new();

        /// <summary>The city plan at 5 m per pixel: sea, blocks tinted by district, buildings, roads.</summary>
        public static Texture2D DrawMap(CityLayout l)
        {
            var b = l.bounds;
            int w = Mathf.CeilToInt(b.W * MapPxPerMetre), h = Mathf.CeilToInt(b.D * MapPxPerMetre);
            var px = new Color32[w * h];
            var land = new Color32(74, 72, 72, 255); var sea = new Color32(30, 74, 104, 255);
            for (int y = 0; y < h; y++) { float z = b.z0 + y / MapPxPerMetre; for (int x = 0; x < w; x++) px[y * w + x] = z > l.coastZ ? sea : land; }
            void Fill(RectF r, Color32 c)
            {
                int x0 = Mathf.Max(0, (int)((r.x0 - b.x0) * MapPxPerMetre)), x1 = Mathf.Min(w - 1, (int)((r.x1 - b.x0) * MapPxPerMetre));
                int y0 = Mathf.Max(0, (int)((r.z0 - b.z0) * MapPxPerMetre)), y1 = Mathf.Min(h - 1, (int)((r.z1 - b.z0) * MapPxPerMetre));
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[y * w + x] = c;
            }
            foreach (var bl in l.blocks) Fill(bl.rect, bl.zone switch
            {
                Zone.Park => new Color32(72, 108, 74, 255),
                Zone.Medina => new Color32(112, 92, 72, 255),
                Zone.Industrial or Zone.Port => new Color32(74, 78, 86, 255),
                Zone.Villas => new Color32(76, 88, 80, 255),
                _ => new Color32(66, 70, 80, 255),
            });
            foreach (var bd in l.buildings) Fill(bd.rect, new Color32(98, 102, 112, 255));
            foreach (var r in l.roads) Fill(r.Rect, new Color32(206, 200, 186, 255));
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }

        /// <summary>Redraws the GPS line on the map four times a second (at once for a new destination).</summary>
        void UpdateRoute(Vector3 me)
        {
            var route = CurrentRoute;
            _routeCheck -= Time.deltaTime;
            if (route == _shownRoute && (_routeCheck > 0f || route == null)) return;
            _shownRoute = route; _routeCheck = 0.25f;
            float metres = route != null ? route.Trace(me, _routePoints) : 0f;
            if (route == null || float.IsInfinity(metres)) { metres = 0f; _routePoints.Clear(); }
            RouteMetres = metres;

            const float width = 9f;
            float scale = MapSize / MetresShown;
            var b = _layout.bounds;
            int used = 0;
            for (int i = 1; i < _routePoints.Count; i++)
            {
                Vector2 p = (_routePoints[i - 1] - new Vector2(b.x0, b.z0)) * scale, q = (_routePoints[i] - new Vector2(b.x0, b.z0)) * scale;
                if ((q - p).sqrMagnitude < 0.01f) continue;
                if (used == _routeLines.Count)
                {
                    var line = Dot(_mapImage, "Route", new Color(0.10f, 0.52f, 1f), width);
                    line.anchorMin = line.anchorMax = Vector2.zero;               // map corner = city corner
                    line.GetComponent<Image>().raycastTarget = false;
                    _routeLines.Add(line);
                }
                var rt = _routeLines[used++];
                rt.gameObject.SetActive(true);
                rt.anchoredPosition = (p + q) * 0.5f;
                rt.sizeDelta = new Vector2((q - p).magnitude + width, width);     // + width: the corners join up
                rt.localEulerAngles = new Vector3(0f, 0f, Mathf.Atan2(q.y - p.y, q.x - p.x) * Mathf.Rad2Deg);
            }
            for (int i = used; i < _routeLines.Count; i++) _routeLines[i].gameObject.SetActive(false);
        }

        // ---- per frame ------------------------------------------------------------------------------------

        void LateUpdate()
        {
            if (_player == null) { var p = GameObject.FindGameObjectWithTag("Player"); if (p != null) _player = p.GetComponent<PlayerVehicleInteraction>(); }
            if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
            if (_canvas.enabled == GameState.Paused) _canvas.enabled = !GameState.Paused;      // the menu gets the whole screen

            long money = PlayerMoney.Wallet.Balance;
            if (money != _shownMoney) { if (_shownMoney >= 0) _moneyPulse = 1f; _shownMoney = money; _money.text = $"{money:N0} DH".Replace(',', ' '); }

            if (_toast.enabled && ((_toastTime -= Time.deltaTime) <= 0f || GameState.Paused)) _toast.enabled = false;

            if (job != null)
            {
                _objective.text = job.Objective;
                _objectiveIcon.color = job.Current == TaxiJob.Phase.ToDestination ? UiKit.Green : UiKit.Gold;
                string clock = job.Current == TaxiJob.Phase.ToDestination ? $"{Mathf.FloorToInt(job.TimeLeft / 60f)}:{Mathf.FloorToInt(job.TimeLeft % 60f):00}" : "";
                string metres = RouteMetres <= 0f ? "" : RouteMetres >= 1000f ? $"{RouteMetres / 1000f:0.0} km" : $"{Mathf.RoundToInt(RouteMetres / 10f) * 10} m";
                _timer.text = clock != "" && metres != "" ? $"{clock} · {metres}" : clock + metres;
                _timerIcon.sprite = clock != "" ? _clock : _pin;
                _timer.color = job.Current == TaxiJob.Phase.ToDestination && job.TimeLeft < 15f ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.85f, 0.3f);
            }

            if (_player == null) return;
            var car = _player.CurrentVehicle;
            _speed.text = car != null ? $"{Mathf.RoundToInt(car.Speed * 3.6f)}" : "";

            Vector3 me = car != null ? car.transform.position : _player.transform.position;
            if (_layout != null && (_zoneCheck -= Time.deltaTime) <= 0f)
            {
                _zoneCheck = 0.5f;
                _district.text = CityZones.TryZoneAt(_layout, me.x, me.z, out var zone) ? CityZones.Name(zone) : "Casablanca";
            }

            // minimap: north-up texture rotated so the camera's forward points up
            float yaw = _cam != null ? _cam.eulerAngles.y : 0f;
            if (_layout != null)
            {
                var b = _layout.bounds;
                _mapImage.pivot = new Vector2((me.x - b.x0) / b.W, (me.z - b.z0) / b.D);
                _mapImage.anchoredPosition = Vector2.zero;
                _mapImage.localEulerAngles = new Vector3(0, 0, yaw);
            }
            UpdateRoute(me);
            UpdateEstate(me, yaw, car);
            float heading = car != null ? car.transform.eulerAngles.y : _player.transform.eulerAngles.y;
            _arrow.localEulerAngles = new Vector3(0, 0, yaw - heading);
            _north.anchoredPosition = Quaternion.Euler(0, 0, yaw) * new Vector3(0f, MapSize * 0.5f + 4f, 0f);

            if (police != null) UpdatePolice(me, yaw);
            var target = (job != null ? job.Target : null) ?? _estate.Destination?.door;
            _blip.gameObject.SetActive(target.HasValue);
            if (target.HasValue)
            {
                var d = target.Value - me;
                var v = Quaternion.Euler(0, 0, yaw) * new Vector3(d.x, d.z, 0f) * (MapSize / MetresShown);
                _blip.anchoredPosition = Vector2.ClampMagnitude(v, MapSize * 0.47f);
                _blip.GetComponent<Image>().color = job == null || job.Target == null ? UiKit.Blue : job.Current == TaxiJob.Phase.ToClient ? new Color(1f, 0.85f, 0.2f) : new Color(0.3f, 1f, 0.45f);
            }
            Animate(car);
        }
    }
}
