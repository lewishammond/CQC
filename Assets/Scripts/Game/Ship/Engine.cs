using CQC.Game.ParticleSim;
using CQC.Game.Physics;
using CQC.Game.UI.Palette;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Drives a pixel-art engine flame on the CPU <see cref="ParticleSim.Spawner"/> from a 0-1
    /// throttle. One component per engine, so a ship's big and small engines are the same
    /// component with different authored sizes. Every particle this frame is shaped in one Burst
    /// job (position, taper, fan angle, colour), then handed to the sibling Spawner in a single
    /// batch, so continuous attached emission costs no per-frame GC even with many ships/engines
    /// in a scene. Particles collide with Physics Core 2D shapes (destructible hulls/terrain) but
    /// ignore the ship's own hull via <see cref="Spawner.IgnoredBody"/>.
    /// </summary>
    [RequireComponent(typeof(Spawner))]
    public class Engine : MonoBehaviour
    {
        public enum EmitShape
        {
            Point,
            Square
        }

        public enum EngineRole
        {
            /// <summary>Main drive: follows the ship's forward thrust.</summary>
            Main,
            /// <summary>Manoeuvring thruster: fires when its push helps the current strafe, reverse, brake or turn.</summary>
            Support
        }

        [Header("Role")]
        [SerializeField] private EngineRole role = EngineRole.Main;
        [SerializeField, Tooltip("Support only: fires to push the ship (strafe, reverse, braking).")]
        private bool fireForMovement = true;
        [SerializeField, Tooltip("Support only: fires to spin the ship (turning).")]
        private bool fireForRotation = true;

        [Header("Nozzle")]
        [SerializeField] private EmitShape emitShape = EmitShape.Point;
        [SerializeField] private Vector2Int nozzleSizePixels = new(6, 1);
        [SerializeField, Range(1, 6)] private int streamCount = 3;
        [SerializeField, Range(0f, 1f), Tooltip("How much shorter the outer streams are than the centre stream.")]
        private float sideStreamLength = 0.55f;
        [SerializeField, Range(0f, 45f), Tooltip("Half-angle the outer streams fan out to, forming the flame's triangle silhouette.")]
        private float streamSpreadDegrees = 10f;

        [Header("Flame shape")]
        [SerializeField] private int minFlameLengthPixels = 8;
        [SerializeField] private int maxFlameLengthPixels = 48;
        [SerializeField] private float pixelsPerUnit = 100f;
        [SerializeField, Min(0.02f)] private float baseLifetimeSeconds = 0.18f;
        [SerializeField, Range(0.5f, 4f)] private float taperExponent = 1.4f;
        [SerializeField, Range(0f, 1f)] private float lengthJitter = 0.25f;
        [SerializeField, Range(0f, 1f)] private float speedJitter = 0.15f;
        [SerializeField, Range(0f, 20f)] private float lateralJitterDegrees = 4f;
        [SerializeField] private Vector2Int particleSizePixelsRange = new(1, 2);

        [Header("Colour")]
        [SerializeField, GradientUsage(true)] private Gradient flameColour = DefaultFlameColour();
        [SerializeField, Min(0f)] private float idleIntensity = 1f;
        [SerializeField, Min(0f)] private float maxIntensity = 2.5f;

        [Header("Emission")]
        [SerializeField] private float idleEmissionRate = 90f;
        [SerializeField] private float maxEmissionRate = 400f;
        [SerializeField, Range(0f, 1f)] private float inheritVelocity = 1f;
        [SerializeField, Range(0f, 1f), Tooltip("How much of the hull's spin the exhaust inherits (the nozzle's swing around the centre of mass). 0 keeps the flame steady through small aim corrections; 1 makes it whip around with the hull.")]
        private float inheritSpin;

        [Header("Collision")]
        [SerializeField] private bool collide = true;
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField, Min(0.001f)] private float particleRadius = 0.02f;
        [SerializeField, Range(0f, 1f)] private float bounciness = 0.15f;
        [SerializeField, Tooltip("Excludes the ship's own hull from collision, so exhaust at the nozzle doesn't immediately splash on launch.")]
        private bool ignoreOwnerHull = true;

        [Header("Response")]
        [SerializeField] private float throttleResponse = 12f;

        [Header("Nozzle Light")]
        [SerializeField, Tooltip("Optional 2D light at the nozzle that glows on the hull with throttle.")]
        private Light2D nozzleLight;
        [SerializeField, Min(0f)] private float idleLightIntensity;
        [SerializeField, Min(0f)] private float maxLightIntensity = 1.5f;
        [SerializeField, Range(0f, 1f), Tooltip("How much the light flickers, as a fraction of its intensity.")]
        private float lightFlicker = 0.15f;

        [Header("Sorting")]
        [SerializeField, Tooltip("The flame draws one order below this sprite. Empty: the first SpriteRenderer on the owning ship.")]
        private SpriteRenderer drawUnder;

        private Spawner m_Spawner;
        private PhysicsPose m_OwnerPose;
        private NativeArray<Spawner.ParticleEmission> m_EmissionBuffer;

        private float m_TargetThrottle;
        private float m_DisplayedThrottle;
        private float m_EmissionAccumulator;
        private bool m_HasPreviousPosition;
        private Vector2 m_PreviousPosition;
        private uint m_RandomSeed;

        public float Throttle => m_TargetThrottle;
        public EngineRole Role => role;
        public bool FiresForMovement => fireForMovement;
        public bool FiresForRotation => fireForRotation;
        /// <summary>World-space push this engine gives the hull: opposite its exhaust.</summary>
        public Vector2 ThrustDirection => transform.up;

        private void Awake()
        {
            m_Spawner = GetComponent<Spawner>();
            m_RandomSeed = (uint)UnityEngine.Random.Range(1, int.MaxValue);
        }

        private void OnEnable()
        {
            m_OwnerPose = GetComponentInParent<PhysicsPose>();
            m_HasPreviousPosition = false;
            ConfigureSpawner();
        }

        private void OnDisable()
        {
            if (m_Spawner != null)
                m_Spawner.Stop(true);
            if (nozzleLight != null)
                nozzleLight.enabled = false;
        }

        private void OnDestroy()
        {
            if (m_EmissionBuffer.IsCreated)
                m_EmissionBuffer.Dispose();
        }

        private void OnValidate()
        {
            nozzleSizePixels = Vector2Int.Max(Vector2Int.zero, nozzleSizePixels);
            maxFlameLengthPixels = Mathf.Max(minFlameLengthPixels, maxFlameLengthPixels);
            pixelsPerUnit = Mathf.Max(1f, pixelsPerUnit);
            particleSizePixelsRange = new Vector2Int(
                Mathf.Max(1, particleSizePixelsRange.x),
                Mathf.Max(particleSizePixelsRange.x, particleSizePixelsRange.y));
            maxEmissionRate = Mathf.Max(idleEmissionRate, maxEmissionRate);
            maxIntensity = Mathf.Max(idleIntensity, maxIntensity);
            maxLightIntensity = Mathf.Max(idleLightIntensity, maxLightIntensity);

            if (isActiveAndEnabled && m_Spawner != null)
                ConfigureSpawner();
        }

        private void Update()
        {
            m_DisplayedThrottle = EngineFlameMath.SmoothThrottle(
                m_DisplayedThrottle, m_TargetThrottle, throttleResponse, Time.deltaTime);

            EmitFlame(Time.deltaTime);
            UpdateNozzleLight();
        }

        private void UpdateNozzleLight()
        {
            if (nozzleLight == null)
                return;

            float intensity = EngineFlameMath.Lerp01ByThrottle(idleLightIntensity, maxLightIntensity, m_DisplayedThrottle);
            float flicker = 1f + (Mathf.PerlinNoise(Time.time * 18f, m_RandomSeed % 1000) * 2f - 1f) * lightFlicker;
            nozzleLight.intensity = intensity * flicker;
            nozzleLight.enabled = intensity > 0.001f;
        }

        /// <summary>Sets the engine's throttle. Clamped to 0-1; 0 keeps a small idle flicker.</summary>
        public void SetThrottle(float throttle)
        {
            m_TargetThrottle = EngineFlameMath.ClampThrottle(throttle);
        }

        /// <summary>Replaces the flame's colour-over-lifetime gradient at runtime. HDR-capable.</summary>
        public void SetColour(Gradient gradient)
        {
            flameColour = gradient ?? DefaultFlameColour();
            if (m_Spawner != null)
                m_Spawner.ColourOverLifetime = flameColour;
        }

        private void ConfigureSpawner()
        {
            if (m_Spawner == null)
                return;

            // This component drives emission itself (see EmitFlame), so the Spawner's own
            // rate/burst emitter must stay off; it is only used as the simulation/render backend.
            // This component emits explicitly through Spawner.Emit(ReadOnlySpan<ParticleEmission>)
            // every frame, which doesn't check IsPlaying, so the Spawner's own emitter (gated by
            // EmissionRate/BurstCount/PlayOnEnable) just needs to stay off; Play()/Stop() are unused.
            m_Spawner.PlayOnEnable = false;
            m_Spawner.EmissionRate = 0f;
            m_Spawner.BurstCount = 0;
            m_Spawner.SetKeepAlive(true);
            m_Spawner.ConfigureVisuals(
                AnimationCurve.Linear(0f, 1f, 1f, 1f),
                AnimationCurve.EaseInOut(0f, 1f, 1f, 0.25f),
                AnimationCurve.Linear(0f, 1f, 1f, 1f),
                flameColour);
            m_Spawner.ConfigureCollisions(collide, collisionMask, particleRadius, bounciness);
            m_Spawner.SizeSnap = EngineFlameMath.PixelsToUnits(1f, pixelsPerUnit);
            m_Spawner.IgnoredBody = ignoreOwnerHull && m_OwnerPose != null ? m_OwnerPose.body : default;

            SpriteRenderer hull = drawUnder != null
                ? drawUnder
                : m_OwnerPose != null ? m_OwnerPose.GetComponentInChildren<SpriteRenderer>() : null;
            if (hull != null)
                m_Spawner.SetSorting(hull.sortingLayerID, hull.sortingOrder - 1);
        }

        private void EmitFlame(float deltaTime)
        {
            if (m_Spawner == null || deltaTime <= 0f)
                return;

            Vector2 nozzleWorldPos = transform.position;
            if (!m_HasPreviousPosition)
            {
                m_PreviousPosition = nozzleWorldPos;
                m_HasPreviousPosition = true;
            }

            // A physics-driven hull only moves its transform on frames with a fixed step, so the
            // transform delta alternates between zero and a spike; particles emitted on the zero
            // frames get left behind as a dotted trail. Read the nozzle's true velocity off the body.
            PhysicsBody ownerBody = m_OwnerPose != null ? m_OwnerPose.body : default;
            Vector2 emitterVelocity;
            if (ownerBody.isValid)
            {
                // Tiny aim corrections barely turn the hull but swing the nozzle sideways, and particles keep that
                // velocity for life, so inheriting it makes the flame shake. Inherit the travel, and only as much
                // of the spin as asked for.
                Vector2 travelVelocity = ownerBody.linearVelocity;
                emitterVelocity = Vector2.LerpUnclamped(travelVelocity,
                    ownerBody.GetWorldPointVelocity(nozzleWorldPos), inheritSpin);
                m_PreviousPosition = nozzleWorldPos - emitterVelocity * deltaTime;
            }
            else
            {
                emitterVelocity = (nozzleWorldPos - m_PreviousPosition) / deltaTime;
            }

            float rate = EngineFlameMath.Lerp01ByThrottle(idleEmissionRate, maxEmissionRate, m_DisplayedThrottle);
            m_EmissionAccumulator += rate * deltaTime;
            int count = Mathf.FloorToInt(m_EmissionAccumulator);

            if (count > 0)
            {
                m_EmissionAccumulator -= count;
                EmitParticles(count, nozzleWorldPos, emitterVelocity, deltaTime);
            }

            m_PreviousPosition = nozzleWorldPos;
        }

        private void EmitParticles(int count, Vector2 nozzleWorldPos, Vector2 emitterVelocity, float deltaTime)
        {
            EnsureBufferCapacity(count);

            float lengthUnits = EngineFlameMath.PixelsToUnits(
                EngineFlameMath.Lerp01ByThrottle(minFlameLengthPixels, maxFlameLengthPixels, m_DisplayedThrottle),
                pixelsPerUnit);
            float intensity = EngineFlameMath.Lerp01ByThrottle(idleIntensity, maxIntensity, m_DisplayedThrottle);
            float nozzleHalfWidthUnits = emitShape == EmitShape.Square
                ? EngineFlameMath.PixelsToUnits(nozzleSizePixels.x, pixelsPerUnit) * 0.5f
                : 0f;

            float rotationRadians = transform.eulerAngles.z * Mathf.Deg2Rad;
            // Backward exhaust = -ShipFlightModel.Forward, i.e. (sin, -cos) in world space.
            var exhaustDirection = new float2(Mathf.Sin(rotationRadians), -Mathf.Cos(rotationRadians));
            var lateralAxis = new float2(-exhaustDirection.y, exhaustDirection.x);

            m_RandomSeed = m_RandomSeed * 747796405u + 2891336453u;

            var job = new EngineEmissionJob
            {
                Count = count,
                StreamCount = Mathf.Max(1, streamCount),
                NozzleHalfWidth = nozzleHalfWidthUnits,
                StreamSpreadRadians = streamSpreadDegrees * Mathf.Deg2Rad,
                LateralJitterRadians = lateralJitterDegrees * Mathf.Deg2Rad,
                TaperExponent = taperExponent,
                BaseLifetime = baseLifetimeSeconds,
                SideStreamLength = sideStreamLength,
                LengthJitter = lengthJitter,
                SpeedJitter = speedJitter,
                ReferenceSpeed = lengthUnits / baseLifetimeSeconds,
                ExhaustDirection = exhaustDirection,
                LateralAxis = lateralAxis,
                PreviousPosition = m_PreviousPosition,
                CurrentPosition = nozzleWorldPos,
                EmitterVelocity = emitterVelocity,
                InheritVelocityFactor = inheritVelocity,
                DeltaTime = deltaTime,
                MinSize = EngineFlameMath.PixelsToUnits(particleSizePixelsRange.x, pixelsPerUnit),
                MaxSize = EngineFlameMath.PixelsToUnits(particleSizePixelsRange.y, pixelsPerUnit),
                PixelSize = EngineFlameMath.PixelsToUnits(1f, pixelsPerUnit),
                Intensity = intensity,
                Seed = m_RandomSeed,
                Output = m_EmissionBuffer
            };
            // A few dozen particles a frame: scheduling across workers costs more than the work, so run inline (still Burst).
            job.Run(count);

            m_Spawner.Emit(m_EmissionBuffer.GetSubArray(0, count).AsReadOnlySpan());
        }

        private void EnsureBufferCapacity(int required)
        {
            if (m_EmissionBuffer.IsCreated && m_EmissionBuffer.Length >= required)
                return;

            if (m_EmissionBuffer.IsCreated)
                m_EmissionBuffer.Dispose();

            m_EmissionBuffer = new NativeArray<Spawner.ParticleEmission>(
                Mathf.NextPowerOfTwo(Mathf.Max(16, required)), Allocator.Persistent);
        }

        /// <summary>
        /// Shapes every particle emitted this frame: sub-frame spawn position (so a fast-moving
        /// emitter doesn't leave gaps), which stream/lateral offset it belongs to, a taper-driven
        /// lifetime so each stream narrows to a point, a fan angle for the flame's triangle
        /// silhouette, and an HDR start colour driven by throttle.
        /// </summary>
        [BurstCompile(OptimizeFor = OptimizeFor.Performance, FloatMode = FloatMode.Fast, FloatPrecision = FloatPrecision.Low)]
        private struct EngineEmissionJob : IJobParallelFor
        {
            public int Count;
            public int StreamCount;
            public float NozzleHalfWidth;
            public float StreamSpreadRadians;
            public float LateralJitterRadians;
            public float TaperExponent;
            public float BaseLifetime;
            public float SideStreamLength;
            public float LengthJitter;
            public float SpeedJitter;
            public float ReferenceSpeed;
            public float2 ExhaustDirection;
            public float2 LateralAxis;
            public float2 PreviousPosition;
            public float2 CurrentPosition;
            public float2 EmitterVelocity;
            public float InheritVelocityFactor;
            public float DeltaTime;
            public float MinSize;
            public float MaxSize;
            public float PixelSize;
            public float Intensity;
            public uint Seed;

            public NativeArray<Spawner.ParticleEmission> Output;

            public void Execute(int index)
            {
                var random = Unity.Mathematics.Random.CreateFromIndex((uint)index + Seed);
                float t = Count > 1 ? (index + random.NextFloat()) / Count : random.NextFloat();

                float streamCentre = 0f;
                if (StreamCount > 1)
                {
                    int stream = math.min(StreamCount - 1, (int)(random.NextFloat() * StreamCount));
                    streamCentre = EngineFlameMath.StreamCentre(stream, StreamCount);
                }

                float u = math.clamp(
                    streamCentre + (random.NextFloat() * 2f - 1f) * (1f / StreamCount), -1f, 1f);

                float lengthScale = math.lerp(1f, SideStreamLength, math.abs(streamCentre));
                float jitterScale = 1f + (random.NextFloat() * 2f - 1f) * LengthJitter;
                float lifetime = EngineFlameMath.TaperedLifetime(u, TaperExponent, BaseLifetime) * lengthScale * jitterScale;

                float speedScale = 1f + (random.NextFloat() * 2f - 1f) * SpeedJitter;
                float speed = ReferenceSpeed * speedScale;

                float angle = u * StreamSpreadRadians + (random.NextFloat() * 2f - 1f) * LateralJitterRadians;
                float sinA = math.sin(angle);
                float cosA = math.cos(angle);
                var direction = new float2(
                    ExhaustDirection.x * cosA - ExhaustDirection.y * sinA,
                    ExhaustDirection.x * sinA + ExhaustDirection.y * cosA);

                // Mirrors EngineFlameMath.SubFrameSpawnPosition (float2 here for Burst).
                var basePosition = math.lerp(PreviousPosition, CurrentPosition, t) +
                    EmitterVelocity * ((1f - t) * DeltaTime);
                var spawnPosition = basePosition + LateralAxis * (u * NozzleHalfWidth);

                Output[index] = new Spawner.ParticleEmission
                {
                    Position = spawnPosition,
                    Velocity = direction * speed,
                    InheritedVelocity = EmitterVelocity * InheritVelocityFactor,
                    Lifetime = lifetime,
                    // Edge particles barely live (taper), so at full size they'd sit at the nozzle
                    // corners as fat dots; shrink them toward one pixel like the lifetime narrows.
                    Size = math.max(PixelSize, math.round(
                        math.lerp(random.NextFloat(MinSize, MaxSize), PixelSize, math.abs(u)) / PixelSize) * PixelSize),
                    StartColour = new Color(Intensity, Intensity, Intensity, 1f)
                };
            }
        }

        // Palette swatches only: the hull's accent yellow at the nozzle cooling to wine. The HDR glow comes from the
        // throttle-driven intensity multiplier (idle/max intensity), not from off-palette keys.
        internal static Gradient DefaultFlameColour()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Superficial35Palette.Yellow, 0f),
                    new GradientColorKey(Superficial35Palette.Gold, 0.25f),
                    new GradientColorKey(Superficial35Palette.Orange, 0.55f),
                    new GradientColorKey(Superficial35Palette.Red, 0.8f),
                    new GradientColorKey(Superficial35Palette.Wine, 1f)
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(1f, 0.7f),
                    new GradientAlphaKey(0f, 1f)
                });
            return gradient;
        }

        private void OnDrawGizmosSelected()
        {
            Vector2 nozzleSize = emitShape == EmitShape.Square
                ? new Vector2(nozzleSizePixels.x / pixelsPerUnit, nozzleSizePixels.y / pixelsPerUnit)
                : Vector2.zero;
            float maxLength = maxFlameLengthPixels / pixelsPerUnit;
            float spreadRadians = streamSpreadDegrees * Mathf.Deg2Rad;

            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = Color.yellow;
            if (nozzleSize != Vector2.zero)
                Gizmos.DrawWireCube(Vector3.zero, new Vector3(nozzleSize.x, nozzleSize.y, 0f));

            Vector3 left = new(-nozzleSize.x * 0.5f - Mathf.Sin(spreadRadians) * maxLength, -maxLength * Mathf.Cos(spreadRadians), 0f);
            Vector3 right = new(nozzleSize.x * 0.5f + Mathf.Sin(spreadRadians) * maxLength, -maxLength * Mathf.Cos(spreadRadians), 0f);
            Vector3 tip = new(0f, -maxLength, 0f);
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.6f);
            Gizmos.DrawLine(new Vector3(-nozzleSize.x * 0.5f, 0f, 0f), left);
            Gizmos.DrawLine(new Vector3(nozzleSize.x * 0.5f, 0f, 0f), right);
            Gizmos.DrawLine(new Vector3(-nozzleSize.x * 0.5f, 0f, 0f), tip);
            Gizmos.DrawLine(new Vector3(nozzleSize.x * 0.5f, 0f, 0f), tip);
        }
    }
}
