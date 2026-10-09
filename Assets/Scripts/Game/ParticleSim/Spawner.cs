using System;
using System.Collections.Generic;
using CQC.Game.ExecutionOrder;
using CQC.Game.Physics;
using CQC.Game.Utils.ObjectPools;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.Rendering;

namespace CQC.Game.ParticleSim
{
    [DisallowMultipleComponent, SchedulesJobs]
    public sealed class Spawner : MonoBehaviour, IReturnToPool<GameObject>
    {
        private const int k_CurveSamples = 64;
        private const int k_DefaultCapacity = 512;

        public enum SpawnShape
        {
            Point,
            Circle,
            Box
        }

        public enum DirectionShape
        {
            Circle,
            Cone,
            Line
        }

        [Serializable]
        public struct SpawnParams
        {
            [Min(1)] public int Count;
            public Vector3 CenterPos;
            [Min(0f)] public float Radius;
            public SpawnShape Shape;
            public Vector2 BoxSize;
            public bool FromEdge;
            public DirectionShape Direction;
            public float DirectionAngle;
            [Range(0f, 360f)] public float ConeAngle;
            public Vector2 MinMaxSpeed;
            // Used as the angular range by Circle direction mode. A zero range means 0..360 degrees.
            public Vector2 MinMaxDirection;
            public Vector2 MinMaxLifetime;
            public Vector2 MinMaxSize;
            public Vector2 MinMaxRotation;
            public Vector2 MinMaxAngularVelocity;
        }

        /// <summary>A point burst with its own position, colour, and world-space heading.</summary>
        [Serializable]
        public struct PointBurst
        {
            public int Count;
            public Vector3 Position;
            public Color StartColour;
            public float WorldDirectionAngle;
        }

        /// <summary>
        /// One particle with fully explicit spawn state, for callers (e.g. a Burst job shaping
        /// continuous engine exhaust) that compute every particle's motion themselves instead of
        /// using the Spawner's own randomized area/direction/speed ranges.
        /// </summary>
        [Serializable]
        public struct ParticleEmission
        {
            public Vector2 Position;
            public Vector2 Velocity;
            public Vector2 InheritedVelocity;
            public float Lifetime;
            public float Size;
            public Color StartColour;
        }

        [Header("Particle")]
        [SerializeField, Tooltip("The particle prefab. Its SpriteRenderer supplies the sprite for all particles.")]
        private SpriteRenderer particlePrefab;
        [SerializeField] private Material particleMaterial;
        [SerializeField, Tooltip("2D sorting layer the particles draw in, like a SpriteRenderer's.")]
        private int sortingLayerID;
        [SerializeField, Tooltip("Order within the sorting layer; lower draws underneath.")]
        private int sortingOrder;

        [Header("Emission")]
        [SerializeField] private bool playOnEnable;
        [SerializeField] private bool loop;
        [SerializeField, Min(0f)] private float duration = 5f;
        [SerializeField, Min(0f)] private float emissionRate = 30f;
        [SerializeField, Min(0)] private int burstCount;

        [Header("Initial Particle")]
        [SerializeField] private SpawnShape spawnShape = SpawnShape.Point;
        [SerializeField, Min(0f)] private float spawnRadius = 0.25f;
        [SerializeField] private Vector2 spawnBoxSize = Vector2.one;
        [SerializeField] private bool spawnFromEdge;
        [SerializeField] private DirectionShape directionShape = DirectionShape.Circle;
        [SerializeField] private float directionAngle;
        [SerializeField, Range(0f, 360f)] private float coneAngle = 45f;
        [SerializeField] private Vector2 speed = new(1f, 4f);
        [SerializeField] private Vector2 lifetime = new(0.5f, 2f);
        [SerializeField] private Vector2 size = new(0.1f, 0.35f);
        [SerializeField] private Color startColour = Color.white;
        [SerializeField] private Vector2 rotation = new(0f, 360f);
        [SerializeField] private Vector2 angularVelocity = new(-180f, 180f);

        [Header("Over Lifetime")]
        [SerializeField] private AnimationCurve speedOverLifetime = AnimationCurve.Linear(0f, 1f, 1f, 1f);
        [SerializeField] private AnimationCurve sizeOverLifetime = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        [SerializeField] private AnimationCurve alphaOverLifetime = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        [SerializeField, GradientUsage(true)] private Gradient colourOverLifetime = new();

        [Header("2D Collisions")]
        [SerializeField] private bool enableCollisions;
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField, Min(0.001f)] private float particleRadius = 0.05f;
        [SerializeField, Range(0f, 1.5f)] private float bounciness = 0.75f;
        [SerializeField, Min(0f)] private float collisionSkin = 0.001f;
        [SerializeField, Min(0.05f)] private float collisionWorldRefreshInterval = 0.5f;

        private int m_ParticleCount;
        private NativeArray<ParticleState> m_States;
        private NativeArray<float> m_SpeedSamples;
        private NativeArray<float> m_SizeSamples;
        private NativeArray<Color> m_ColourSamples;
        private NativeArray<ParticleRenderData> m_RenderData;
        private Material m_RuntimeParticleMaterial;
        private Texture2D m_ColourOverLifetimeTexture;
        private Sprite m_RenderSprite;

