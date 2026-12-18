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
        GameObject _root, _main, _options, _controls;
        Text _mouse, _volume, _quality, _invert;
        Font _font;

        public bool IsOpen => _root != null && _root.activeSelf;

        void Start()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var canvas = new GameObject("Pause Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(transform, false);
            var c = canvas.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 50;
            var sc = canvas.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 0.5f;

            _root = Panel(canvas.transform, "Pause", new Color(0.03f, 0.03f, 0.03f, 0.82f), Vector2.zero, Vector2.one);
            var title = Label(_root.transform, "PAUSE", 72, new Color(0.96f, 0.78f, 0.36f)); Place(title.rectTransform, 0.5f, 0.8f, 800, 100);

            _main = Column(_root.transform);
            Button(_main.transform, "Reprendre", Close);
            Button(_main.transform, "Options", () => Show(_options));
            Button(_main.transform, "Commandes", () => Show(_controls));
            Button(_main.transform, "Menu principal", () => { Close(); ServiceLocatorLoad(SceneNames.MainMenu); });
            Button(_main.transform, "Quitter le jeu", Quit);

            _options = Column(_root.transform);
            _mouse = Button(_options.transform, "", () => { GameSettings.MouseSensitivity = Step(GameSettings.MouseSensitivity, 0.2f, 3f, 0.2f); Refresh(); });
            _invert = Button(_options.transform, "", () => { GameSettings.InvertY = !GameSettings.InvertY; Refresh(); });
            _volume = Button(_options.transform, "", () => { GameSettings.Volume = Step(GameSettings.Volume, 0f, 1f, 0.1f); Refresh(); });
            _quality = Button(_options.transform, "", () => { GameSettings.Quality = (GameSettings.Quality + 1) % QualitySettings.names.Length; Refresh(); });
            Button(_options.transform, "Retour", () => Show(_main));

            _controls = Column(_root.transform);
            var help = Label(_controls.transform,
                "À pied\n  Se déplacer : Z Q S D (AZERTY) / W A S D (QWERTY) ou flèches\n  Courir : Maj · Sauter : Espace · Caméra : souris\n\n" +
                "En voiture\n  Monter / descendre : E\n  Accélérer / freiner / tourner : Z Q S D ou flèches\n  Frein à main : Espace · Klaxon : H\n\n" +
                "Courses de taxi\n  Monte dans un taxi rouge, suis le point jaune vers le client,\n  arrête-toi près de lui, puis dépose-le au point vert avant la fin du chrono.\n\n" +
                "Pause : Échap", 28, Color.white);
            help.alignment = TextAnchor.UpperLeft;
            help.gameObject.AddComponent<LayoutElement>().preferredHeight = 520;
            Button(_controls.transform, "Retour", () => Show(_main));

            Refresh();
            _root.SetActive(false);
        }

        static void ServiceLocatorLoad(string scene)
        {
            if (ServiceLocator.TryGet<ISceneLoader>(out var loader)) loader.LoadScene(scene);
            else UnityEngine.SceneManagement.SceneManager.LoadScene(scene);
        }

        static float Step(float v, float min, float max, float step) { v += step; return v > max + 0.001f ? min : Mathf.Round(v * 10f) / 10f; }

        void Refresh()
        {
            _mouse.text = $"Sensibilité souris : {GameSettings.MouseSensitivity:0.0}";
            _invert.text = $"Inverser l'axe vertical : {(GameSettings.InvertY ? "oui" : "non")}";
            _volume.text = $"Volume : {Mathf.RoundToInt(GameSettings.Volume * 100)} %";
            _quality.text = $"Qualité graphique : {QualitySettings.names[QualitySettings.GetQualityLevel()]}";
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) { if (IsOpen) { if (_main.activeSelf) Close(); else Show(_main); } else Open(); }
        }

        public void Open() { _root.SetActive(true); Show(_main); GameState.SetPaused(true); }
        public void Close() { if (_root != null) _root.SetActive(false); GameState.SetPaused(false); }
        void OnDestroy() { if (GameState.Paused) GameState.SetPaused(false); }

        void Show(GameObject page) { _main.SetActive(page == _main); _options.SetActive(page == _options); _controls.SetActive(page == _controls); Refresh(); }

        static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---- widgets ----
        static GameObject Panel(Transform parent, string name, Color color, Vector2 min, Vector2 max)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = color;
            return go;
        }

        GameObject Column(Transform parent)
        {
            var go = new GameObject("Column", typeof(RectTransform), typeof(VerticalLayoutGroup));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, 0.5f, 0.42f, 900, 620);
            var v = go.GetComponent<VerticalLayoutGroup>(); v.spacing = 14; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.childAlignment = TextAnchor.UpperCenter;
            return go;
        }

        Text Label(Transform parent, string text, int size, Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>(); t.text = text; t.font = _font; t.fontSize = size; t.color = color; t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.raycastTarget = false;
            return t;
        }

        Text Button(Transform parent, string label, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<LayoutElement>().preferredHeight = 72;
            go.GetComponent<Image>().color = new Color(0.12f, 0.36f, 0.33f, 0.95f);
            go.GetComponent<Button>().onClick.AddListener(onClick);
            var t = Label(go.transform, label, 32, Color.white);
            var rt = t.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return t;
        }

        static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(x, y); rt.pivot = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(w, h); rt.anchoredPosition = Vector2.zero;
        }
    }
}
