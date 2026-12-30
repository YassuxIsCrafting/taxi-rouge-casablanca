using UnityEngine;

namespace GTA.UI
{
    /// <summary>The main menu's picture drifts slowly, so the screen never looks frozen.</summary>
    public sealed class SlowZoom : MonoBehaviour
    {
        void Update()
        {
            float t = Time.unscaledTime * 0.05f;
            transform.localScale = Vector3.one * (1.06f + 0.04f * Mathf.Sin(t));
            ((RectTransform)transform).anchoredPosition = new Vector2(18f * Mathf.Sin(t * 1.3f), 0f);
        }
    }
}
