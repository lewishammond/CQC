using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace CQC.Game.Utils.Rendering
{
    /// <summary>
    /// Restricts a renderer to a single owner camera, e.g. per-player effects in split-screen.
    /// The renderer is toggled in <see cref="RenderPipelineManager.beginCameraRendering"/>, which
    /// runs before each camera culls, so other players' cameras never draw it.
    /// </summary>
    [AutoStaticsCleanup]
    public partial class CameraExclusiveRenderer : MonoBehaviour
    {
        [SerializeField] private Renderer targetRenderer;

        private static readonly List<CameraExclusiveRenderer> s_Active = new();
        private static bool s_Subscribed;

        /// <summary>The only game camera allowed to draw the renderer. Null hides it from every game camera.</summary>
        public Camera Owner { get; set; }

        public Renderer TargetRenderer => targetRenderer;

        private void Reset()
        {
            targetRenderer = GetComponent<Renderer>();
        }

        private void OnEnable()
        {
            if (targetRenderer == null)
                targetRenderer = GetComponent<Renderer>();

            s_Active.Add(this);
            if (!s_Subscribed)
            {
                RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
                s_Subscribed = true;
            }
        }

        private void OnDisable()
        {
            var index = s_Active.IndexOf(this);
            if (index >= 0)
            {
                var last = s_Active.Count - 1;
                s_Active[index] = s_Active[last];
                s_Active.RemoveAt(last);
            }

            if (s_Active.Count == 0 && s_Subscribed)
            {
                RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
                s_Subscribed = false;
            }
        }

        private static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            for (var index = 0; index < s_Active.Count; index++)
            {
                var entry = s_Active[index];
                if (entry.targetRenderer != null)
                    entry.targetRenderer.enabled = ShouldRender(camera, entry.Owner);
            }
        }

        /// <summary>Owner cameras draw; Scene view and previews draw so the effect stays visible while authoring.</summary>
        public static bool ShouldRender(Camera camera, Camera owner)
        {
            if (camera == null)
                return false;

            if (camera.cameraType is CameraType.SceneView or CameraType.Preview)
                return true;

            return owner != null && camera == owner;
        }
    }
}
