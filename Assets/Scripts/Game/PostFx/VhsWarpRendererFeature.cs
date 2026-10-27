using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace CQC.Game.PostFx
{
    /// <summary>
    /// Draws <see cref="VhsWarpEffect"/> for any camera that has one with a weight above 0, after post-processing.
    /// Add it to the renderer asset and assign the VhsWarp shader.
    /// </summary>
    public sealed class VhsWarpRendererFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader shader;

        private Material m_Material;
        private VhsWarpPass m_Pass;

        public override void Create()
        {
            m_Pass = new VhsWarpPass { renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camera = renderingData.cameraData.camera;
            if (camera == null || !camera.TryGetComponent(out VhsWarpEffect effect) || !effect.IsVisible)
                return;

            if (m_Material == null)
            {
                if (shader == null)
                    return;
                m_Material = CoreUtils.CreateEngineMaterial(shader);
            }

            m_Pass.Setup(m_Material, effect, camera.pixelWidth / (float)Mathf.Max(1, camera.pixelHeight));
            renderer.EnqueuePass(m_Pass);
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(m_Material);
            m_Material = null;
        }

        [NoAutoStaticsCleanup] // Immutable shader property IDs only.
        private sealed class VhsWarpPass : ScriptableRenderPass
        {
            private static readonly int WarpId = Shader.PropertyToID("_VhsWarp");
            private static readonly int ScanId = Shader.PropertyToID("_VhsScan");
            private static readonly int TapeId = Shader.PropertyToID("_VhsTape");
            private static readonly int TimeId = Shader.PropertyToID("_VhsTime");

            private Material m_Material;
            private Vector4 m_Warp;
            private Vector4 m_Scan;
            private Vector4 m_Tape;
            private Vector4 m_Time;

            private sealed class PassData
            {
                public TextureHandle Source;
                public Material Material;
                public Vector4 Warp;
                public Vector4 Scan;
                public Vector4 Tape;
                public Vector4 Time;
            }

            public VhsWarpPass()
            {
                profilingSampler = new ProfilingSampler("VHS Warp");
                requiresIntermediateTexture = true;
            }

            public void Setup(Material material, VhsWarpEffect effect, float aspect)
            {
                m_Material = material;
                var s = effect.Settings;
                float time = UnityEngine.Time.time;

                // Panini projection as in URP's post-process, but on a virtual lens: the game cameras are
                // orthographic, so Warp picks the field of view. Cropped to fit, so no black edges show.
                float pulse = 1f + s.WarpPulse * Mathf.Sin(time * s.WarpPulseSpeed * 2f * Mathf.PI);
                float fov = Mathf.Clamp(s.Warp * pulse * 150f, 1f, 170f);
                float d = s.Curve;
                Vector2 view = CalcViewExtents(fov, aspect);
                Vector2 crop = CalcCropExtents(view, d);
                float scale = Mathf.Clamp01(Mathf.Min(crop.x / view.x, crop.y / view.y));

                m_Warp = new Vector4(effect.Weight, view.x, view.y, d);
                m_Scan = new Vector4(s.Scanlines, s.ScanlineCount, s.LineWobble, s.TrackingBand);
                m_Tape = new Vector4(s.ColourBleed, s.Static, s.Desaturate, s.Vignette);
                m_Time = new Vector4(time, effect.Seed, scale, 0f);
            }

            private static Vector2 CalcViewExtents(float fovDegrees, float aspect)
            {
                float y = Mathf.Tan(0.5f * fovDegrees * Mathf.Deg2Rad);
                return new Vector2(aspect * y, y);
            }

            private static Vector2 CalcCropExtents(Vector2 view, float d)
            {
                float viewDist = 1f + d;
                float projHyp = Mathf.Sqrt(view.x * view.x + 1f);
                float cylDistMinusD = 1f / projHyp;
                float cylDist = cylDistMinusD + d;
                return view * cylDistMinusD * (viewDist / cylDist);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer)
                    return;

                TextureHandle source = resourceData.activeColorTexture;
                var desc = renderGraph.GetTextureDesc(source);
                desc.name = "_VhsWarpColor";
                desc.clearBuffer = false;
                TextureHandle destination = renderGraph.CreateTexture(desc);

                using (var builder = renderGraph.AddRasterRenderPass<PassData>("VHS Warp", out var passData, profilingSampler))
                {
                    passData.Source = source;
                    passData.Material = m_Material;
                    passData.Warp = m_Warp;
                    passData.Scan = m_Scan;
                    passData.Tape = m_Tape;
                    passData.Time = m_Time;

                    builder.UseTexture(source);
                    builder.SetRenderAttachment(destination, 0);
                    builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
                    {
                        // Globals rather than material values: every split-screen camera shares the material.
                        context.cmd.SetGlobalVector(WarpId, data.Warp);
                        context.cmd.SetGlobalVector(ScanId, data.Scan);
                        context.cmd.SetGlobalVector(TapeId, data.Tape);
                        context.cmd.SetGlobalVector(TimeId, data.Time);
                        Blitter.BlitTexture(context.cmd, data.Source, new Vector4(1f, 1f, 0f, 0f), data.Material, 0);
                    });
                }

                resourceData.cameraColor = destination;
            }
        }
    }
}
