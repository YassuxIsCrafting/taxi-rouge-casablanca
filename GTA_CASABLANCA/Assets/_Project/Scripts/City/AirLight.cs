using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GTA.City
{
    /// <summary>
    /// Light seen in the air itself: shafts of sun (or moon) between the buildings, from the sun's own shadow map, and the beams of the
    /// headlights. Computed on a small picture, smoothed without crossing the outline of things, then added to the image (AirLight.shader).
    /// </summary>
    public sealed class AirLight : ScriptableRendererFeature
    {
        public const int MaxBeams = 8;
        public Shader shader;
        [Tooltip("Gaps the sun comes through")] public Texture2D gaps;
        [Tooltip("Size of the small picture: 2 = half the lines")] public int divider = 3;
        [Tooltip("Points looked at in the sun's shadow map along each ray")] public int steps = 16;
        [Tooltip("How far the shafts are followed, metres")] public float reach = 140f;

        /// <summary>Light the air takes from the sun or the moon, per metre (DayNight).</summary>
        public static Color Sun;
        /// <summary>Lamps lit in front of the cars (NightLights): place, direction.</summary>
        public static int BeamCount { get; private set; }
        static readonly Vector4[] At = new Vector4[MaxBeams], To = new Vector4[MaxBeams];
        static Color _beam;

        public static void ClearBeams() => BeamCount = 0;
        public static void AddBeam(Vector3 at, Vector3 to, Color light) { if (BeamCount < MaxBeams) { At[BeamCount] = at; To[BeamCount++] = to.normalized; _beam = light; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() { BeamCount = 0; }

        Material _mat; Pass _pass;

        public override void Create()
        {
            if (shader != null && (_mat == null || _mat.shader != shader)) _mat = CoreUtils.CreateEngineMaterial(shader);
            _pass = new Pass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        }

        protected override void Dispose(bool disposing) { CoreUtils.Destroy(_mat); _mat = null; }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (_mat == null || data.cameraData.cameraType != CameraType.Game || (BeamCount == 0 && Sun.maxColorComponent <= 0f)) return;
            _pass.mat = _mat; _pass.owner = this; _pass.ConfigureInput(ScriptableRenderPassInput.Depth); renderer.EnqueuePass(_pass);
        }

        sealed class Pass : ScriptableRenderPass
        {
            public Material mat; public AirLight owner;
            static readonly int Air = Shader.PropertyToID("_Air"), Settings = Shader.PropertyToID("_AirSettings"), SunId = Shader.PropertyToID("_AirSun"), Way = Shader.PropertyToID("_AirWay"),
                AtId = Shader.PropertyToID("_BeamAt"), ToId = Shader.PropertyToID("_BeamTo"), LightId = Shader.PropertyToID("_BeamLight"), Gaps = Shader.PropertyToID("_AirGaps"), Size = Shader.PropertyToID("_AirSize");
            sealed class Data { public Material mat; public TextureHandle source; public int pass; public Vector4 way; public MaterialPropertyBlock block; }
            readonly MaterialPropertyBlock[] _blocks = { new(), new(), new(), new() };

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); var cam = frame.Get<UniversalCameraData>(); var d = cam.cameraTargetDescriptor;
                if (!res.cameraDepthTexture.IsValid()) return;
                int w = Mathf.Max(1, d.width / owner.divider), h = Mathf.Max(1, d.height / owner.divider);
                var desc = new TextureDesc(w, h) { format = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "_AirLight" };
                var a = graph.CreateTexture(desc); desc.name = "_AirLightSmooth"; var b = graph.CreateTexture(desc);
                mat.SetVector(Settings, new Vector4(owner.steps, owner.reach, BeamCount, 0f)); mat.SetVector(SunId, Sun); mat.SetVector(LightId, _beam); mat.SetTexture(Gaps, owner.gaps != null ? owner.gaps : Texture2D.grayTexture);
                mat.SetVector(Size, new Vector4((float)d.width / w, (float)d.height / h, w, h));
                mat.SetVectorArray(AtId, At); mat.SetVectorArray(ToId, To);
                Draw(graph, res, "Air Light", TextureHandle.nullHandle, a, 0, default);
                Draw(graph, res, "Air Light Smooth X", a, b, 1, new Vector4(1, 0));
                Draw(graph, res, "Air Light Smooth Y", b, a, 1, new Vector4(0, 1));
                Draw(graph, res, "Air Light Add", a, res.activeColorTexture, 2, default);
            }

            int _n;
            void Draw(RenderGraph graph, UniversalResourceData res, string name, TextureHandle from, TextureHandle to, int pass, Vector4 way)
            {
                using var builder = graph.AddRasterRenderPass<Data>(name, out var data);
                data.mat = mat; data.source = from; data.pass = pass; data.way = way; data.block = _blocks[_n++ & 3];
                if (from.IsValid()) builder.UseTexture(from);
                if (pass != 1) builder.UseTexture(res.cameraDepthTexture);
                if (pass == 0 && res.mainShadowsTexture.IsValid()) builder.UseTexture(res.mainShadowsTexture);
                builder.SetRenderAttachment(to, 0, pass == 2 ? AccessFlags.ReadWrite : AccessFlags.Write);
                builder.SetRenderFunc(static (Data p, RasterGraphContext c) =>
                {
                    p.block.Clear(); if (p.source.IsValid()) p.block.SetTexture(Air, p.source);
                    p.block.SetVector(Way, p.way); c.cmd.DrawProcedural(Matrix4x4.identity, p.mat, p.pass, MeshTopology.Triangles, 3, 1, p.block);
                });
            }
        }
    }
}
