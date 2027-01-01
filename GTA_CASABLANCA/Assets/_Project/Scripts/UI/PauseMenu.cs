using GTA.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace GTA.UI
{
    /// <summary>Échap: pause with Reprendre / Options / Commandes / Menu principal / Quitter. Built in code by GameHud.</summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        GameObject _root, _main, _options, _controls, _homes;
        GTA.Missions.Estate _estate; readonly System.Collections.Generic.List<Text> _prices = new();
        Text _title, _mouse, _volume, _quality, _qualityHelp, _view, _viewHelp, _definition, _definitionHelp, _invert;

        static readonly string[] QualityHelp =
        {
            "Pour les PC modestes : image et ombres allégées, reflets du ciel seulement.",
            "Conseillé : reflets de la rue, ombres douces.",
            "Pour les PC de jeu : reflets fins, ombres longues et nettes.",
        };

        static readonly string[] ViewHelp =
        {
            "120 m : le plus léger. Au-delà, immeubles simplifiés.",
            "250 m : léger, conseillé pour les PC modestes.",
            "450 m : les avenues en détail.",
            "900 m : presque toute la vue, demande beaucoup de mémoire.",
        };

        public bool IsOpen => _root != null && _root.activeSelf;

        void Start()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            var canvas = UiKit.Canvas(transform, "Pause Canvas", 50, true);
            var veil = UiKit.Picture(canvas, "Pause", null, new Color(0.02f, 0.03f, 0.05f, 0.45f), 0);
            veil.raycastTarget = true; UiKit.Fill(veil.rectTransform); _root = veil.gameObject;
            var side = UiKit.Picture(_root.transform, "Side", "Fade", new Color(0.02f, 0.025f, 0.04f, 0.95f), 0).rectTransform;
            side.anchorMin = Vector2.zero; side.anchorMax = new Vector2(0.72f, 1f); side.offsetMin = side.offsetMax = Vector2.zero;

            var bar = UiKit.Picture(_root.transform, "Accent", "Round", UiKit.Red, 0);
            UiKit.Place(bar.rectTransform, new Vector2(0, 1), new Vector2(120, -158), new Vector2(10, 84));
            _title = UiKit.Label(_root.transform, "Title", "Pause", 80, UiKit.Cream, TextAnchor.MiddleLeft, true);
            UiKit.Place(_title.rectTransform, new Vector2(0, 1), new Vector2(154, -150), new Vector2(900, 100));

            _main = Page("Main", 520);
            Button(_main, "Reprendre", "IconPlay", Close);
            Button(_main, "Immobilier", "IconPin", () => Show(_homes));
            Button(_main, "Options", "IconSliders", () => Show(_options));
            Button(_main, "Commandes", "IconKeys", () => Show(_controls));
            Button(_main, "Menu principal", "IconHome", () => { Close(); Load(SceneNames.MainMenu); });
            Button(_main, "Quitter le jeu", "IconExit", Quit);

            _options = Page("Options", 760);
            _quality = Option(_options, "Qualité graphique", () => GameSettings.Quality = (GameSettings.Quality + 1) % QualitySettings.names.Length);
            _qualityHelp = UiKit.Label(_options.transform, "Quality Help", "", 22, UiKit.Dim, TextAnchor.UpperLeft);
            _qualityHelp.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
            _definition = Option(_options, "Définition", () => GameSettings.Definition = (GameSettings.Definition + 1) % GameSettings.DefinitionNames.Length);
            _definitionHelp = UiKit.Label(_options.transform, "Definition Help", "", 22, UiKit.Dim, TextAnchor.UpperLeft);
            _definitionHelp.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
            _view = Option(_options, "Distance d'affichage", () => GameSettings.ViewLevel = (GameSettings.ViewLevel + 1) % GameSettings.ViewNames.Length);
            _viewHelp = UiKit.Label(_options.transform, "View Help", "", 22, UiKit.Dim, TextAnchor.UpperLeft);
            _viewHelp.gameObject.AddComponent<LayoutElement>().preferredHeight = 40;
            _mouse = Option(_options, "Sensibilité de la souris", () => GameSettings.MouseSensitivity = Step(GameSettings.MouseSensitivity, 0.2f, 3f, 0.2f));
            _invert = Option(_options, "Inverser l'axe vertical", () => GameSettings.InvertY = !GameSettings.InvertY);
            _volume = Option(_options, "Volume", () => GameSettings.Volume = Step(GameSettings.Volume, 0f, 1f, 0.1f));
            Button(_options, "Retour", "IconBack", () => Show(_main));

            _homes = Page("Homes", 900); _estate = GetComponent<GTA.Missions.Estate>();
            if (_estate != null) foreach (var h in _estate.Homes) _prices.Add(Option(_homes, $"{h.name} · {h.district}", () => { _estate.GoTo(h); Close(); }));
            var how = UiKit.Label(_homes.transform, "Help", "Clique : le GPS t'y emmène. À la porte, B pour acheter, puis entrer. Près du lit, B pour dormir.", 22, UiKit.Dim, TextAnchor.MiddleLeft);
            how.gameObject.AddComponent<LayoutElement>().preferredHeight = 50;
            Button(_homes, "Retour", "IconBack", () => Show(_main));

            _controls = Page("Controls", 900);
            Keys("À pied", ("Se déplacer", "Z Q S D  ·  W A S D  ·  flèches"), ("Courir", "Maj"), ("Sauter", "Espace"), ("Regarder", "Souris"), ("Acheter, entrer, dormir", "B"));
            Keys("En voiture", ("Monter, descendre", "E"), ("Conduire", "Z Q S D  ·  flèches"), ("Frein à main", "Espace"), ("Klaxon", "H"));
            var tip = UiKit.Label(_controls.transform, "Tip", "Courses : monte dans ton taxi, rejoins le client (point jaune),\npuis dépose-le au point vert avant la fin du chrono.", 24, UiKit.Dim, TextAnchor.MiddleLeft);
            tip.gameObject.AddComponent<LayoutElement>().preferredHeight = 86;
            Button(_controls, "Retour", "IconBack", () => Show(_main));

            Refresh();
            _root.SetActive(false);
        }

        static void Load(string scene)
        {
            if (ServiceLocator.TryGet<ISceneLoader>(out var loader)) loader.LoadScene(scene);
            else UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
        }

        static float Step(float v, float min, float max, float step) { v += step; return v > max + 0.001f ? min : Mathf.Round(v * 10f) / 10f; }

        void Refresh()
        {
            for (int i = 0; i < _prices.Count; i++)
            {
                var h = _estate.Homes[i]; bool mine = GTA.Economy.Ownership.Owns(h.id);
                _prices[i].text = mine ? "À toi" : $"{h.price:N0} DH".Replace(',', ' '); _prices[i].color = mine ? UiKit.Green : UiKit.Gold;
            }
            int q = QualitySettings.GetQualityLevel();
            _mouse.text = $"{GameSettings.MouseSensitivity:0.0}";
            _invert.text = GameSettings.InvertY ? "Oui" : "Non";
            _volume.text = $"{Mathf.RoundToInt(GameSettings.Volume * 100)} %";
            _quality.text = QualitySettings.names[q];
            _view.text = GameSettings.ViewNames[GameSettings.ViewLevel];
            _viewHelp.text = ViewHelp[GameSettings.ViewLevel];
            RenderDefinition.Apply(); var drawn = RenderDefinition.Drawn;
            _definition.text = GameSettings.DefinitionNames[GameSettings.Definition];
            _definitionHelp.text = $"Ville dessinée en {drawn.x} × {drawn.y}" + (drawn.y < Screen.height ? " : plus bas, plus fluide. Les textes restent nets." : ", tous les pixels de la fenêtre.");
            _qualityHelp.text = q < QualityHelp.Length ? QualityHelp[q] : "";
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { if (IsOpen) { if (_main.activeSelf) Close(); else Show(_main); } else Open(); }
        }

        public void Open() { _root.SetActive(true); Show(_main); GameState.SetPaused(true); }
        public void Close() { if (_root != null) _root.SetActive(false); GameState.SetPaused(false); }
        public void OpenOptions() { Open(); Show(_options); }
        void OnDestroy() { if (GameState.Paused) GameState.SetPaused(false); }

        void Show(GameObject page)
        {
            _main.SetActive(page == _main); _options.SetActive(page == _options); _controls.SetActive(page == _controls); _homes.SetActive(page == _homes);
            _title.text = page == _options ? "Options" : page == _homes ? "Immobilier" : page == _controls ? "Commandes" : "Pause";
            Refresh();
        }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---- widgets ----
        GameObject Page(string name, float width)
        {
            var rt = UiKit.Column(_root.transform, name, new Vector2(120, -290), width, 700);
            rt.gameObject.AddComponent<UiFade>();
            return rt.gameObject;
        }

        static void Button(GameObject page, string label, string icon, UnityEngine.Events.UnityAction onClick)
        {
            UiKit.Button(page.transform, label, icon, out var b); b.onClick.AddListener(onClick);
        }

        /// <summary>A setting: its name on the left, its value in gold on the right; a click goes to the next value.</summary>
        Text Option(GameObject page, string label, System.Action next)
        {
            UiKit.Button(page.transform, label, null, out var b); b.onClick.AddListener(() => { next(); Refresh(); });
            var v = UiKit.Label(b.transform, "Value", "", 30, UiKit.Gold, TextAnchor.MiddleRight, true);
            UiKit.Fill(v.rectTransform).offsetMax = new Vector2(-30, 0);
            return v;
        }

        void Keys(string title, params (string action, string keys)[] rows)
        {
            var t = UiKit.Label(_controls.transform, title, title, 28, UiKit.Gold, TextAnchor.LowerLeft, true);
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = 46;
            foreach (var (action, keys) in rows)
            {
                var a = UiKit.Label(_controls.transform, action, action, 25, UiKit.Cream, TextAnchor.MiddleLeft);
                a.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;
                var k = UiKit.Label(a.transform, "Keys", keys, 25, UiKit.Dim, TextAnchor.MiddleLeft, true);
                UiKit.Fill(k.rectTransform).offsetMin = new Vector2(330, 0);
            }
        }
    }
}