        private IObjectPool<GameObject> m_SpawnerPool;
        private Unity.Jobs.JobHandle m_SimulationHandle;
        private bool m_JobScheduled;
        private bool m_IsPlaying;
        private bool m_EmittedInitialBurst;
        private bool m_CurvesDirty = true;
        private float m_PlaybackTime;
        private float m_EmissionAccumulator;
        private Gradient m_DefaultColourOverLifetime;
        private bool m_RestoreDefaultColourOverLifetimeOnEnable;
        private bool m_KeepAlive;

        public int ActiveParticleCount => m_ParticleCount;

        /// <summary>The runtime material that renders all particles of this spawner in one instanced batch.</summary>
        public Material RenderMaterial => m_RuntimeParticleMaterial;
        public bool IsPlaying => m_IsPlaying;
        public SpriteRenderer ParticlePrefab
        {
            get => particlePrefab;
            set
            {
                particlePrefab = value;
                m_RenderSprite = null;
            }
        }
        public Material ParticleMaterial
        {
            get => particleMaterial;
            set
            {
                particleMaterial = value;
                RecreateRuntimeMaterial();
            }
        }
        public bool PlayOnEnable { get => playOnEnable; set => playOnEnable = value; }
        public bool Loop { get => loop; set => loop = value; }
        public float Duration { get => duration; set => duration = Mathf.Max(0f, value); }
        public float EmissionRate { get => emissionRate; set => emissionRate = Mathf.Max(0f, value); }
        public int BurstCount { get => burstCount; set => burstCount = Mathf.Max(0, value); }
        public SpawnShape AreaShape { get => spawnShape; set => spawnShape = value; }
        public float SpawnRadius { get => spawnRadius; set => spawnRadius = Mathf.Max(0f, value); }
        public Vector2 SpawnBoxSize
        {
            get => spawnBoxSize;
            set => spawnBoxSize = new Vector2(Mathf.Abs(value.x), Mathf.Abs(value.y));
        }
        public bool SpawnFromEdge { get => spawnFromEdge; set => spawnFromEdge = value; }
        public DirectionShape EmissionDirection { get => directionShape; set => directionShape = value; }
        public float DirectionAngle { get => directionAngle; set => directionAngle = value; }
        public float ConeAngle { get => coneAngle; set => coneAngle = Mathf.Clamp(value, 0f, 360f); }
        public Vector2 SpeedRange { get => speed; set => speed = ClampRange(value, 0f); }
        public Vector2 LifetimeRange { get => lifetime; set => lifetime = ClampRange(value, 0.001f); }
        public Vector2 SizeRange { get => size; set => size = ClampRange(value, 0f); }
        public Color StartColour { get => startColour; set => startColour = value; }
        public Vector2 RotationRange { get => rotation; set => rotation = value; }
        public Vector2 AngularVelocityRange { get => angularVelocity; set => angularVelocity = value; }
        public AnimationCurve SpeedOverLifetime
        {
            get => speedOverLifetime;
            set { speedOverLifetime = value ?? AnimationCurve.Linear(0f, 1f, 1f, 1f); m_CurvesDirty = true; }
        }
        public AnimationCurve SizeOverLifetime
        {
            get => sizeOverLifetime;
            set { sizeOverLifetime = value ?? AnimationCurve.Linear(0f, 1f, 1f, 1f); m_CurvesDirty = true; }
        }
        public AnimationCurve AlphaOverLifetime
        {
            get => alphaOverLifetime;
            set { alphaOverLifetime = value ?? AnimationCurve.Linear(0f, 1f, 1f, 1f); m_CurvesDirty = true; }
        }
        public Gradient ColourOverLifetime
        {
            get => colourOverLifetime;
            set { colourOverLifetime = value ?? CreateWhiteGradient(); m_CurvesDirty = true; }
        }
        public bool EnableCollisions
        {
            get => enableCollisions;
            set
            {
                enableCollisions = value;
            }
        }
        public LayerMask CollisionMask
        {
            get => collisionMask;
            set
            {
                collisionMask = value;
            }
        }
        internal int CollisionMaskValue => collisionMask.value;
        /// <summary>
        /// A body whose own shapes this spawner's particles never register a collision against
        /// (e.g. the ship a flame's exhaust is attached to). Default (invalid) excludes nothing.
        /// </summary>
        public PhysicsBody IgnoredBody { get; set; }

        /// <summary>
        /// World size of one art pixel. When above zero, particle sizes round to whole pixels as they shrink, so pixel-art
        /// effects stay on the same pixel scale as the sprites around them. Zero (default) leaves sizes smooth.
        /// </summary>
        public float SizeSnap { get; set; }

        /// <summary>Sets the 2D sorting layer and order the particles draw at, like a SpriteRenderer's.</summary>
        public void SetSorting(int layerID, int order)
        {
            sortingLayerID = layerID;
            sortingOrder = order;
        }

        public float ParticleRadius { get => particleRadius; set => particleRadius = Mathf.Max(0.001f, value); }
        public float Bounciness { get => bounciness; set => bounciness = Mathf.Max(0f, value); }
        public float CollisionSkin { get => collisionSkin; set => collisionSkin = Mathf.Max(0f, value); }
        public float CollisionWorldRefreshInterval
        {
            get => collisionWorldRefreshInterval;
            set => collisionWorldRefreshInterval = Mathf.Max(0.05f, value);
        }

        private void Awake()
        {
            m_DefaultColourOverLifetime = colourOverLifetime;
            AllocateParticleArrays(k_DefaultCapacity);
            AllocateCurveArrays();
            m_RenderData = new NativeArray<ParticleRenderData>(k_DefaultCapacity, Allocator.Persistent);
        }

