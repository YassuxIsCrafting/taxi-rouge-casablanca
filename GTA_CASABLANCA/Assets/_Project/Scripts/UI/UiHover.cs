using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GTA.UI
{
    /// <summary>Menu entries: slide to the right and turn red under the mouse or when selected (runs while paused).</summary>
    public sealed class UiHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        Image _image; Transform _icon, _label; Color _rest; float _k; bool _over;

        void Awake()
        {
            _image = GetComponent<Image>(); _rest = _image.color;
            _icon = transform.Find("Icon"); _label = transform.Find("Label");
        }

        void OnDisable() { _over = false; _k = 0f; Show(); }
        public void OnPointerEnter(PointerEventData e) => _over = true;
        public void OnPointerExit(PointerEventData e) => _over = false;
        public void OnSelect(BaseEventData e) => _over = true;
        public void OnDeselect(BaseEventData e) => _over = false;

        void Update()
        {
            float to = _over ? 1f : 0f;
            if (Mathf.Approximately(_k, to)) return;
            _k = Mathf.MoveTowards(_k, to, Time.unscaledDeltaTime * 8f);
            Show();
        }

        void Show()
        {
            if (_image == null) return;
            float e = Mathf.SmoothStep(0f, 1f, _k);
            _image.color = Color.Lerp(_rest, UiKit.Red, e);
            float push = 10f * e;
            if (_icon != null) { var rt = (RectTransform)_icon; rt.anchoredPosition = new Vector2(26 + push, 0); _icon.GetComponent<Image>().color = Color.Lerp(UiKit.Gold, UiKit.Cream, e); }
            if (_label != null) { var rt = (RectTransform)_label; rt.offsetMin = new Vector2((_icon != null ? 82 : 30) + push, 0); }
        }
    }
}
