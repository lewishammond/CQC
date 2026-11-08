using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.VFX;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>
    /// Drives Speedlines.vfx behind a menu camera that stands still, so the lines stream past at a fixed speed.
    /// <para>
    /// The graph spawns along a one-unit line on local X and moves particles along local +Y at
    /// <c>Speed</c> × (parallax − 1). In game the camera follows the ship, which adds the missing 1 back; here the
    /// camera is still, so parallax is kept above 1 and every particle moves at its own multiple of
    /// <see cref="speed"/>. Each frame the spawn line jumps to a random point in the camera's view, so lines fill
    /// the whole view instead of streaming from one strip.
    /// </para>
    /// </summary>
    public sealed class MenuSpeedLines : MonoBehaviour
    {
        [SerializeField] private VisualEffect visualEffect;
        [Tooltip("Camera whose view the lines fill. Defaults to the camera this object sits under.")]
        [SerializeField] private Camera viewCamera;

        [Header("Flow")]
        [Tooltip("Base speed (u/s) the lines stream past at. Each line moves at a multiple of it set by its depth.")]
        [SerializeField, Min(0.1f)] private float speed = 8f;
        [Tooltip("Direction (degrees, 0 = right, 90 = up) the lines stream towards on screen.")]
        [SerializeField] private float flowHeading = -90f;
        [Tooltip("Seconds each line lives. The graph spawns 64 lines a second into a pool of 256, so keep this under 4.")]
        [SerializeField, Range(0.5f, 3.9f)] private float lifetime = 3.5f;
        [Tooltip("Longest line (units), drawn by the fastest, nearest dust.")]
        [SerializeField, Min(0.1f)] private float maxLineLength = 2.5f;
        [Tooltip("Overall line opacity.")]
        [SerializeField, Range(0f, 1f)] private float opacity = 0.6f;
        [Tooltip("Extra units around the camera's view that lines spawn in, so they don't pop in at the edges.")]
        [SerializeField, Min(0f)] private float viewMargin = 1f;

        [Header("Depth")]
        [Tooltip("Speed of the farthest dust as a multiple of Speed.")]
        [SerializeField, Range(0.1f, 4f)] private float farSpeedMultiple = 0.5f;
        [Tooltip("Speed of the nearest dust as a multiple of Speed.")]
        [SerializeField, Range(0.1f, 4f)] private float nearSpeedMultiple = 2f;
        [SerializeField, Range(0.01f, 1f)] private float farThickness = 0.12f;
        [SerializeField, Range(0.01f, 1f)] private float nearThickness = 0.45f;
        [SerializeField, Range(0f, 1f)] private float farOpacity = 0.3f;
        [SerializeField, Range(0f, 1f)] private float nearOpacity = 1f;

        [NoAutoStaticsCleanup] private static readonly int s_SpeedId = Shader.PropertyToID("Speed");
        [NoAutoStaticsCleanup] private static readonly int s_SpeedScaleId = Shader.PropertyToID("Speed Scale");
        [NoAutoStaticsCleanup] private static readonly int s_LifetimeId = Shader.PropertyToID("Lifetime");
        [NoAutoStaticsCleanup] private static readonly int s_DirectionId = Shader.PropertyToID("Direction");
        [NoAutoStaticsCleanup] private static readonly int s_LineDirectionId = Shader.PropertyToID("Line Direction");
        [NoAutoStaticsCleanup] private static readonly int s_OpacityId = Shader.PropertyToID("Opacity");
        [NoAutoStaticsCleanup] private static readonly int s_ParallaxMinId = Shader.PropertyToID("Parallax Min");
        [NoAutoStaticsCleanup] private static readonly int s_ParallaxMaxId = Shader.PropertyToID("Parallax Max");
        [NoAutoStaticsCleanup] private static readonly int s_ParallaxBlendId = Shader.PropertyToID("Parallax Blend");
        [NoAutoStaticsCleanup] private static readonly int s_FarThicknessId = Shader.PropertyToID("Far Thickness");
        [NoAutoStaticsCleanup] private static readonly int s_NearThicknessId = Shader.PropertyToID("Near Thickness");
        [NoAutoStaticsCleanup] private static readonly int s_FarOpacityId = Shader.PropertyToID("Far Opacity");
        [NoAutoStaticsCleanup] private static readonly int s_NearOpacityId = Shader.PropertyToID("Near Opacity");

        // The graph never sets size, so particles keep VFX Graph's default of 0.1; a still particle is a 0.3 dot.
        private const float k_ParticleSize = 0.1f;
        private const float k_DotScale = 0.3f;
        private const float k_PrewarmStep = 1f / 30f;

        private bool m_Prewarmed;

        private void Reset()
        {
            visualEffect = GetComponent<VisualEffect>();
            viewCamera = GetComponentInParent<Camera>();
        }

        private void Awake()
        {
            if (viewCamera == null)
                viewCamera = GetComponentInParent<Camera>();
            if (visualEffect == null)
                return;

            // Playback starts from the prewarm with these parameters, not the graph's OnPlay with stale ones.
            visualEffect.initialEventName = string.Empty;
            visualEffect.Reinit();
        }

        private void OnEnable() => m_Prewarmed = false;

        private void LateUpdate()
        {
            if (visualEffect == null || viewCamera == null)
                return;

            if (!m_Prewarmed)
            {
                m_Prewarmed = true;
                Prewarm();
                return;
            }

            ApplyParameters();
            GetViewSpan(out var halfLength, out _);
            // Lines travel speed × lifetime themselves, so only the rest of the view needs spawning into.
            var viewLength = halfLength * 2f;
            var band = Mathf.Clamp(viewLength - speed * farSpeedMultiple * lifetime, 0f, viewLength);
            PlaceSpawnLine(halfLength - Random.Range(0f, band));
        }

        // Spawn every line at the upstream edge and simulate until they have swept the whole view.
        private void Prewarm()
        {
            ApplyParameters();
            GetViewSpan(out var halfLength, out _);
            PlaceSpawnLine(halfLength);

            visualEffect.playRate = 1f;
            visualEffect.Reinit();
            visualEffect.Play();
            var slowest = Mathf.Max(0.1f, speed * Mathf.Min(farSpeedMultiple, nearSpeedMultiple));
            var seconds = Mathf.Min(lifetime * 0.9f, halfLength * 2f / slowest);
            visualEffect.Simulate(k_PrewarmStep, (uint)Mathf.CeilToInt(seconds / k_PrewarmStep));
        }

        private void ApplyParameters()
        {
            var flow = FlowDirection();
            var minMultiple = Mathf.Min(farSpeedMultiple, nearSpeedMultiple);
            var maxMultiple = Mathf.Max(Mathf.Max(farSpeedMultiple, nearSpeedMultiple), minMultiple + 0.01f);

            visualEffect.SetFloat(s_SpeedId, speed);
            visualEffect.SetFloat(s_LifetimeId, lifetime);
            visualEffect.SetFloat(s_OpacityId, opacity);
            visualEffect.SetVector2(s_DirectionId, flow);
            visualEffect.SetVector2(s_LineDirectionId, flow);

            // The graph moves particles at Speed × (parallax − 1), so add the 1 the following camera would supply.
            visualEffect.SetFloat(s_ParallaxMinId, 1f + minMultiple);
            visualEffect.SetFloat(s_ParallaxMaxId, 1f + maxMultiple);
            visualEffect.SetFloat(s_ParallaxBlendId, 1f);
            visualEffect.SetFloat(s_FarThicknessId, farThickness);
            visualEffect.SetFloat(s_NearThicknessId, nearThickness);
            visualEffect.SetFloat(s_FarOpacityId, farOpacity);
            visualEffect.SetFloat(s_NearOpacityId, nearOpacity);

            // Line length = size × (dot + (Speed × parallax)² × Speed Scale); solve for the fastest dust.
            var fastest = Mathf.Max(0.01f, speed * (1f + maxMultiple));
            var stretch = Mathf.Max(0f, maxLineLength / k_ParticleSize - k_DotScale);
            visualEffect.SetFloat(s_SpeedScaleId, stretch / (fastest * fastest));
        }

        /// <param name="offsetUpstream">Distance from the view centre, against the flow, to put the spawn line.</param>
        private void PlaceSpawnLine(float offsetUpstream)
        {
            GetViewSpan(out _, out var halfWidth);
            var flow = FlowDirection();
            var centre = (Vector2)viewCamera.transform.position - flow * offsetUpstream;

            // Local +Y (the graph's particle direction) points along the flow; the one-unit spawn line on
            // local X is scaled to span the view.
            transform.SetPositionAndRotation(
                new Vector3(centre.x, centre.y, transform.position.z),
                Quaternion.Euler(0f, 0f, flowHeading - 90f));
            var parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
            transform.localScale = new Vector3(halfWidth * 2f / Mathf.Max(1e-4f, Mathf.Abs(parentScale.x)),
                1f / Mathf.Max(1e-4f, Mathf.Abs(parentScale.y)), 1f / Mathf.Max(1e-4f, Mathf.Abs(parentScale.z)));
        }

        private void GetViewSpan(out float halfLength, out float halfWidth)
        {
            var flow = FlowDirection();
            float halfHeight;
            float halfViewWidth;
            if (viewCamera.orthographic)
            {
                halfHeight = viewCamera.orthographicSize;
            }
            else
            {
                var distance = Mathf.Abs(transform.position.z - viewCamera.transform.position.z);
                halfHeight = distance * Mathf.Tan(viewCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            }
            halfViewWidth = halfHeight * viewCamera.aspect;

            halfLength = Mathf.Abs(flow.x) * halfViewWidth + Mathf.Abs(flow.y) * halfHeight + viewMargin;
            halfWidth = Mathf.Abs(flow.y) * halfViewWidth + Mathf.Abs(flow.x) * halfHeight + viewMargin;
        }

        private Vector2 FlowDirection()
        {
            var radians = flowHeading * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }
    }
}