        private void OnEnable()
        {
            ParticleWorldReaders.Register(this);
            if (m_RestoreDefaultColourOverLifetimeOnEnable)
            {
                colourOverLifetime = m_DefaultColourOverLifetime ?? CreateWhiteGradient();
                m_CurvesDirty = true;
                m_RestoreDefaultColourOverLifetimeOnEnable = false;
            }

            if (m_RuntimeParticleMaterial != null)
                m_RuntimeParticleMaterial.SetColor("_ParticleStartColour", Color.white);

            if (playOnEnable)
                Play();
        }

        private void Update()
        {
            if (!m_IsPlaying)
                return;

            if (particlePrefab == null)
                return;

            var deltaTime = Time.deltaTime;
            m_PlaybackTime += deltaTime;

            if (!m_EmittedInitialBurst)
            {
                m_EmittedInitialBurst = true;
                if (burstCount > 0)
                    Emit(burstCount, transform.position, spawnShape, spawnRadius, spawnBoxSize, spawnFromEdge,
                        directionShape, directionAngle, coneAngle, default, speed, lifetime, size, rotation,
                        angularVelocity, startColour);
            }

            var mayEmit = loop || duration <= 0f || m_PlaybackTime <= duration;
            if (mayEmit && emissionRate > 0f)
            {
                m_EmissionAccumulator += emissionRate * deltaTime;
                var count = Mathf.FloorToInt(m_EmissionAccumulator);
                if (count > 0)
                {
                    m_EmissionAccumulator -= count;
                    Emit(count, transform.position, spawnShape, spawnRadius, spawnBoxSize, spawnFromEdge,
                        directionShape, directionAngle, coneAngle, default, speed, lifetime, size, rotation,
                        angularVelocity, startColour);
                }
            }

            if (!loop && duration > 0f && m_PlaybackTime >= duration)
                m_IsPlaying = false;
        }

        private void LateUpdate()
        {
            CompleteSimulation();

            if (m_ParticleCount > 0)
            {
                RenderParticles();
                ScheduleSimulation(Time.deltaTime);
            }

            if (!m_KeepAlive &&
                !m_IsPlaying &&
                m_ParticleCount == 0 &&
                m_SpawnerPool != null)
                Return();
        }

        public void Play()
        {
            if (m_ParticleCount == 0)
                SetRenderStartColour(startColour);

            m_IsPlaying = true;
            m_EmittedInitialBurst = false;
            m_PlaybackTime = 0f;
            m_EmissionAccumulator = 0f;
        }

        /// <summary>
        /// Starts this spawner's configured burst/rate emission after it has been positioned.
        /// This is the intended entry point after taking a spawner from PrefabPoolManager.
        /// </summary>
        public void Spawn()
        {
            Play();
        }

        public void Stop(bool clearParticles = false)
        {
            m_IsPlaying = false;
            if (clearParticles)
                ClearParticles();
        }

        public void Spawn(SpawnParams spawnParams)
        {
            Spawn(spawnParams, startColour);
        }

        /// <summary>Emits particles using an explicit per-particle start colour for this call.</summary>
        public void Spawn(SpawnParams spawnParams, Color particleStartColour)
        {
            if (particlePrefab == null)
                throw new InvalidOperationException("No particle prefab is assigned.");

            var count = Mathf.Max(0, spawnParams.Count);
            if (m_ParticleCount == 0)
                SetRenderStartColour(particleStartColour);

            var spawnSize = spawnParams.MinMaxSize == Vector2.zero ? Vector2.one : spawnParams.MinMaxSize;
            Emit(count, spawnParams.CenterPos, spawnParams.Shape, Mathf.Max(0f, spawnParams.Radius),
                spawnParams.BoxSize, spawnParams.FromEdge, spawnParams.Direction, spawnParams.DirectionAngle,
                spawnParams.ConeAngle, spawnParams.MinMaxDirection, spawnParams.MinMaxSpeed,
                spawnParams.MinMaxLifetime, spawnSize, spawnParams.MinMaxRotation, spawnParams.MinMaxAngularVelocity,
                particleStartColour);
        }

        public void Emit(int count)
        {
            Emit(count, startColour);
        }

        /// <summary>Emits a configured burst with an explicit per-particle start colour.</summary>
        public void Emit(int count, Color particleStartColour)
        {
            if (particlePrefab == null)
                throw new InvalidOperationException("No particle prefab is assigned.");

            if (m_ParticleCount == 0)
                SetRenderStartColour(particleStartColour);

            Emit(Mathf.Max(0, count), transform.position, spawnShape, spawnRadius, spawnBoxSize, spawnFromEdge,
                directionShape, directionAngle, coneAngle, default, speed, lifetime, size, rotation, angularVelocity,
                particleStartColour);
        }

