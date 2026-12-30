using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace GTA.UI
{
    /// <summary>
    /// The interface's look: colours, the Inter font, rounded panels, icons and buttons, shared by the HUD and the menus.
    /// The pictures are drawn by GTA/Look/Draw Interface Sprites into Resources/UI.
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Night = new(0.04f, 0.05f, 0.075f, 0.66f), Cream = new(0.97f, 0.95f, 0.90f), Dim = new(0.97f, 0.95f, 0.90f, 0.62f);
        public static readonly Color Gold = new(1f, 0.77f, 0.33f), Red = new(0.86f, 0.17f, 0.13f), Green = new(0.42f, 0.90f, 0.55f), Blue = new(0.30f, 0.72f, 1f);

        public static Font Regular => Resources.Load<Font>("UI/Inter-Regular");
        public static Font Bold => Resources.Load<Font>("UI/Inter-SemiBold");
        public static Sprite Sprite(string name) => Resources.Load<Sprite>("UI/" + name);

        public static Transform Canvas(Transform parent, string name, int order, bool clicks)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            if (parent != null) go.transform.SetParent(parent, false);
            if (clicks) go.AddComponent<GraphicRaycaster>();
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = order;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = 0.5f;
            return go.transform;
        }

        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        public static RectTransform Fill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            return rt;
        }

        public static Image Picture(Transform parent, string name, string sprite, Color color, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var i = go.GetComponent<Image>(); i.color = color; i.raycastTarget = false;
            if (sprite != null) i.sprite = Sprite(sprite);
            if (sprite == "Round") { i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 2f; }
            var rt = i.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = new Vector2(size, size);
            return i;
        }

        public static Text Label(Transform parent, string name, string text, int size, Color color, TextAnchor align, bool bold = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = bold ? Bold : Regular; t.fontSize = size; t.color = color; t.alignment = align; t.text = text;
            t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false;
            return t;
        }

        /// <summary>A rounded dark strip that hugs its content (icons and labels, side by side).</summary>
        public static RectTransform Pill(Transform parent, string name, Vector2 anchor, Vector2 pos, float height)
        {
            var img = Picture(parent, name, "Round", Night, height);
            var rt = Place(img.rectTransform, anchor, pos, new Vector2(100, height));
            var row = img.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(22, 26, 0, 0); row.spacing = 14; row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = row.childForceExpandHeight = false;
            img.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        public static Image Icon(Transform row, string sprite, Color color, float size)
        {
            var i = Picture(row, sprite, sprite, color, size);
            var l = i.gameObject.AddComponent<LayoutElement>(); l.preferredWidth = l.preferredHeight = l.minWidth = size;
            return i;
        }

        /// <summary>Menu entry: dark rounded bar, red and wider under the mouse. The label is the first Text child.</summary>
        public static Text Button(Transform parent, string label, string icon, out Button button)
        {
            var img = Picture(parent, label == "" ? "Option" : label, "Round", new Color(0.09f, 0.10f, 0.13f, 0.82f), 74);
            img.raycastTarget = true;
            var le = img.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = le.minHeight = 74;
            button = img.gameObject.AddComponent<Button>(); button.transition = Selectable.Transition.None;
            float left = 30f;
            if (icon != null)
            {
                var i = Picture(img.transform, "Icon", icon, Gold, 34);
                Place(i.rectTransform, new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(34, 34)); left = 82f;
            }
            var t = Label(img.transform, "Label", label, 30, Cream, TextAnchor.MiddleLeft, true);
            Fill(t.rectTransform).offsetMin = new Vector2(left, 0);
            img.gameObject.AddComponent<UiHover>();
            return t;
        }

        public static RectTransform Column(Transform parent, string name, Vector2 pos, float width, float height)
        {
            var rt = new GameObject(name, typeof(RectTransform), typeof(VerticalLayoutGroup)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            Place(rt, new Vector2(0, 1), pos, new Vector2(width, height));
            var v = rt.GetComponent<VerticalLayoutGroup>(); v.spacing = 12; v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false;
            return rt;
        }
    }
}
