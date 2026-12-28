using GTA.City;
using GTA.Core;
using GTA.Economy;
using GTA.Missions;
using GTA.Player;
using GTA.Police;
using GTA.Traffic;
using UnityEngine;
using UnityEngine.UI;

namespace GTA.UI
{
    /// <summary>
    /// In-game HUD, built in code on Start: money (top right), objective + meter (top centre), messages, a rotating
    /// minimap drawn from the city plan with the player's arrow and the objective's blip (bottom left), the district
    /// name under it, and the speed while driving (bottom right).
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
            Build();
            if (job != null) job.Message += Toast;
            if (police != null) police.Message += Toast;
            PlayerMoney.Wallet.Changed += OnMoney;
            gameObject.AddComponent<PauseMenu>();
            _amb = gameObject.AddComponent<AudioSource>(); _amb.clip = ProceduralAudio.Ambience; _amb.loop = true; _amb.volume = 0.35f; _amb.spatialBlend = 0f; _amb.Play();
            _sfx = gameObject.AddComponent<AudioSource>(); _sfx.spatialBlend = 0f;
            Toast("Monte dans un taxi rouge (E) · Échap : pause et commandes");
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
                Debug.Log($"SMOKE {i}: fps={fps:F0} cars={FindObjectsByType<GTA.Vehicles.VehicleController>().Length} renderers={FindObjectsByType<Renderer>().Length} playerGround={ground} objective='{ObjectiveText}' money='{MoneyText}' district='{DistrictText}'");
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
            var canvas = new GameObject("HUD Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvas.transform.SetParent(transform, false);
            var c = canvas.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 10;
            var sc = canvas.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;
            var root = canvas.transform;

            _money = Label(root, "Money", new Vector2(1, 1), new Vector2(-40, -40), 46, TextAnchor.UpperRight, new Color(0.55f, 0.95f, 0.55f));
            _objective = Label(root, "Objective", new Vector2(0.5f, 1), new Vector2(0, -40), 32, TextAnchor.UpperCenter, Color.white);
            _timer = Label(root, "Timer", new Vector2(0.5f, 1), new Vector2(0, -90), 40, TextAnchor.UpperCenter, new Color(1f, 0.85f, 0.3f));
            _toast = Label(root, "Toast", new Vector2(0.5f, 0.72f), Vector2.zero, 40, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.5f));
            _toast.enabled = false;
            _speed = Label(root, "Speed", new Vector2(1, 0), new Vector2(-40, 40), 54, TextAnchor.LowerRight, Color.white);

