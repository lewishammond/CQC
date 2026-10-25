using CQC.Game.Lifecycle;
using CQC.Game.Utils.Rendering;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.VFX;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Drives the ship's speed-line VFX from its velocity and keeps it visible only on the owning
    /// player's camera.
    /// <para>
    /// Speedlines.vfx spawns along a unit line on local X and, every frame, moves every live particle
    /// along local +Y at <c>Speed</c> times (its parallax - 1), so each particle moves across the screen at
    /// its own fixed multiple of the ship's speed (its depth), stretching it with that speed
    /// from a dot into a line. This component sets <c>Speed</c> to the ship's speed (0 at rest, so the
    /// particles are still dots), stretches the spawn line across the view and turns local +Y back
    /// along the direction of travel, so the whole field changes speed and direction at once:
    /// <list type="bullet">
    /// <item>The spawn line jumps to a random point along the travel axis each frame, so particles fill
    /// the whole area rather than streaming in from one edge.</item>
    /// <item>The effect is pre-warmed when it gets its camera, so the view starts full.</item>
    /// </list>
    /// </para>
    /// </summary>
    public class ShipSpeedLines : MonoBehaviour, IRespawnable
    {
        [SerializeField] private VisualEffect visualEffect;
        [SerializeField] private CameraExclusiveRenderer exclusiveRenderer;
        [SerializeField] private ShipMovement movement;

        [Tooltip("Speed (u/s) treated as full intensity. 0 uses the ship's movement profile top speed.")]
        [SerializeField, Min(0f)] private float maxSpeedOverride;
        [Tooltip("Below this speed (u/s) lines spawn, age and fade more slowly, easing into the frozen field you get at rest.")]
        [SerializeField, Min(0.1f)] private float slowTimeSpeed = 3f;
        [Tooltip("Seconds over which the direction lines aim at is smoothed, so small wobbles in the ship's course don't make lines shrink and regrow. Particles still move along the true direction instantly.")]
        [SerializeField, Min(0f)] private float lineAimSmoothing = 0.4f;
        [Tooltip("Smallest course change (degrees) that makes a line shrink away and re-form. Each line picks its own value between this and the max, so they don't all re-form at once.")]
        [SerializeField, Range(1f, 89f)] private float reformAngleMin = 25f;
        [Tooltip("Largest course change (degrees) a line tolerates before it shrinks away and re-forms.")]
        [SerializeField, Range(1f, 89f)] private float reformAngleMax = 50f;
        [Tooltip("Seconds a re-formed line takes to grow back to full length.")]
        [SerializeField, Min(0.01f)] private float regrowTime = 0.15f;
        [Tooltip("Extra units around the owner camera's view that lines spawn in, so they don't pop in at the edges.")]
        [SerializeField, Min(0f)] private float viewMargin = 1f;
        [Tooltip("Half-size (units) of the spawn area when the owner camera's view can't be measured (no camera, or a perspective view that reaches the horizon).")]
        [SerializeField, Min(1f)] private float fallbackHalfSize = 22f;
        [Tooltip("Seconds each line lives. The graph spawns 64 lines a second into a pool of 256, so keep this under 4.")]
        [SerializeField, Range(0.5f, 3.9f)] private float lifetime = 3.5f;
        [Tooltip("Longest line (units), reached at max speed.")]
        [SerializeField, Min(0.1f)] private float maxLineLength = 2.5f;
        [Tooltip("Seconds simulated up front when the effect gets its camera, so the view starts full of lines. Keep it below Lifetime so none die mid-sweep.")]
        [SerializeField, Min(0.1f)] private float prewarmTime = 3f;
        [Tooltip("Overall line opacity. Lower sits them further into the background.")]
        [SerializeField, Range(0f, 1f)] private float opacity = 0.45f;
        [Header("Depth")]
        [Tooltip("On-screen speed of the farthest dust, as a multiple of the ship's speed. Each bit of dust picks its own depth between min and max once, at spawn. Below 1 the dust drifts along with the ship in the world, so it slides past slowly like something far away; 1 is dust standing still in the world.")]
        [SerializeField, Range(0f, 4f)] private float parallaxMin = 0.25f;
        [Tooltip("On-screen speed of the nearest dust, as a multiple of the ship's speed. Above 1 it streams backwards past the ship.")]
        [SerializeField, Range(0f, 4f)] private float parallaxMax = 2.5f;
        [Tooltip("Line thickness (units x10) of the farthest dust.")]
        [SerializeField, Range(0.01f, 1f)] private float farThickness = 0.12f;
        [Tooltip("Line thickness (units x10) of the nearest dust.")]
        [SerializeField, Range(0.01f, 1f)] private float nearThickness = 0.45f;
        [Tooltip("Opacity multiplier for the farthest dust.")]
        [SerializeField, Range(0f, 1f)] private float farOpacity = 0.3f;
        [Tooltip("Opacity multiplier for the nearest dust.")]
        [SerializeField, Range(0f, 1f)] private float nearOpacity = 1f;

        [NoAutoStaticsCleanup] private static readonly int s_SpeedId = Shader.PropertyToID("Speed");
        [NoAutoStaticsCleanup] private static readonly int s_SpeedScaleId = Shader.PropertyToID("Speed Scale");
        [NoAutoStaticsCleanup] private static readonly int s_LifetimeId = Shader.PropertyToID("Lifetime");
        [NoAutoStaticsCleanup] private static readonly int s_DirectionId = Shader.PropertyToID("Direction");
        [NoAutoStaticsCleanup] private static readonly int s_LineDirectionId = Shader.PropertyToID("Line Direction");
        [NoAutoStaticsCleanup] private static readonly int s_ReformAngleMinId = Shader.PropertyToID("Reform Angle Min");
        [NoAutoStaticsCleanup] private static readonly int s_ReformAngleMaxId = Shader.PropertyToID("Reform Angle Max");
        [NoAutoStaticsCleanup] private static readonly int s_RegrowTimeId = Shader.PropertyToID("Regrow Time");
        [NoAutoStaticsCleanup] private static readonly int s_OpacityId = Shader.PropertyToID("Opacity");
        [NoAutoStaticsCleanup] private static readonly int s_ParallaxMinId = Shader.PropertyToID("Parallax Min");
        [NoAutoStaticsCleanup] private static readonly int s_ParallaxMaxId = Shader.PropertyToID("Parallax Max");
        [NoAutoStaticsCleanup] private static readonly int s_ParallaxBlendId = Shader.PropertyToID("Parallax Blend");
        [NoAutoStaticsCleanup] private static readonly int s_FarThicknessId = Shader.PropertyToID("Far Thickness");
        [NoAutoStaticsCleanup] private static readonly int s_NearThicknessId = Shader.PropertyToID("Near Thickness");
        [NoAutoStaticsCleanup] private static readonly int s_FarOpacityId = Shader.PropertyToID("Far Opacity");
        [NoAutoStaticsCleanup] private static readonly int s_NearOpacityId = Shader.PropertyToID("Near Opacity");

        private const float k_PrewarmStep = 1f / 30f;
        // Below this speed (u/s) the ship counts as idle: the direction of travel is noise, so the lines
        // keep their last heading, and the field is frozen.
        private const float k_IdleSpeed = 0.05f;

        private bool m_HasSpeed;
        private bool m_HasSpeedScale;
        private bool m_HasLifetime;
        private bool m_HasDirection;
        private bool m_HasLineDirection;
        private bool m_Prewarmed;
        // The direction of travel, held while the ship is still.
        private float m_TravelHeading;
        // The direction of travel smoothed over lineAimSmoothing; lines re-form along it.
        private Vector2 m_LineAim;
        private float m_ParticleSpeed;

        public Camera OwnerCamera => exclusiveRenderer != null ? exclusiveRenderer.Owner : null;

        private void Reset()
        {
            visualEffect = GetComponent<VisualEffect>();
            exclusiveRenderer = GetComponent<CameraExclusiveRenderer>();
            movement = GetComponentInParent<ShipMovement>();
        }

        private void Awake()
        {
            if (movement == null)
                movement = GetComponentInParent<ShipMovement>();

            if (visualEffect != null)
            {
                m_HasSpeed = visualEffect.HasFloat(s_SpeedId);
                m_HasSpeedScale = visualEffect.HasFloat(s_SpeedScaleId);
                m_HasLifetime = visualEffect.HasFloat(s_LifetimeId);
                m_HasDirection = visualEffect.HasVector2(s_DirectionId);
                m_HasLineDirection = visualEffect.HasVector2(s_LineDirectionId);

                // Playback starts from Prewarm once the parameters are set, not from the graph's own
                // OnPlay with whatever values the prefab happened to hold.
                visualEffect.initialEventName = string.Empty;
                visualEffect.Reinit();
            }

            // Ship forward is local +Y; start the lines along it rather than sideways.
            m_TravelHeading = transform.parent != null ? transform.parent.eulerAngles.z + 90f : 90f;
            m_LineAim = SpeedLinesMath.HeadingToDirection(m_TravelHeading);

            ApplyOwnerState();
        }

        /// <summary>Restricts the lines to <paramref name="ownerCamera"/>; null hides them from every game camera.</summary>
        public void SetOwnerCamera(Camera ownerCamera)
        {
            if (exclusiveRenderer != null)
                exclusiveRenderer.Owner = ownerCamera;
            ApplyOwnerState();
        }

        // Nobody can see an unowned ship's lines, so don't spend GPU time simulating them.
        private void ApplyOwnerState()
        {
            if (visualEffect == null)
                return;

            visualEffect.pause = OwnerCamera == null;
            if (OwnerCamera == null)
                m_Prewarmed = false;
        }

        void IRespawnable.OnDied()
        {
        }

        // The ship teleported; prewarm again so old lines don't streak across the map.
        void IRespawnable.OnRespawned() => m_Prewarmed = false;

        private void LateUpdate()
        {
            if (movement == null || visualEffect == null || OwnerCamera == null)
                return;

            var velocity = movement.Velocity;
            UpdateHeading(velocity);

            if (!m_Prewarmed)
            {
                // Prewarm overrides the parameters for this frame's simulation; normal ones resume next frame.
                m_Prewarmed = true;
                Prewarm();
                return;
            }

            ApplyParameters(velocity.magnitude);
            PlaceSpawnLine();
        }

        private void ApplyParameters(float shipSpeed)
        {
            var maxSpeed = maxSpeedOverride > 0f ? maxSpeedOverride : movement.TopSpeed;

            // The effect's clock slows with the ship, so at low speed lines spawn, age and fade slowly, and
            // at rest it stops: nothing spawns or dies and the field persists as still dots.
            var timeScale = shipSpeed < k_IdleSpeed ? 0f : Mathf.Clamp01(shipSpeed / slowTimeSpeed);
            visualEffect.playRate = timeScale;

            // Every live particle reads Speed each frame, so the whole field changes speed with the ship.
            // A slowed clock also slows particle movement, so Speed is raised to compensate and the
            // stretch (which reads the particle's speed, not the clock) is scaled back down to match.
            var speed = SpeedLinesMath.CompensatedSpeed(shipSpeed, timeScale, slowTimeSpeed);
            m_ParticleSpeed = speed;
            if (m_HasSpeed)
                visualEffect.SetFloat(s_SpeedId, speed);
            if (m_HasLifetime)
                visualEffect.SetFloat(s_LifetimeId, lifetime);
            ApplyReformSettings();
            if (m_HasSpeedScale && maxSpeed > 0f)
            {
                GetParallaxRange(out _, out var maxParallax);
                var stretch = SpeedLinesMath.SpeedScaleForLength(maxLineLength, maxSpeed, maxParallax) * timeScale * timeScale;
                visualEffect.SetFloat(s_SpeedScaleId, stretch);
            }
        }

        private void ApplyReformSettings()
        {
            if (visualEffect.HasFloat(s_OpacityId))
                visualEffect.SetFloat(s_OpacityId, opacity);
            if (visualEffect.HasFloat(s_ReformAngleMinId))
                visualEffect.SetFloat(s_ReformAngleMinId, Mathf.Min(reformAngleMin, reformAngleMax));
            if (visualEffect.HasFloat(s_ReformAngleMaxId))
                visualEffect.SetFloat(s_ReformAngleMaxId, Mathf.Max(reformAngleMin, reformAngleMax));
            if (visualEffect.HasFloat(s_RegrowTimeId))
                visualEffect.SetFloat(s_RegrowTimeId, regrowTime);
            ApplyDepthSettings(1f);
        }

        /// <param name="parallaxBlend">1 = dust moves at its own depth's speed; 0 = all dust moves
        /// at Speed, which the pre-warm sweep needs to spread lines evenly.</param>
        private void ApplyDepthSettings(float parallaxBlend)
        {
            GetParallaxRange(out var min, out var max);
            SetFloatIfPresent(s_ParallaxMinId, min);
            SetFloatIfPresent(s_ParallaxMaxId, max);
            SetFloatIfPresent(s_ParallaxBlendId, parallaxBlend);
            SetFloatIfPresent(s_FarThicknessId, farThickness);
            SetFloatIfPresent(s_NearThicknessId, nearThickness);
            SetFloatIfPresent(s_FarOpacityId, farOpacity);
            SetFloatIfPresent(s_NearOpacityId, nearOpacity);
        }

        // The graph remaps depth from this range, so keep it ordered and non-empty.
        private void GetParallaxRange(out float min, out float max)
        {
            min = Mathf.Min(parallaxMin, parallaxMax);
            max = Mathf.Max(Mathf.Max(parallaxMin, parallaxMax), min + 0.01f);
        }

        private void SetFloatIfPresent(int id, float value)
        {
            if (visualEffect.HasFloat(id))
                visualEffect.SetFloat(id, value);
        }

        /// <summary>
        /// Particles move along the direction of travel straight away. Each particle's line keeps its own
        /// direction in the graph: when travel drifts past that particle's tolerance, the line collapses
        /// to a dot, re-aims and regrows, so lines re-form along a new direction instead of rotating.
        /// </summary>
        private void UpdateHeading(Vector2 velocity)
        {
            // At rest the direction of travel is noise, so everything keeps its last heading.
            if (velocity.sqrMagnitude >= k_IdleSpeed * k_IdleSpeed)
                m_TravelHeading = Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg;

            var travel = SpeedLinesMath.HeadingToDirection(m_TravelHeading);
            m_LineAim = SpeedLinesMath.SmoothDirection(m_LineAim, travel, lineAimSmoothing, Time.deltaTime);

            // Particles flow backwards past the ship.
            if (m_HasDirection)
                visualEffect.SetVector2(s_DirectionId, -travel);
            if (m_HasLineDirection)
                visualEffect.SetVector2(s_LineDirectionId, -m_LineAim);
        }

        /// <summary>
        /// Jumping the spawn line along the travel axis each frame spreads particles over the whole view.
        /// The faster lines move, the more the jumps favour the front edge, so lines cross the whole view
        /// instead of leaving it half-way through their life. It only jumps within the owner camera's view: the graph's culling bounds are a strip around the
        /// spawn line, so a line placed off-screen would cull the entire effect for that frame.
        /// </summary>
        private void PlaceSpawnLine()
        {
            GetViewSpan(out _, out var centreOffset, out var halfLength, out _);
            var band = SpeedLinesMath.SpawnBandLength(halfLength * 2f, m_ParticleSpeed * lifetime);
            PlaceSpawnLine(centreOffset + halfLength - Random.Range(0f, band));
        }

        private void PlaceSpawnLine(float offsetAlongTravel)
        {
            GetViewSpan(out var travel, out _, out _, out var halfWidth);
            var centre = movement.CenterOfMass + travel * offsetAlongTravel;

            // Local +Y (the graph's particle direction) points back along the direction of travel, and
            // the graph's one-unit spawn line on local X is scaled to span the view.
            transform.SetPositionAndRotation(
                new Vector3(centre.x, centre.y, transform.position.z),
                Quaternion.Euler(0f, 0f, m_TravelHeading + 90f));
            transform.localScale = new Vector3(halfWidth * 2f, 1f, 1f);
        }

        /// <summary>
        /// The owner camera's view measured along the travel direction (centre offset from the ship and
        /// half-length) and across it (half-width), padded by <see cref="viewMargin"/>.
        /// </summary>
        private void GetViewSpan(out Vector2 travel, out float centreOffset, out float halfLength, out float halfWidth)
        {
            travel = SpeedLinesMath.HeadingToDirection(m_TravelHeading);
            var across = new Vector2(-travel.y, travel.x);

            var camera = OwnerCamera;
            if (camera != null && !camera.orthographic &&
                TryGetPerspectiveViewSpan(camera, travel, out centreOffset, out halfLength, out halfWidth))
            {
                halfLength += viewMargin;
                halfWidth += viewMargin;
                return;
            }

            if (camera == null || !camera.orthographic)
            {
                centreOffset = 0f;
                halfLength = fallbackHalfSize;
                halfWidth = fallbackHalfSize;
                return;
            }

            var viewHalfHeight = camera.orthographicSize;
            var viewHalfWidth = viewHalfHeight * camera.aspect;
            var toCamera = (Vector2)camera.transform.position - movement.CenterOfMass;
            centreOffset = Vector2.Dot(toCamera, travel);
            halfLength = SpeedLinesMath.ViewHalfExtent(travel, viewHalfWidth, viewHalfHeight) + viewMargin;
            halfWidth = SpeedLinesMath.ViewHalfExtent(across, viewHalfWidth, viewHalfHeight) + viewMargin;
        }

        /// <summary>
        /// A perspective camera sees a footprint on the play plane that depends on its distance, field of view and
        /// tilt, and its look-ahead puts that footprint off-centre from the ship. Measure it from where the view's
        /// corners land on the lines' plane. Fails if a corner never reaches the plane (it looks above the horizon).
        /// </summary>
        private bool TryGetPerspectiveViewSpan(Camera camera, Vector2 travel, out float centreOffset,
            out float halfLength, out float halfWidth)
        {
            centreOffset = halfLength = halfWidth = 0f;
            float planeZ = transform.position.z;
            if (!SpeedLinesMath.TryIntersectPlaneZ(camera.ViewportPointToRay(new Vector3(0f, 0f, 0f)), planeZ, out var c0) ||
                !SpeedLinesMath.TryIntersectPlaneZ(camera.ViewportPointToRay(new Vector3(1f, 0f, 0f)), planeZ, out var c1) ||
                !SpeedLinesMath.TryIntersectPlaneZ(camera.ViewportPointToRay(new Vector3(0f, 1f, 0f)), planeZ, out var c2) ||
                !SpeedLinesMath.TryIntersectPlaneZ(camera.ViewportPointToRay(new Vector3(1f, 1f, 0f)), planeZ, out var c3))
                return false;

            SpeedLinesMath.ViewSpanFromCorners(movement.CenterOfMass, travel, c0, c1, c2, c3,
                out centreOffset, out halfLength, out halfWidth);
            return true;
        }

        /// <summary>
        /// Simulate runs every step from one spawn-line position, so jumping the line can't spread the
        /// pre-warm. Instead, spawn from the front edge and run particles just fast enough to sweep the
        /// whole area in <see cref="prewarmTime"/>: they end up spread evenly front to back, then slow to
        /// the real speed next frame.
        /// </summary>
        private void Prewarm()
        {
            GetViewSpan(out _, out var centreOffset, out var halfLength, out _);
            var sweepSpeed = SpeedLinesMath.PrewarmSweepSpeed(halfLength * 2f, prewarmTime);
            if (m_HasSpeed)
                visualEffect.SetFloat(s_SpeedId, sweepSpeed);
            if (m_HasLifetime)
                visualEffect.SetFloat(s_LifetimeId, lifetime);
            ApplyReformSettings();
            ApplyDepthSettings(0f);

            PlaceSpawnLine(centreOffset + halfLength);
            visualEffect.playRate = 1f;
            visualEffect.Reinit();
            visualEffect.Play();
            visualEffect.Simulate(k_PrewarmStep, (uint)Mathf.CeilToInt(prewarmTime / k_PrewarmStep));
        }
    }
}
