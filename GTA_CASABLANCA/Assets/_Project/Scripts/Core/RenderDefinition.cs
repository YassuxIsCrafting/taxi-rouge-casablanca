using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GTA.Core
{
    /// <summary>
    /// Applies the "Définition" option: the 3D picture is drawn with at most that many lines, then enlarged to the window. Menus and
    /// texts (overlay canvases) keep every pixel of the screen. Follows the window size and the quality level by itself.
    /// </summary>
    public sealed class RenderDefinition : MonoBehaviour
    {
        // each quality level has its own pipeline asset with its own scale (Bas: 0.8), which the definition multiplies
        static readonly Dictionary<UniversalRenderPipelineAsset, float> Own = new();
        static bool _on;

        /// <summary>Part of the lines of the window that are drawn for this definition (0 lines = all of them).</summary>
        public static float Scale(int lines, int windowHeight) => lines <= 0 || windowHeight <= lines ? 1f : Mathf.Max(0.25f, (float)lines / windowHeight);

        /// <summary>Size at which the 3D picture is drawn now.</summary>
        public static Vector2Int Drawn
        {
            get { var a = UniversalRenderPipeline.asset; float s = a != null ? a.renderScale : 1f; return new Vector2Int(Mathf.RoundToInt(Screen.width * s), Mathf.RoundToInt(Screen.height * s)); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin() => DontDestroyOnLoad(new GameObject("Render Definition").AddComponent<RenderDefinition>().gameObject);

        public static void Apply()
        {
            if (!_on) return;                                    // options read before the start: applied once this exists
            var a = UniversalRenderPipeline.asset; if (a == null) return;
            if (!Own.TryGetValue(a, out float own)) Own[a] = own = a.renderScale;
            float s = own * Scale(GameSettings.DefinitionLines, Screen.height);
            if (Mathf.Abs(a.renderScale - s) > 0.001f) a.renderScale = s;
        }

        void OnEnable() { _on = true; Apply(); }
        void LateUpdate() => Apply();
        void OnDestroy()
        {
            _on = false;
            foreach (var p in Own) if (p.Key != null) p.Key.renderScale = p.Value; Own.Clear();      // the Editor would keep it in the asset
        }
    }
}