            // wanted stars, under the money
            var star = Star();
            for (int i = 0; i < _stars.Length; i++)
            {
                var rt = Dot(root, "Star", Color.white, 44f);
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1); rt.anchoredPosition = new Vector2(-40 - i * 50, -104);
                _stars[i] = rt.GetComponent<Image>(); _stars[i].sprite = star; _stars[i].raycastTarget = false; _stars[i].enabled = false;
            }

            // minimap
            var frame = new GameObject("Minimap", typeof(RectTransform), typeof(Image), typeof(RectMask2D)).GetComponent<RectTransform>();
            frame.SetParent(root, false);
            frame.anchorMin = frame.anchorMax = frame.pivot = Vector2.zero;
            frame.anchoredPosition = new Vector2(40, 80); frame.sizeDelta = new Vector2(MapSize, MapSize);
            frame.GetComponent<Image>().color = new Color(0.12f, 0.2f, 0.32f, 0.9f);
            var tex = _layout != null ? DrawMap(_layout) : Texture2D.grayTexture;
            _mapImage = new GameObject("Map", typeof(RectTransform), typeof(RawImage)).GetComponent<RectTransform>();
            _mapImage.SetParent(frame, false);
            _mapImage.GetComponent<RawImage>().texture = tex;
            _mapImage.anchorMin = _mapImage.anchorMax = new Vector2(0.5f, 0.5f);
            float scale = MapSize / (MetresShown * MapPxPerMetre);
            _mapImage.sizeDelta = new Vector2(tex.width, tex.height) * scale;
            _blip = Dot(frame, "Blip", new Color(1f, 0.85f, 0.2f), 16f);
            _arrow = Dot(frame, "Player", new Color(1f, 0.95f, 0.8f), 30f);
            _arrow.GetComponent<Image>().sprite = Triangle();
            _district = Label(root, "District", new Vector2(0, 0), new Vector2(40, 40), 28, TextAnchor.LowerLeft, Color.white);
        }

        static Text Label(Transform parent, string name, Vector2 anchor, Vector2 pos, int size, TextAnchor align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text), typeof(Shadow));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = new Vector2(1100, 70);
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); t.fontSize = size; t.alignment = align; t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.raycastTarget = false;
            go.GetComponent<Shadow>().effectDistance = new Vector2(2, -2);
            return t;
        }

        static RectTransform Dot(Transform parent, string name, Color color, float size)
        {
            var rt = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(size, size);
            rt.GetComponent<Image>().color = color;
            return rt;
        }

        static Sprite Star()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int inside = 0;                                     // 4 x 4 samples: smooth edges
                for (int k = 0; k < 16; k++)
                {
                    float px = x + (k % 4 + 0.5f) / 4f - n * 0.5f, py = y + (k / 4 + 0.5f) / 4f - n * 0.5f;
                    float a = Mathf.Repeat(Mathf.Atan2(px, py), Mathf.PI * 0.4f); a = Mathf.Min(a, Mathf.PI * 0.4f - a);   // 0 at a tip, 36 deg in a notch
                    float edge = 31f * 0.309f / Mathf.Cos(Mathf.PI * 0.4f - a);      // straight edge from tip to notch (pentagram)
                    if (px * px + py * py < edge * edge) inside++;
                }
                t.SetPixel(x, y, new Color(1f, 1f, 1f, inside / 16f));
            }
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }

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
            if (police.ArrestProgress > 0.05f) { _objective.text = "Arrestation en cours : fuis !"; }
            int used = 0;
            foreach (var c in police.Cars)
            {
                if (c == null || !c.Chasing) continue;
                if (used == _policeBlips.Count) _policeBlips.Add(Dot(_blip.parent, "Police", Color.blue, 14f));
                var b = _policeBlips[used++]; b.gameObject.SetActive(true);
                var d = c.transform.position - me;
                b.anchoredPosition = Vector2.ClampMagnitude(Quaternion.Euler(0, 0, yaw) * new Vector3(d.x, d.z, 0f) * (MapSize / MetresShown), MapSize * 0.47f);
                b.GetComponent<Image>().color = (int)(Time.time * 4f) % 2 == 0 ? new Color(0.2f, 0.45f, 1f) : new Color(1f, 0.25f, 0.2f);
            }
            for (int i = used; i < _policeBlips.Count; i++) _policeBlips[i].gameObject.SetActive(false);
        }

        readonly Image[] _stars = new Image[WantedLevel.MaxStars];
        readonly System.Collections.Generic.List<RectTransform> _policeBlips = new();

        static Sprite Triangle()
        {
            var t = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                t.SetPixel(x, y, Mathf.Abs(x - 15.5f) < (31 - y) * 0.5f ? Color.white : Color.clear);
            t.Apply();
            return Sprite.Create(t, new Rect(0, 0, 32, 32), new Vector2(0.5f, 0.5f));
        }

        /// <summary>The city plan at 5 m per pixel: sea, blocks tinted by district, buildings, roads.</summary>
        public static Texture2D DrawMap(CityLayout l)
        {
            var b = l.bounds;
            int w = Mathf.CeilToInt(b.W * MapPxPerMetre), h = Mathf.CeilToInt(b.D * MapPxPerMetre);
            var px = new Color32[w * h];
            var land = new Color32(214, 200, 168, 255); var sea = new Color32(40, 92, 140, 255);
            for (int y = 0; y < h; y++) { float z = b.z0 + y / MapPxPerMetre; for (int x = 0; x < w; x++) px[y * w + x] = z > l.coastZ ? sea : land; }
            void Fill(RectF r, Color32 c)
            {
                int x0 = Mathf.Max(0, (int)((r.x0 - b.x0) * MapPxPerMetre)), x1 = Mathf.Min(w - 1, (int)((r.x1 - b.x0) * MapPxPerMetre));
                int y0 = Mathf.Max(0, (int)((r.z0 - b.z0) * MapPxPerMetre)), y1 = Mathf.Min(h - 1, (int)((r.z1 - b.z0) * MapPxPerMetre));
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[y * w + x] = c;
            }
            foreach (var bl in l.blocks) Fill(bl.rect, bl.zone switch
            {
                Zone.Park => new Color32(110, 160, 90, 255),
                Zone.Medina => new Color32(225, 205, 170, 255),
                Zone.Industrial or Zone.Port => new Color32(170, 168, 160, 255),
                Zone.Villas => new Color32(205, 210, 180, 255),
                _ => new Color32(232, 226, 210, 255),
            });
            foreach (var bd in l.buildings) Fill(bd.rect, new Color32(178, 166, 146, 255));
            foreach (var r in l.roads) Fill(r.Rect, new Color32(70, 72, 78, 255));
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
        }

        /// <summary>Redraws the GPS line on the map four times a second (at once for a new destination).</summary>
        void UpdateRoute(Vector3 me)
        {
            var route = job != null ? job.Route : null;
            _routeCheck -= Time.deltaTime;
            if (route == _shownRoute && (_routeCheck > 0f || route == null)) return;
            _shownRoute = route; _routeCheck = 0.25f;
            float metres = route != null ? route.Trace(me, _routePoints) : 0f;
            if (route == null || float.IsInfinity(metres)) { metres = 0f; _routePoints.Clear(); }
            RouteMetres = metres;

            const float width = 7f;
            float scale = MapSize / MetresShown;
            var b = _layout.bounds;
            int used = 0;
            for (int i = 1; i < _routePoints.Count; i++)
            {
                Vector2 p = (_routePoints[i - 1] - new Vector2(b.x0, b.z0)) * scale, q = (_routePoints[i] - new Vector2(b.x0, b.z0)) * scale;
                if ((q - p).sqrMagnitude < 0.01f) continue;
                if (used == _routeLines.Count)
                {
                    var line = Dot(_mapImage, "Route", new Color(0.2f, 0.75f, 1f), width);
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

            long money = PlayerMoney.Wallet.Balance;
            if (money != _shownMoney) { _shownMoney = money; _money.text = $"{money:N0} DH".Replace(',', ' '); }

            if (_toast.enabled && ((_toastTime -= Time.deltaTime) <= 0f || GameState.Paused)) _toast.enabled = false;

            if (job != null)
            {
                _objective.text = job.Objective;
                string clock = job.Current == TaxiJob.Phase.ToDestination ? $"{Mathf.FloorToInt(job.TimeLeft / 60f)}:{Mathf.FloorToInt(job.TimeLeft % 60f):00}" : "";
                string metres = RouteMetres <= 0f ? "" : RouteMetres >= 1000f ? $"{RouteMetres / 1000f:0.0} km" : $"{Mathf.RoundToInt(RouteMetres / 10f) * 10} m";
                _timer.text = clock != "" && metres != "" ? $"{clock} · {metres}" : clock + metres;
                _timer.color = job.Current == TaxiJob.Phase.ToDestination && job.TimeLeft < 15f ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.85f, 0.3f);
            }

            if (_player == null) return;
            var car = _player.CurrentVehicle;
            _speed.text = car != null ? $"{Mathf.RoundToInt(car.Speed * 3.6f)} km/h" : "";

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
            float heading = car != null ? car.transform.eulerAngles.y : _player.transform.eulerAngles.y;
            _arrow.localEulerAngles = new Vector3(0, 0, yaw - heading);

            if (police != null) UpdatePolice(me, yaw);
            var target = job != null ? job.Target : null;
            _blip.gameObject.SetActive(target.HasValue);
            if (target.HasValue)
            {
                var d = target.Value - me;
                var v = Quaternion.Euler(0, 0, yaw) * new Vector3(d.x, d.z, 0f) * (MapSize / MetresShown);
                _blip.anchoredPosition = Vector2.ClampMagnitude(v, MapSize * 0.47f);
                _blip.GetComponent<Image>().color = job.Current == TaxiJob.Phase.ToClient ? new Color(1f, 0.85f, 0.2f) : new Color(0.3f, 1f, 0.45f);
            }
        }
    }
}
