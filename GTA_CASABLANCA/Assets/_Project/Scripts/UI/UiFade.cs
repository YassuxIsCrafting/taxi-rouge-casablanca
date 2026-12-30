using UnityEngine;

namespace GTA.UI
{
    /// <summary>Fades and slides a panel in each time it is shown (runs while paused).</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class UiFade : MonoBehaviour
    {
        public Vector2 from = new(-40f, 0f);
        public float seconds = 0.22f;
        CanvasGroup _group; Vector2 _home; float _t; bool _known;

        void OnEnable()
        {
            if (!_known) { _group = GetComponent<CanvasGroup>(); _home = ((RectTransform)transform).anchoredPosition; _known = true; }
            _t = 0f; Show();
        }

        void Update() { if (_t < 1f) { _t = Mathf.Min(1f, _t + Time.unscaledDeltaTime / seconds); Show(); } }

        void Show()
        {
            float e = 1f - (1f - _t) * (1f - _t);
            _group.alpha = e; ((RectTransform)transform).anchoredPosition = _home + from * (1f - e);
        }
    }
}
