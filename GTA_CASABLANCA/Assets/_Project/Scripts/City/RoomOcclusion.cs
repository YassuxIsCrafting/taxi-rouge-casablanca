using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace GTA.City
{
    /// <summary>Ambient occlusion is set for streets, where the sun washes most of it out; in a room lit by lamps the same strength leaves dirty
    /// corners. URP has no public access to this setting: it is changed while the player is inside and put back when they leave.</summary>
    static class RoomOcclusion
    {
        static readonly List<(object settings, FieldInfo field, float street)> _changed = new();

        public static void Set(bool indoors, float strength)
        {
            foreach (var (settings, field, street) in _changed) field.SetValue(settings, street);
            _changed.Clear();
            if (!indoors) return;
            for (int q = 0; q < QualitySettings.count; q++)
            {
                if (QualitySettings.GetRenderPipelineAssetAt(q) is not UniversalRenderPipelineAsset urp) continue;
                foreach (var data in urp.rendererDataList)
                {
                    if (data == null) continue;
                    foreach (var f in data.rendererFeatures)
                    {
                        if (f == null || f.name != "ScreenSpaceAmbientOcclusion") continue;
                        var settings = f.GetType().GetField("m_Settings", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(f);
                        var field = settings?.GetType().GetField("Intensity", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                        if (field == null || _changed.Exists(c => ReferenceEquals(c.settings, settings))) continue;
                        float street = (float)field.GetValue(settings);
                        _changed.Add((settings, field, street)); field.SetValue(settings, street * strength);
                    }
                }
            }
        }
    }
}
