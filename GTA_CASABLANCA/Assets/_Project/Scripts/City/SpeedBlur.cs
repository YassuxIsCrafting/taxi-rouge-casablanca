using GTA.Vehicles;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace GTA.City
{
    /// <summary>
    /// Motion blur of the very high speeds: each pixel is the mean of several instants of the time the shutter is open. The instants are found
    /// again from the picture, its depth and the way the camera moved (the city is not drawn several times). The player's car stays sharp.
    /// </summary>
    public sealed class SpeedBlur : ScriptableRendererFeature
    {
        public Shader shader;
        [Tooltip("Instants averaged in each picture")] public int instants = 10;
        [Tooltip("Time the shutter stays open, seconds: the same trail whatever the frame rate")] public float shutter = 0.03f;
        [Tooltip("Camera speed where the blur starts, and where it is complete (m/s)")] public Vector2 speeds = new(25f, 50f);

        /// <summary>How much blur the last picture had, 0 to 1.</summary>
        public static float Amount { get; private set; }

        Material _mat; Pass _pass;
        Camera _cam; int _frame = -1; Matrix4x4 _now, _before; Vector3 _at, _was; float _dt, _speed; bool _known;
        VehicleController _car; Bounds _box;

        public override void Create()
        {
            if (shader != null && (_mat == null || _mat.shader != shader)) _mat = CoreUtils.CreateEngineMaterial(shader);
            _pass = new Pass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing, requiresIntermediateTexture = true };
        }

        protected override void Dispose(bool disposing) { CoreUtils.Destroy(_mat); _mat = null; }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            var cam = data.cameraData.camera; var car = VehicleController.Player;
            if (_mat == null || data.cameraData.cameraType != CameraType.Game || data.cameraData.renderType != CameraRenderType.Base) return;
            if (car == null) { _cam = null; Amount = 0f; return; }
            if (_cam != cam) { if (_cam != null && _frame == Time.frameCount) return; _cam = cam; _known = false; _frame = -1; _speed = 0f; }
            bool fresh = _frame != Time.frameCount;
            if (fresh)                                  // a new picture, not the same one drawn again
            {
                _known = _frame == Time.frameCount - 1; _before = _now; _was = _at; _frame = Time.frameCount; _dt = Time.deltaTime;
            }
            _now = cam.projectionMatrix * cam.worldToCameraMatrix; _at = cam.transform.position;
            if (!_known || _dt <= 0f) { Amount = 0f; return; }
            float speed = (_at - _was).magnitude / _dt;
            if (speed > 200f) { _speed = Amount = 0f; return; }             // the camera jumped somewhere else
            if (fresh) _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-25f * _dt)); // physics and pictures do not keep the same beat
            Amount = Mathf.InverseLerp(speeds.x, speeds.y, _speed);
            if (Amount <= 0f) return;
            if (_car != car) { _car = car; _box = BoxOf(car); }
            _pass.mat = _mat; _pass.before = _before; _pass.toCar = car.transform.worldToLocalMatrix; _pass.box = _box; _pass.instants = instants;
            _pass.scale = Amount * Mathf.Min(shutter / _dt, 2f);
            _pass.ConfigureInput(ScriptableRenderPassInput.Depth); renderer.EnqueuePass(_pass);
        }

        /// <summary>What belongs to the car, in its own space: all its meshes, but not the road under it.</summary>
        static Bounds BoxOf(VehicleController car)
        {
            var b = new Bounds(new Vector3(0f, 0.6f, 0f), Vector3.one * 0.5f); var to = car.transform.worldToLocalMatrix;
            foreach (var f in car.GetComponentsInChildren<MeshFilter>())
            {
                if (f.sharedMesh == null) continue;
                var m = to * f.transform.localToWorldMatrix; var s = f.sharedMesh.bounds;
                for (int i = 0; i < 8; i++) b.Encapsulate(m.MultiplyPoint3x4(s.center + Vector3.Scale(s.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 2) * 2 - 1))));
            }
            b.Expand(0.08f); b.min = new Vector3(b.min.x, 0.05f, b.min.z); return b;
        }

        sealed class Pass : ScriptableRenderPass
        {
            public Material mat; public Matrix4x4 before, toCar; public Bounds box; public int instants; public float scale;
            static readonly int Source = Shader.PropertyToID("_SpeedSource"), Tiles = Shader.PropertyToID("_SpeedTiles"), Before = Shader.PropertyToID("_SpeedBefore"),
                ToCar = Shader.PropertyToID("_SpeedToCar"), Centre = Shader.PropertyToID("_SpeedCarCentre"), Half = Shader.PropertyToID("_SpeedCarHalf"), Settings = Shader.PropertyToID("_SpeedSettings");
            sealed class Data { public Material mat; public TextureHandle source, tiles; public int pass; public MaterialPropertyBlock block; }
            readonly MaterialPropertyBlock[] _blocks = { new(), new(), new(), new() };

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); var d = frame.Get<UniversalCameraData>().cameraTargetDescriptor;
                if (!res.cameraDepthTexture.IsValid() || res.isActiveTargetBackBuffer) return;
                int tile = Mathf.Max(8, d.height / 27);                     // also half the longest trail
                mat.SetMatrix(Before, before); mat.SetMatrix(ToCar, toCar); mat.SetVector(Centre, box.center); mat.SetVector(Half, box.extents);
                mat.SetVector(Settings, new Vector4(instants, scale, tile, 0f));
                var small = new TextureDesc((d.width + tile - 1) / tile, (d.height + tile - 1) / tile) { format = GraphicsFormat.R16G16_SFloat, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "_SpeedTile" };
                var a = graph.CreateTexture(small); small.name = "_SpeedAround"; var b = graph.CreateTexture(small);
                var full = graph.GetTextureDesc(res.activeColorTexture); full.name = "_SpeedColor"; full.clearBuffer = false; var mean = graph.CreateTexture(full); full.name = "_SpeedSmooth"; var to = graph.CreateTexture(full);
                Draw(graph, res, "Speed Tiles", TextureHandle.nullHandle, TextureHandle.nullHandle, a, 0);
                Draw(graph, res, "Speed Around", TextureHandle.nullHandle, a, b, 1);
                Draw(graph, res, "Speed Mean", res.activeColorTexture, b, mean, 2);
                Draw(graph, res, "Speed Smooth", mean, b, to, 3);
                res.cameraColor = to;
            }

            void Draw(RenderGraph graph, UniversalResourceData res, string name, TextureHandle from, TextureHandle tiles, TextureHandle to, int pass)
            {
                using var builder = graph.AddRasterRenderPass<Data>(name, out var data);
                data.mat = mat; data.source = from; data.tiles = tiles; data.pass = pass; data.block = _blocks[pass];
                if (from.IsValid()) builder.UseTexture(from);
                if (tiles.IsValid()) builder.UseTexture(tiles);
                if (pass != 1) builder.UseTexture(res.cameraDepthTexture);
                builder.SetRenderAttachment(to, 0);
                builder.SetRenderFunc(static (Data p, RasterGraphContext c) =>
                {
                    p.block.Clear(); if (p.source.IsValid()) p.block.SetTexture(Source, p.source); if (p.tiles.IsValid()) p.block.SetTexture(Tiles, p.tiles);
                    c.cmd.DrawProcedural(Matrix4x4.identity, p.mat, p.pass, MeshTopology.Triangles, 3, 1, p.block);
                });
            }
        }
    }
}
