using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.VFX;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Fades speed lines out where they cross solid objects, like a depth-buffer collision for the 2D
    /// renderer (which has no depth texture). Each frame a hidden camera matching the owner camera renders
    /// the occluder layers into a small texture; Speedlines.vfx samples its alpha at each line's head and
    /// fades the line while it's over something, then fades it back in once clear.
    /// </summary>
    public class SpeedLinesOcclusion : MonoBehaviour
    {
        [SerializeField] private ShipSpeedLines speedLines;
        [SerializeField] private VisualEffect visualEffect;

        [Tooltip("Layers whose renderers block speed lines. Keep background layers out, or the whole view counts as solid.")]
        [SerializeField] private LayerMask occluderLayers = 1;
        [Tooltip("The mask is rendered at the owner camera's resolution divided by this.")]
        [SerializeField, Range(1, 16)] private int resolutionDivisor = 4;
        [Tooltip("Seconds a line takes to fade out once its head is over something solid.")]
        [SerializeField, Min(0.01f)] private float fadeOutTime = 0.08f;
        [Tooltip("Seconds a line takes to fade back in once it's clear again.")]
        [SerializeField, Min(0.01f)] private float fadeInTime = 1.5f;

        [NoAutoStaticsCleanup] private static readonly int s_MaskId = Shader.PropertyToID("Occlusion Mask");
        [NoAutoStaticsCleanup] private static readonly int s_ViewProjectionId = Shader.PropertyToID("Occlusion View Projection");
        [NoAutoStaticsCleanup] private static readonly int s_StrengthId = Shader.PropertyToID("Occlusion Strength");
        [NoAutoStaticsCleanup] private static readonly int s_FadeOutId = Shader.PropertyToID("Occlusion Fade Out");
        [NoAutoStaticsCleanup] private static readonly int s_FadeInId = Shader.PropertyToID("Occlusion Fade In");

        private bool m_HasParameters;
        private Camera m_MaskCamera;
        private RenderTexture m_Mask;
        private RenderPipeline.StandardRequest m_Request;

        private void Reset()
        {
            speedLines = GetComponent<ShipSpeedLines>();
            visualEffect = GetComponent<VisualEffect>();
        }

        private void Awake()
        {
            m_HasParameters = visualEffect != null
                && visualEffect.HasTexture(s_MaskId)
                && visualEffect.HasMatrix4x4(s_ViewProjectionId)
                && visualEffect.HasFloat(s_StrengthId);
            SetStrength(0f);
        }

        private void LateUpdate()
        {
            if (!m_HasParameters)
                return;

            var owner = speedLines != null ? speedLines.OwnerCamera : null;
            if (owner == null || !RenderMask(owner))
            {
                SetStrength(0f);
                return;
            }

            visualEffect.SetTexture(s_MaskId, m_Mask);
            visualEffect.SetMatrix4x4(s_ViewProjectionId, m_MaskCamera.projectionMatrix * m_MaskCamera.worldToCameraMatrix);
            if (visualEffect.HasFloat(s_FadeOutId))
                visualEffect.SetFloat(s_FadeOutId, fadeOutTime);
            if (visualEffect.HasFloat(s_FadeInId))
                visualEffect.SetFloat(s_FadeInId, fadeInTime);
            SetStrength(1f);
        }

        private void SetStrength(float strength)
        {
            if (m_HasParameters)
                visualEffect.SetFloat(s_StrengthId, strength);
        }

        /// <summary>
        /// Renders the occluders as the owner camera currently sees them. The mask camera stays disabled and
        /// renders on request, so it never joins the regular camera list (split-screen, lighting and so on).
        /// </summary>
        private bool RenderMask(Camera owner)
        {
            var width = Mathf.Max(1, owner.pixelWidth / resolutionDivisor);
            var height = Mathf.Max(1, owner.pixelHeight / resolutionDivisor);
            EnsureMask(width, height);
            EnsureMaskCamera();

            m_MaskCamera.transform.SetPositionAndRotation(owner.transform.position, owner.transform.rotation);
            m_MaskCamera.orthographic = owner.orthographic;
            m_MaskCamera.orthographicSize = owner.orthographicSize;
            m_MaskCamera.fieldOfView = owner.fieldOfView;
            m_MaskCamera.nearClipPlane = owner.nearClipPlane;
            m_MaskCamera.farClipPlane = owner.farClipPlane;
            m_MaskCamera.aspect = (float)width / height;
            m_MaskCamera.cullingMask = occluderLayers;

            m_Request ??= new RenderPipeline.StandardRequest();
            m_Request.destination = m_Mask;
            if (!RenderPipeline.SupportsRenderRequest(m_MaskCamera, m_Request))
                return false;

            RenderPipeline.SubmitRenderRequest(m_MaskCamera, m_Request);
            return true;
        }

        private void EnsureMask(int width, int height)
        {
            if (m_Mask != null && m_Mask.width == width && m_Mask.height == height)
                return;

            ReleaseMask();
            // The render graph needs a depth buffer on any camera output texture.
            m_Mask = new RenderTexture(width, height, 16, RenderTextureFormat.ARGB32)
            {
                name = "SpeedLinesOcclusionMask",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            m_Mask.Create();
        }

        private void EnsureMaskCamera()
        {
            if (m_MaskCamera != null)
                return;

            var maskObject = new GameObject("SpeedLinesOcclusionCamera") { hideFlags = HideFlags.HideAndDontSave };
            m_MaskCamera = maskObject.AddComponent<Camera>();
            m_MaskCamera.enabled = false;
            m_MaskCamera.clearFlags = CameraClearFlags.SolidColor;
            // Only the alpha channel is read: clear means nothing is in the way.
            m_MaskCamera.backgroundColor = Color.clear;
            m_MaskCamera.allowHDR = false;
            m_MaskCamera.allowMSAA = false;
        }

        private void ReleaseMask()
        {
            if (m_Mask == null)
                return;
            m_Mask.Release();
            Destroy(m_Mask);
            m_Mask = null;
        }

        private void OnDestroy()
        {
            ReleaseMask();
            if (m_MaskCamera != null)
                Destroy(m_MaskCamera.gameObject);
        }
    }
}