        /// <summary>
        /// Emits multiple point bursts in one pool acquisition and one simulation completion.
        /// Each burst retains an independent world-space direction and start colour.
        /// </summary>
        public void SpawnPointBursts(IReadOnlyList<PointBurst> bursts)
        {
            if (bursts == null || bursts.Count == 0)
                return;
            if (particlePrefab == null)
                throw new InvalidOperationException("No particle prefab is assigned.");

            var totalCount = 0;
            for (var i = 0; i < bursts.Count; i++)
                totalCount += Mathf.Max(0, bursts[i].Count);
            if (totalCount == 0)
                return;

            if (m_ParticleCount == 0)
                SetRenderStartColour(bursts[0].StartColour);

            CompleteSimulation();
            EnsureParticleCapacity(m_ParticleCount + totalCount);
            var emitterRotation = transform.eulerAngles.z;
            for (var i = 0; i < bursts.Count; i++)
            {
                var burst = bursts[i];
                Emit(Mathf.Max(0, burst.Count), burst.Position, SpawnShape.Point, 0f, Vector2.zero, false,
                    directionShape, burst.WorldDirectionAngle + directionAngle - emitterRotation, coneAngle, default, speed, lifetime,
                    size, rotation, angularVelocity, burst.StartColour, completeSimulation: false);
            }
        }

        /// <summary>
        /// Emits particles with fully explicit per-particle motion, size, lifetime and colour, and
        /// no randomization of its own. Intended for a caller (e.g. <c>Engine</c>) that shapes every
        /// particle itself, typically in a Burst job, for continuous attached emission such as an
        /// engine flame that must track a moving/rotating parent without per-frame allocations.
        /// </summary>
        public void Emit(ReadOnlySpan<ParticleEmission> particles)
        {
            if (particles.Length == 0)
                return;
            if (particlePrefab == null)
                throw new InvalidOperationException("No particle prefab is assigned.");

            if (m_ParticleCount == 0)
                SetRenderStartColour(particles[0].StartColour);

            CompleteSimulation();
            EnsureParticleCapacity(m_ParticleCount + particles.Length);
            EnsureRuntimeMaterial();

            if (m_RenderSprite == null)
                EnsureRenderResources(particlePrefab);

            var depth = transform.position.z;
            var initialColour = colourOverLifetime.Evaluate(0f) * (alphaOverLifetime?.Evaluate(0f) ?? 1f);
            for (var i = 0; i < particles.Length; i++)
            {
                var particle = particles[i];
                var speed = particle.Velocity.magnitude;
                var direction = speed > 0.000001f ? particle.Velocity / speed : Vector2.zero;
                var position = new Vector3(particle.Position.x, particle.Position.y, depth);
                var index = m_ParticleCount;
                m_States[index] = new ParticleState
                {
                    Position = position,
                    Size = particle.Size,
                    Direction = direction,
                    StartSpeed = speed,
                    InheritedVelocity = particle.InheritedVelocity,
                    Age = 0f,
                    Lifetime = Mathf.Max(0.001f, particle.Lifetime),
                    StartSize = particle.Size,
                    StartRotation = 0f,
                    AngularVelocity = 0f,
                    Alive = 1
                };
                m_RenderData[index] = new ParticleRenderData
                {
                    objectToWorld = Matrix4x4.TRS(position, Quaternion.identity,
                        new Vector3(particle.Size, particle.Size, 1f)),
                    spriteColor = particle.StartColour * initialColour,
                    StartColour = particle.StartColour
                };

                m_ParticleCount++;
            }
        }

        private void SetRenderStartColour(Color particleStartColour)
        {
            EnsureRuntimeMaterial();
            m_RuntimeParticleMaterial.SetColor("_ParticleStartColour", particleStartColour);
        }

        /// <summary>
        /// Uses a neutral white RGB multiplier for this pooled use, preserving a supplied
        /// particle start colour while retaining the configured alpha-over-lifetime curve.
        /// The prefab's normal colour gradient is restored when the spawner is reused.
        /// </summary>
        public void UseUnmodulatedStartColour()
        {
            colourOverLifetime = CreateWhiteGradient();
            m_CurvesDirty = true;
            m_RestoreDefaultColourOverLifetimeOnEnable = true;
        }

        /// <summary>Restores the prefab's authored colour-over-lifetime gradient.</summary>
        public void UseAuthoredColourOverLifetime()
        {
            colourOverLifetime = m_DefaultColourOverLifetime ?? CreateWhiteGradient();
            m_CurvesDirty = true;
            m_RestoreDefaultColourOverLifetimeOnEnable = false;
        }

        public void SetPool(IObjectPool<GameObject> pool)
        {
            m_SpawnerPool = pool ?? throw new ArgumentNullException(nameof(pool));
        }

        /// <summary>
        /// Prevents a pooled spawner from returning automatically after its particles finish.
        /// Use this for a long-lived shared emitter and release it explicitly when no longer needed.
        /// </summary>
        public void SetKeepAlive(bool keepAlive)
        {
            m_KeepAlive = keepAlive;
        }

        public void Return()
        {
            if (m_SpawnerPool == null)
                throw new InvalidOperationException("The spawner was not created by an object pool.");

            Stop(true);
            m_SpawnerPool.Release(gameObject);
        }

        public void ConfigureCollisions(bool enabled, LayerMask layerMask, float radius = 0.05f, float restitution = 0.75f)
        {
            enableCollisions = enabled;
            collisionMask = layerMask;
            particleRadius = Mathf.Max(0.001f, radius);
            bounciness = Mathf.Max(0f, restitution);
        }

