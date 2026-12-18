using UnityEditor;
using UnityEngine;

namespace GTA.Editor
{
    /// <summary>Assets of the taxi rides: the translucent beacon material of pickup and drop-off points.</summary>
    public static class MissionSetup
    {
        public const string MarkerPath = ProjectSetup.Root + "/Art/Materials/Mission_Marker.mat";

        public static Material MarkerMaterial()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(MarkerPath);
            if (m != null) return m;
            ProjectSetup.EnsureFolder(ProjectSetup.Root + "/Art/Materials");
            m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(1f, 0.82f, 0.2f, 0.35f));
            AssetDatabase.CreateAsset(m, MarkerPath);
            return m;
        }
    }
}