        public void ConfigureVisuals(AnimationCurve speedCurve, AnimationCurve sizeCurve, AnimationCurve alphaCurve, Gradient colourGradient)
        {
            speedOverLifetime = speedCurve ?? AnimationCurve.Linear(0f, 1f, 1f, 1f);
            sizeOverLifetime = sizeCurve ?? AnimationCurve.Linear(0f, 1f, 1f, 1f);
            alphaOverLifetime = alphaCurve ?? AnimationCurve.Linear(0f, 1f, 1f, 1f);
            colourOverLifetime = colourGradient ?? CreateWhiteGradient();
            m_CurvesDirty = true;
        }

        private void Emit(int count, Vector3 center, SpawnShape areaShape, float radius, Vector2 boxSize, bool fromEdge,
            DirectionShape emissionDirection, float heading, float spread, Vector2 circleAngleRange, Vector2 speedRange,
            Vector2 lifetimeRange, Vector2 sizeRange, Vector2 rotationRange, Vector2 angularVelocityRange,
            Color particleStartColour, bool completeSimulation = true)
        {
            if (count <= 0)
                return;

            if (completeSimulation)
                CompleteSimulation();
            EnsureParticleCapacity(m_ParticleCount + count);
            EnsureRuntimeMaterial();

            if (m_RenderSprite == null)
                EnsureRenderResources(particlePrefab);

            var initialColour = particleStartColour * colourOverLifetime.Evaluate(0f) *
                (alphaOverLifetime?.Evaluate(0f) ?? 1f);
            for (var i = 0; i < count; i++)
            {
                var randomOffset = RandomSpawnOffset(areaShape, radius, boxSize, fromEdge);
                // Keep particles on the emitter's depth plane. Lifetime is sent separately
                // as instanced shader data; moving world Z would push particles away from
                // a perspective 2D camera.
                var position = new Vector3(
                    center.x + randomOffset.x,
                    center.y + randomOffset.y,
                    center.z);

                var angle = RandomDirectionAngle(emissionDirection, heading, spread, circleAngleRange);
                var radians = angle * Mathf.Deg2Rad;
                var index = m_ParticleCount;
                var startSize = Mathf.Max(0f, RandomRange(sizeRange));
                m_States[index] = new ParticleState
                {
                    Position = position,
                    Size = startSize,
                    Direction = new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)),
                    StartSpeed = Mathf.Max(0f, RandomRange(speedRange)),
                    Age = 0f,
                    Lifetime = Mathf.Max(0.001f, RandomRange(lifetimeRange)),
                    StartSize = startSize,
                    StartRotation = RandomRange(rotationRange),
                    AngularVelocity = RandomRange(angularVelocityRange),
                    Alive = 1
                };
                m_RenderData[index] = new ParticleRenderData
                {
                    objectToWorld = Matrix4x4.TRS(position,
                        Quaternion.Euler(0f, 0f, m_States[index].StartRotation),
                        new Vector3(startSize, startSize, 1f)),
                    spriteColor = initialColour,
                    StartColour = particleStartColour
                };

                m_ParticleCount++;
            }
        }

        private void ScheduleSimulation(float deltaTime)
        {
            if (m_JobScheduled || m_ParticleCount == 0)
                return;

            BakeCurvesIfRequired();
            var job = new ParticleTransformJob
            {
                DeltaTime = Mathf.Max(0f, deltaTime),
                States = m_States,
                SpeedSamples = m_SpeedSamples,
                SizeSamples = m_SizeSamples,
                ColourSamples = m_ColourSamples,
                RenderData = m_RenderData,
                EnableCollisions = enableCollisions,
                World = PhysicsStepper2D.World,
                CollisionFilter = new PhysicsQuery.QueryFilter(
                    PhysicsMask.All,
                    new PhysicsMask(collisionMask),
                    PhysicsWorld.IgnoreFilter.IgnoreTriggerShapes),
                IgnoredBody = IgnoredBody,
                ParticleRadius = particleRadius,
                Bounciness = bounciness,
                CollisionSkin = collisionSkin,
                SizeSnap = SizeSnap
            };
            m_SimulationHandle = job.Schedule(m_ParticleCount, 64);
            // Kick workers now so the step overlaps rendering instead of running inside the next Complete().
            Unity.Jobs.JobHandle.ScheduleBatchedJobs();
            m_JobScheduled = true;
        }

        private void CompleteSimulation()
        {
            if (!m_JobScheduled)
                return;

            m_SimulationHandle.Complete();
            m_JobScheduled = false;

            for (var i = m_ParticleCount - 1; i >= 0; i--)
            {
                var state = m_States[i];
                if (state.Alive == 0)
                {
                    RemoveParticleAtSwapBack(i);
                    continue;
                }

            }
        }

        internal void CompleteSimulationBeforePhysicsStep()
        {
            if (enableCollisions)
                CompleteSimulation();
        }

        private void RemoveParticleAtSwapBack(int index)
        {
            var last = m_ParticleCount - 1;
            if (index != last)
            {
                m_States[index] = m_States[last];
                m_RenderData[index] = m_RenderData[last];
            }

            m_ParticleCount = last;
        }

        private void ClearParticles()
        {
            CompleteSimulation();
            m_ParticleCount = 0;
        }

        /// <summary>Completes the simulation and copies the position and size of every active particle.</summary>
        public void GetActiveParticles(List<ParticleSnapshot> results)
        {
            if (results == null)
                throw new ArgumentNullException(nameof(results));

            CompleteSimulation();
            results.Clear();
            for (var i = 0; i < m_ParticleCount; i++)
                results.Add(new ParticleSnapshot(m_States[i].Position, m_States[i].Size));
        }

        private void EnsureParticleCapacity(int required)
        {
            if (required <= m_States.Length)
                return;

            var newCapacity = Mathf.NextPowerOfTwo(required);
            Resize(ref m_States, newCapacity);
            Resize(ref m_RenderData, newCapacity);
        }

        private void AllocateParticleArrays(int capacity)
        {
            m_States = new NativeArray<ParticleState>(capacity, Allocator.Persistent);
        }

        private void AllocateCurveArrays()
        {
            m_SpeedSamples = new NativeArray<float>(k_CurveSamples, Allocator.Persistent);
            m_SizeSamples = new NativeArray<float>(k_CurveSamples, Allocator.Persistent);
            m_ColourSamples = new NativeArray<Color>(k_CurveSamples, Allocator.Persistent);
        }

        private void EnsureRenderResources(SpriteRenderer sourceRenderer)
        {
            var sprite = sourceRenderer.sprite;
            if (sprite == null)
                throw new InvalidOperationException("The simulated particle prefab must have a Sprite assigned.");

            m_RuntimeParticleMaterial.enableInstancing = true;
            m_RuntimeParticleMaterial.SetTexture("_MainTex", sprite.texture);
            m_RenderSprite = sprite;
        }

        private void RenderParticles()
        {
            if (m_RenderSprite == null || m_RuntimeParticleMaterial == null || m_ParticleCount == 0)
                return;

            var renderParams = new RenderParams(m_RuntimeParticleMaterial)
            {
                layer = gameObject.layer,
                sortingLayerID = sortingLayerID,
                sortingOrder = sortingOrder,
                renderingLayerMask = 1,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(Vector3.zero, new Vector3(100000f, 100000f, 100f))
            };
            var spriteParams = new SpriteParams(m_RenderSprite, Color.white, SpriteMaskInteraction.None);
            var activeRenderData = m_RenderData.GetSubArray(0, m_ParticleCount);
            Graphics.RenderSpriteInstanced(renderParams, spriteParams, 0, activeRenderData);
        }

        private void BakeCurvesIfRequired()
        {
            if (!m_CurvesDirty)
                return;

            colourOverLifetime ??= CreateWhiteGradient();
            EnsureRuntimeMaterial();
            // HDR-capable: colourOverLifetime keys may exceed 1 (e.g. a white-hot flame core) for
            // Bloom to pick up. Color, not Color32, keeps that range intact into the RGBAHalf LUT.
            var colourPixels = new Color[k_CurveSamples];
            for (var i = 0; i < k_CurveSamples; i++)
            {
                var time = (float)i / (k_CurveSamples - 1);
                m_SpeedSamples[i] = speedOverLifetime?.Evaluate(time) ?? 1f;
                m_SizeSamples[i] = sizeOverLifetime?.Evaluate(time) ?? 1f;
                var colour = colourOverLifetime.Evaluate(time);
                colour.a *= alphaOverLifetime?.Evaluate(time) ?? 1f;
                colourPixels[i] = colour;
                m_ColourSamples[i] = colour;
            }
            m_ColourOverLifetimeTexture.SetPixels(colourPixels);
            m_ColourOverLifetimeTexture.Apply(false, false);
            m_CurvesDirty = false;
        }

        private void EnsureRuntimeMaterial()
        {
            if (m_RuntimeParticleMaterial != null && m_ColourOverLifetimeTexture != null)
                return;

            var shader = particleMaterial != null
                ? particleMaterial.shader
                : Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null)
                throw new InvalidOperationException("The URP Sprite-Unlit-Default shader could not be found.");

            m_RuntimeParticleMaterial = particleMaterial != null
                ? new Material(particleMaterial)
                : new Material(shader);
            m_RuntimeParticleMaterial.name = $"{(particleMaterial != null ? particleMaterial.name : shader.name)} ({name} Runtime)";
            m_RuntimeParticleMaterial.hideFlags = HideFlags.HideAndDontSave;
            m_RuntimeParticleMaterial.enableInstancing = true;
            m_ColourOverLifetimeTexture = new Texture2D(k_CurveSamples, 1, TextureFormat.RGBAHalf, false, true)
            {
                name = $"{name} Colour Over Lifetime",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            m_RuntimeParticleMaterial.SetTexture("_ColourOverLifetime", m_ColourOverLifetimeTexture);
        }

        private void RecreateRuntimeMaterial()
        {
            if (m_RuntimeParticleMaterial != null)
                Destroy(m_RuntimeParticleMaterial);
            if (m_ColourOverLifetimeTexture != null)
                Destroy(m_ColourOverLifetimeTexture);
            m_RuntimeParticleMaterial = null;
            m_ColourOverLifetimeTexture = null;
            m_CurvesDirty = true;
        }

        private static void Resize<T>(ref NativeArray<T> array, int capacity) where T : struct
        {
            var replacement = new NativeArray<T>(capacity, Allocator.Persistent);
            NativeArray<T>.Copy(array, replacement, array.Length);
            array.Dispose();
            array = replacement;
        }

        private static float RandomRange(Vector2 range)
        {
            var min = Mathf.Min(range.x, range.y);
            var max = Mathf.Max(range.x, range.y);
            return UnityEngine.Random.Range(min, max);
        }

        private static Vector2 ClampRange(Vector2 range, float minimum)
        {
            return new Vector2(Mathf.Max(minimum, range.x), Mathf.Max(minimum, range.y));
        }

        private Vector2 RandomSpawnOffset(SpawnShape areaShape, float radius, Vector2 boxSize, bool fromEdge)
        {
            switch (areaShape)
            {
                case SpawnShape.Circle:
                {
                    var angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                    var distance = fromEdge ? radius : Mathf.Sqrt(UnityEngine.Random.value) * radius;
                    return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
                }
                case SpawnShape.Box:
                {
                    var half = new Vector2(Mathf.Abs(boxSize.x), Mathf.Abs(boxSize.y)) * 0.5f;
                    if (!fromEdge)
                        return new Vector2(UnityEngine.Random.Range(-half.x, half.x), UnityEngine.Random.Range(-half.y, half.y));

                    var horizontalWeight = half.x / Mathf.Max(Mathf.Epsilon, half.x + half.y);
                    if (UnityEngine.Random.value < horizontalWeight)
                    {
                        var y = UnityEngine.Random.value < 0.5f ? -half.y : half.y;
                        return new Vector2(UnityEngine.Random.Range(-half.x, half.x), y);
                    }

                    var x = UnityEngine.Random.value < 0.5f ? -half.x : half.x;
                    return new Vector2(x, UnityEngine.Random.Range(-half.y, half.y));
                }
                default:
                    return Vector2.zero;
            }
        }

        private float RandomDirectionAngle(DirectionShape emissionDirection, float heading, float spread, Vector2 circleAngleRange)
        {
            var worldHeading = transform.eulerAngles.z + heading;
            switch (emissionDirection)
            {
                case DirectionShape.Line:
                    return worldHeading;
                case DirectionShape.Cone:
                    return worldHeading + UnityEngine.Random.Range(-Mathf.Abs(spread) * 0.5f, Mathf.Abs(spread) * 0.5f);
                default:
                    return circleAngleRange == Vector2.zero
                        ? UnityEngine.Random.Range(0f, 360f)
                        : RandomRange(circleAngleRange) + transform.eulerAngles.z;
            }
        }

        private static Gradient CreateWhiteGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return gradient;
        }

        private void OnValidate()
        {
            speed.x = Mathf.Max(0f, speed.x);
            speed.y = Mathf.Max(0f, speed.y);
            lifetime.x = Mathf.Max(0.001f, lifetime.x);
            lifetime.y = Mathf.Max(0.001f, lifetime.y);
            size.x = Mathf.Max(0f, size.x);
            size.y = Mathf.Max(0f, size.y);
            m_CurvesDirty = true;
        }

        private void OnDisable()
        {
            ParticleWorldReaders.Unregister(this);
            if (m_States.IsCreated)
                ClearParticles();
        }

        private void OnDestroy()
        {
            ParticleWorldReaders.Unregister(this);
            CompleteSimulation();
            DisposeIfCreated(ref m_States);
            DisposeIfCreated(ref m_SpeedSamples);
            DisposeIfCreated(ref m_SizeSamples);
            DisposeIfCreated(ref m_ColourSamples);
            DisposeIfCreated(ref m_RenderData);
            if (m_RuntimeParticleMaterial != null)
                Destroy(m_RuntimeParticleMaterial);
            if (m_ColourOverLifetimeTexture != null)
                Destroy(m_ColourOverLifetimeTexture);
        }

        private static void DisposeIfCreated<T>(ref NativeArray<T> array) where T : struct
        {
            if (array.IsCreated)
                array.Dispose();
        }

        /// <summary>The position and size of one particle, copied by <see cref="GetActiveParticles"/>.</summary>
        public readonly struct ParticleSnapshot
        {
            public readonly Vector3 Position;
            public readonly float Size;

            public ParticleSnapshot(Vector3 position, float size)
            {
                Position = position;
                Size = size;
            }
        }

        private struct ParticleState
        {
            public Vector3 Position;
            public float Size;
            public Vector2 Direction;
            public float StartSpeed;
            // Added on top of Direction * StartSpeed, but not scaled by SpeedOverLifetime. Used to
            // carry a moving emitter's velocity (e.g. a flying ship) without it decaying with age.
            public Vector2 InheritedVelocity;
            public float Age;
            public float Lifetime;
            public float StartSize;
            public float StartRotation;
            public float AngularVelocity;
            public byte Alive;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct ParticleRenderData
        {
            // RenderSpriteInstanced reads spriteColor for each sprite. The start colour is retained
            // here for the simulation job; Unity ignores other custom instance-data fields.
            public Matrix4x4 objectToWorld;
            public Color spriteColor;
            public Color StartColour;
        }

        [BurstCompile(OptimizeFor = OptimizeFor.Performance, FloatMode = FloatMode.Fast, FloatPrecision = FloatPrecision.Low)]
        private struct ParticleTransformJob : IJobParallelFor
        {
            public float DeltaTime;
            public NativeArray<ParticleState> States;
            [ReadOnly] public NativeArray<float> SpeedSamples;
            [ReadOnly] public NativeArray<float> SizeSamples;
            [ReadOnly] public NativeArray<Color> ColourSamples;
            public NativeArray<ParticleRenderData> RenderData;
            [ReadOnly] public PhysicsWorld World;
            public PhysicsQuery.QueryFilter CollisionFilter;
            public PhysicsBody IgnoredBody;
            public bool EnableCollisions;
            public float ParticleRadius;
            public float Bounciness;
            public float CollisionSkin;
            public float SizeSnap;

            public void Execute(int index)
            {
                var state = States[index];
                var position = state.Position;
                var previous = new Vector2(position.x, position.y);

                state.Age += DeltaTime;
                var normalizedAge = state.Lifetime > 0f ? state.Age / state.Lifetime : 1f;
                if (normalizedAge >= 1f)
                {
                    state.Alive = 0;
                    States[index] = state;
                    return;
                }

                if (normalizedAge < 0f)
                    normalizedAge = 0f;

                var speedMultiplier = Sample(SpeedSamples, normalizedAge);
                var currentSpeed = state.StartSpeed * speedMultiplier;
                // InheritedVelocity (e.g. a moving ship) is added on top, not scaled by the speed
                // curve, so a decelerating/fading particle still keeps travelling with its emitter.
                position.x += state.Direction.x * currentSpeed * DeltaTime + state.InheritedVelocity.x * DeltaTime;
                position.y += state.Direction.y * currentSpeed * DeltaTime + state.InheritedVelocity.y * DeltaTime;
                var currentSize = state.StartSize * Sample(SizeSamples, normalizedAge);
                if (SizeSnap > 0f)
                    currentSize = Mathf.Max(SizeSnap, Mathf.Round(currentSize / SizeSnap) * SizeSnap);

                if (EnableCollisions)
                {
                    var resolved = new Vector2(position.x, position.y);
                    ResolveCollision(previous, ref resolved, ParticleRadius * currentSize, ref state);
                    position.x = resolved.x;
                    position.y = resolved.y;
                }

                var rotation = Quaternion.Euler(0f, 0f, state.StartRotation + state.AngularVelocity * state.Age);
                state.Position = position;
                state.Size = currentSize;
                var renderData = RenderData[index];
                renderData.objectToWorld = Matrix4x4.TRS(position, rotation,
                    new Vector3(currentSize, currentSize, 1f));
                var colour = SampleColour(ColourSamples, normalizedAge);
                var startColour = renderData.StartColour;
                renderData.spriteColor = new Color(
                    startColour.r * colour.r, startColour.g * colour.g,
                    startColour.b * colour.b, startColour.a * colour.a);
                RenderData[index] = renderData;
                States[index] = state;
            }

            private void ResolveCollision(Vector2 previous, ref Vector2 current, float radius, ref ParticleState state)
            {
                var displacement = current - previous;
                var distance = displacement.magnitude;
                if (distance <= 0.000001f)
                    return;

                if (!TryCast(previous, displacement, radius, out var earliest, out var hitNormal))
                    return;

                state.Direction = Vector2.Reflect(state.Direction, hitNormal).normalized;
                state.StartSpeed *= Bounciness;
                state.InheritedVelocity = Vector2.Reflect(state.InheritedVelocity, hitNormal) * Bounciness;
                var impact = previous + displacement * earliest;
                var remainingDistance = distance * (1f - earliest) * Bounciness;
                current = impact + hitNormal * CollisionSkin + state.Direction * remainingDistance;
            }

            private bool TryCast(Vector2 start, Vector2 displacement, float radius, out float fraction, out Vector2 normal)
            {
                // IgnoredBody (e.g. the ship a flame is attached to) needs every hit along the
                // cast, sorted nearest-first, so the closest one that isn't the ignored body can be
                // picked. With no ignored body the cheaper Closest mode is used, unchanged.
                var mode = IgnoredBody.isValid ? PhysicsQuery.WorldCastMode.AllSorted : PhysicsQuery.WorldCastMode.Closest;
                var hits = radius > 0f
                    ? World.CastGeometry(new CircleGeometry { center = start, radius = radius }, displacement,
                        CollisionFilter, mode, Allocator.Temp)
                    : World.CastRay(new PhysicsQuery.CastRayInput { origin = start, translation = displacement },
                        CollisionFilter, mode, Allocator.Temp);

                var hit = default(PhysicsQuery.WorldCastResult);
                if (IgnoredBody.isValid)
                {
                    for (var i = 0; i < hits.Length; i++)
                    {
                        if (hits[i].shape.body == IgnoredBody)
                            continue;
                        hit = hits[i];
                        break;
                    }
                }
                else if (hits.Length > 0)
                {
                    hit = hits[0];
                }

                if (hits.IsCreated)
                    hits.Dispose();

                fraction = hit.fraction;
                normal = hit.normal.sqrMagnitude > 0.000001f ? hit.normal : -displacement.normalized;
                return hit.isValid;
            }

            private static float Sample(NativeArray<float> samples, float time)
            {
                var scaled = Clamp01(time) * (samples.Length - 1);
                var lower = (int)scaled;
                var upper = lower + 1;
                if (upper >= samples.Length)
                    upper = samples.Length - 1;
                return samples[lower] + (samples[upper] - samples[lower]) * (scaled - lower);
            }

            private static Color SampleColour(NativeArray<Color> samples, float time)
            {
                var scaled = Clamp01(time) * (samples.Length - 1);
                var lower = (int)scaled;
                var upper = lower + 1;
                if (upper >= samples.Length)
                    upper = samples.Length - 1;
                var a = samples[lower];
                var b = samples[upper];
                var t = scaled - lower;
                return new Color(
                    a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t,
                    a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t);
            }

            private static float Clamp01(float value)
            {
                if (value < 0f)
                    return 0f;
                return value > 1f ? 1f : value;
            }
        }
    }
}
