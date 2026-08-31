using System;
using System.Collections.Generic;
using CQC.Game.ExecutionOrder;
using CQC.Game.Utils.ObjectPools;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Jobs;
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

        [Header("Particle Pool")]
        [SerializeField] private AssetReferenceGameObject particlePrefab;
        [SerializeField] private Material particleMaterial;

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
        [SerializeField] private Gradient colourOverLifetime = new();

        [Header("2D Collisions")]
        [SerializeField] private bool enableCollisions;
        [SerializeField] private LayerMask collisionMask = ~0;
        [SerializeField, Min(0.001f)] private float particleRadius = 0.05f;
        [SerializeField, Range(0f, 1.5f)] private float bounciness = 0.75f;
        [SerializeField, Min(0f)] private float collisionSkin = 0.001f;
        [SerializeField, Min(0.05f)] private float collisionWorldRefreshInterval = 0.5f;

        private readonly List<SimulatedParticle> m_Particles = new(k_DefaultCapacity);
        private readonly List<Collider2D> m_CollisionColliders = new(32);
        private readonly List<uint> m_CollisionShapeHashes = new(32);
        private readonly List<Matrix4x4> m_CollisionMatrices = new(32);
        private TransformAccessArray m_Transforms;
        private NativeArray<ParticleState> m_States;
        private NativeArray<float> m_SpeedSamples;
        private NativeArray<float> m_SizeSamples;
        private NativeArray<CollisionShapeData> m_CollisionShapes;
        private NativeArray<Vector2> m_CollisionVertices;
        private NativeArray<ParticleRenderData> m_RenderData;
        private PhysicsShapeGroup2D m_PhysicsShapeGroup;
        private Material m_RuntimeParticleMaterial;
        private Texture2D m_ColourOverLifetimeTexture;
        private Sprite m_RenderSprite;

        private IObjectPool<GameObject> m_ParticlePool;
        private IObjectPool<GameObject> m_SpawnerPool;
        private Unity.Jobs.JobHandle m_SimulationHandle;
        private bool m_JobScheduled;
        private bool m_IsPlaying;
        private bool m_EmittedInitialBurst;
        private bool m_CurvesDirty = true;
        private float m_PlaybackTime;
        private float m_EmissionAccumulator;
        private float m_NextCollisionWorldRefresh;
        private int m_CollisionShapeCount;
        private bool m_CollisionWorldDirty = true;
        private bool m_CollisionSnapshotDirty = true;
        private bool m_PoolResolutionWarningLogged;
        private Gradient m_DefaultColourOverLifetime;
        private bool m_RestoreDefaultColourOverLifetimeOnEnable;

        public int ActiveParticleCount => m_Particles.Count;
        public bool IsPlaying => m_IsPlaying;
        public AssetReferenceGameObject ParticlePrefab
        {
            get => particlePrefab;
            set
            {
                particlePrefab = value;
                m_ParticlePool = null;
                m_PoolResolutionWarningLogged = false;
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
                m_CollisionWorldDirty = true;
            }
        }
        public LayerMask CollisionMask
        {
            get => collisionMask;
            set
            {
                collisionMask = value;
                m_CollisionWorldDirty = true;
            }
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
            m_Transforms = new TransformAccessArray(k_DefaultCapacity);
            AllocateParticleArrays(k_DefaultCapacity);
            AllocateCurveArrays();
            m_CollisionShapes = new NativeArray<CollisionShapeData>(32, Allocator.Persistent);
            m_CollisionVertices = new NativeArray<Vector2>(128, Allocator.Persistent);
            m_RenderData = new NativeArray<ParticleRenderData>(k_DefaultCapacity, Allocator.Persistent);
            m_PhysicsShapeGroup = new PhysicsShapeGroup2D(32, 128);
        }

        private void OnEnable()
        {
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

            if (!TryResolveParticlePool())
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

        private void FixedUpdate()
        {
            if (!enableCollisions)
                return;

            // Complete any transform job before changing the shared collision snapshot.
            // Collider geometry and transforms are then refreshed once per 2D physics tick.
            CompleteSimulation();
            UpdateCollisionWorld();
        }

        private void LateUpdate()
        {
            CompleteSimulation();

            if (m_Particles.Count > 0)
            {
                RenderParticles();
                ScheduleSimulation(Time.deltaTime);
            }

            if (!m_IsPlaying && m_Particles.Count == 0 && m_SpawnerPool != null)
                Return();
        }

        public void Play()
        {
            if (m_Particles.Count == 0)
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
            if (!TryResolveParticlePool())
                throw new InvalidOperationException("No particle pool is available. Assign a particle prefab or call SetParticlePool first.");

            var count = Mathf.Max(0, spawnParams.Count);
            if (m_Particles.Count == 0)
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
            if (!TryResolveParticlePool())
                throw new InvalidOperationException("No particle pool is available. Assign a particle prefab or call SetParticlePool first.");

            if (m_Particles.Count == 0)
                SetRenderStartColour(particleStartColour);

            Emit(Mathf.Max(0, count), transform.position, spawnShape, spawnRadius, spawnBoxSize, spawnFromEdge,
                directionShape, directionAngle, coneAngle, default, speed, lifetime, size, rotation, angularVelocity,
                particleStartColour);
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

        public void SetParticlePool(IObjectPool<GameObject> pool)
        {
            m_ParticlePool = pool ?? throw new ArgumentNullException(nameof(pool));
            m_PoolResolutionWarningLogged = false;
        }

        public void SetPool(IObjectPool<GameObject> pool)
        {
            m_SpawnerPool = pool ?? throw new ArgumentNullException(nameof(pool));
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
            m_CollisionWorldDirty = true;
        }

        /// <summary>
        /// Immediately refreshes the set of enabled, non-trigger Collider2D objects used by the Burst collision job.
        /// Collider transforms and geometry are sampled every physics tick; call this after adding/removing colliders
        /// when an immediate refresh is needed instead of waiting for the amortized world-discovery interval.
        /// </summary>
        public void RefreshCollisionWorld()
        {
            CompleteSimulation();
            DiscoverCollisionWorld();
            UpdateCollisionSnapshot();
        }

        public void ConfigureVisuals(AnimationCurve speedCurve, AnimationCurve sizeCurve, AnimationCurve alphaCurve, Gradient colourGradient)
        {
            speedOverLifetime = speedCurve ?? AnimationCurve.Linear(0f, 1f, 1f, 1f);
            sizeOverLifetime = sizeCurve ?? AnimationCurve.Linear(0f, 1f, 1f, 1f);
            alphaOverLifetime = alphaCurve ?? AnimationCurve.Linear(0f, 1f, 1f, 1f);
            colourOverLifetime = colourGradient ?? CreateWhiteGradient();
            m_CurvesDirty = true;
        }

        private bool TryResolveParticlePool()
        {
            if (m_ParticlePool != null)
                return true;

            if (particlePrefab == null || !particlePrefab.RuntimeKeyIsValid())
                return false;

            try
            {
                var manager = PrefabPoolManager.Instance;
                if (!manager.IsLoaded)
                    return false;

                m_ParticlePool = manager.GetPool(particlePrefab).Pool;
                return true;
            }
            catch (Exception exception)
            {
                if (!m_PoolResolutionWarningLogged)
                {
                    Debug.LogWarning($"Unable to resolve the particle pool: {exception.Message}", this);
                    m_PoolResolutionWarningLogged = true;
                }
                return false;
            }
        }

        private void Emit(int count, Vector3 center, SpawnShape areaShape, float radius, Vector2 boxSize, bool fromEdge,
            DirectionShape emissionDirection, float heading, float spread, Vector2 circleAngleRange, Vector2 speedRange,
            Vector2 lifetimeRange, Vector2 sizeRange, Vector2 rotationRange, Vector2 angularVelocityRange,
            Color particleStartColour)
        {
            if (count <= 0)
                return;

            CompleteSimulation();
            EnsureParticleCapacity(m_Particles.Count + count);

            for (var i = 0; i < count; i++)
            {
                var particleObject = m_ParticlePool.Get();
                if (!particleObject.TryGetComponent(out SimulatedParticle particle))
                    particle = particleObject.AddComponent<SimulatedParticle>();

                particle.SetPool(m_ParticlePool);

                if (!particleObject.TryGetComponent<SpriteRenderer>(out _))
                    particleObject.AddComponent<SpriteRenderer>();

                EnsureRuntimeMaterial();
                EnsureRenderResources(particle.Renderer);
                particle.Renderer.sharedMaterial = m_RuntimeParticleMaterial;
                particle.Renderer.color = Color.white;
                // Individual SpriteRenderers cannot merge independently transformed draws in URP 2D.
                // Keep the component as the prefab's sprite/material authoring source, but submit all
                // live particle sprite quads through one instanced render batch instead.
                particle.Renderer.enabled = false;

                var randomOffset = RandomSpawnOffset(areaShape, radius, boxSize, fromEdge);
                // Keep particles on the emitter's depth plane. Lifetime is sent separately
                // as instanced shader data; moving world Z would push particles away from
                // a perspective 2D camera.
                particle.transform.position = new Vector3(
                    center.x + randomOffset.x,
                    center.y + randomOffset.y,
                    center.z);

                var angle = RandomDirectionAngle(emissionDirection, heading, spread, circleAngleRange);
                var radians = angle * Mathf.Deg2Rad;
                var index = m_Particles.Count;
                var startSize = Mathf.Max(0f, RandomRange(sizeRange));
                particle.transform.localScale = new Vector3(startSize, startSize, 1f);
                m_States[index] = new ParticleState
                {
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
                    objectToWorld = Matrix4x4.TRS(particle.transform.position,
                        Quaternion.Euler(0f, 0f, m_States[index].StartRotation),
                        new Vector3(startSize, startSize, 1f)),
                    _ParticleStartColour = particleStartColour,
                    _ParticleAge = 0f
                };

                m_Particles.Add(particle);
                m_Transforms.Add(particle.transform);
            }
        }

        private void ScheduleSimulation(float deltaTime)
        {
            if (m_JobScheduled || m_Particles.Count == 0)
                return;

            BakeCurvesIfRequired();
            var job = new ParticleTransformJob
            {
                DeltaTime = Mathf.Max(0f, deltaTime),
                States = m_States,
                SpeedSamples = m_SpeedSamples,
                SizeSamples = m_SizeSamples,
                RenderData = m_RenderData,
                EnableCollisions = enableCollisions && m_CollisionShapeCount > 0,
                CollisionShapes = m_CollisionShapes,
                CollisionVertices = m_CollisionVertices,
                CollisionShapeCount = m_CollisionShapeCount,
                ParticleRadius = particleRadius,
                Bounciness = bounciness,
                CollisionSkin = collisionSkin
            };
            m_SimulationHandle = job.Schedule(m_Transforms);
            m_JobScheduled = true;
            
            
        }

        private void CompleteSimulation()
        {
            if (!m_JobScheduled)
                return;

            m_SimulationHandle.Complete();
            m_JobScheduled = false;

            for (var i = m_Particles.Count - 1; i >= 0; i--)
            {
                var state = m_States[i];
                if (state.Alive == 0)
                {
                    RemoveParticleAtSwapBack(i);
                    continue;
                }

            }
        }

        private void RemoveParticleAtSwapBack(int index)
        {
            var last = m_Particles.Count - 1;
            var expired = m_Particles[index];

            if (index != last)
            {
                m_Particles[index] = m_Particles[last];
                m_States[index] = m_States[last];
                m_RenderData[index] = m_RenderData[last];
            }

            m_Particles.RemoveAt(last);
            m_Transforms.RemoveAtSwapBack(index);
            if (expired != null)
                expired.Return();
        }

        private void ClearParticles()
        {
            CompleteSimulation();
            for (var i = m_Particles.Count - 1; i >= 0; i--)
            {
                var particle = m_Particles[i];
                m_Transforms.RemoveAtSwapBack(i);
                m_Particles.RemoveAt(i);
                if (particle != null)
                    particle.Return();
            }
        }

        private void EnsureParticleCapacity(int required)
        {
            if (required <= m_States.Length)
                return;

            var newCapacity = Mathf.NextPowerOfTwo(required);
            Resize(ref m_States, newCapacity);
            Resize(ref m_RenderData, newCapacity);
            m_Transforms.capacity = Mathf.Max(m_Transforms.capacity, newCapacity);
        }

        private void AllocateParticleArrays(int capacity)
        {
            m_States = new NativeArray<ParticleState>(capacity, Allocator.Persistent);
        }

        private void UpdateCollisionWorld()
        {
            if (m_CollisionWorldDirty || Time.unscaledTime >= m_NextCollisionWorldRefresh)
                DiscoverCollisionWorld();

            UpdateCollisionSnapshot();
        }

        private void DiscoverCollisionWorld()
        {
            m_CollisionColliders.Clear();
            m_CollisionShapeHashes.Clear();
            m_CollisionMatrices.Clear();
            var colliders = FindObjectsByType<Collider2D>();
            for (var i = 0; i < colliders.Length; i++)
            {
                var collider = colliders[i];
                if (!collider.enabled || collider.isTrigger ||
                    collider.shapeCount == 0 ||
                    (collider.compositeOperation != Collider2D.CompositeOperation.None &&
                     collider is not CompositeCollider2D) ||
                    (collisionMask.value & (1 << collider.gameObject.layer)) == 0)
                    continue;

                m_CollisionColliders.Add(collider);
                m_CollisionShapeHashes.Add(uint.MaxValue);
                m_CollisionMatrices.Add(default);
            }

            m_NextCollisionWorldRefresh = Time.unscaledTime + collisionWorldRefreshInterval;
            m_CollisionWorldDirty = false;
            m_CollisionSnapshotDirty = true;
        }

        private void UpdateCollisionSnapshot()
        {
            if (!m_CollisionSnapshotDirty)
            {
                for (var i = 0; i < m_CollisionColliders.Count; i++)
                {
                    var collider = m_CollisionColliders[i];
                    if (!collider || !collider.enabled || !collider.gameObject.activeInHierarchy)
                    {
                        DiscoverCollisionWorld();
                        break;
                    }

                    if (collider.GetShapeHash() != m_CollisionShapeHashes[i] ||
                        collider.transform.localToWorldMatrix != m_CollisionMatrices[i])
                    {
                        m_CollisionSnapshotDirty = true;
                        break;
                    }
                }
            }

            if (!m_CollisionSnapshotDirty)
                return;

            var shapeCount = 0;
            var vertexCount = 0;
            for (var i = 0; i < m_CollisionColliders.Count; i++)
            {
                var collider = m_CollisionColliders[i];
                if (!collider || !collider.enabled || collider.shapeCount == 0 || !collider.gameObject.activeInHierarchy)
                    continue;

                m_PhysicsShapeGroup.Clear();
                collider.GetShapes(m_PhysicsShapeGroup);
                var localToWorld = m_PhysicsShapeGroup.localToWorldMatrix;
                var axisX = localToWorld.MultiplyVector(Vector3.right).magnitude;
                var axisY = localToWorld.MultiplyVector(Vector3.up).magnitude;
                var radiusScale = Mathf.Max(axisX, axisY);
                m_CollisionShapeHashes[i] = collider.GetShapeHash();
                m_CollisionMatrices[i] = collider.transform.localToWorldMatrix;

                EnsureCollisionCapacity(shapeCount + m_PhysicsShapeGroup.shapeCount,
                    vertexCount + m_PhysicsShapeGroup.vertexCount);
                for (var shapeIndex = 0; shapeIndex < m_PhysicsShapeGroup.shapeCount; shapeIndex++)
                {
                    var physicsShape = m_PhysicsShapeGroup.GetShape(shapeIndex);
                    var shape = new CollisionShapeData
                    {
                        Type = ConvertShapeType(physicsShape.shapeType),
                        VertexStart = vertexCount,
                        VertexCount = physicsShape.vertexCount,
                        Radius = physicsShape.radius * radiusScale
                    };

                    var boundsMin = new Vector2(float.MaxValue, float.MaxValue);
                    var boundsMax = new Vector2(float.MinValue, float.MinValue);
                    for (var vertexIndex = 0; vertexIndex < physicsShape.vertexCount; vertexIndex++)
                    {
                        var localVertex = m_PhysicsShapeGroup.GetShapeVertex(shapeIndex, vertexIndex);
                        var worldVertex = (Vector2)localToWorld.MultiplyPoint3x4(localVertex);
                        m_CollisionVertices[vertexCount++] = worldVertex;
                        boundsMin = Vector2.Min(boundsMin, worldVertex);
                        boundsMax = Vector2.Max(boundsMax, worldVertex);
                    }
                    var radiusExtents = Vector2.one * shape.Radius;
                    shape.BoundsMin = boundsMin - radiusExtents;
                    shape.BoundsMax = boundsMax + radiusExtents;
                    m_CollisionShapes[shapeCount++] = shape;
                }
            }

            m_CollisionShapeCount = shapeCount;
            m_CollisionSnapshotDirty = false;
        }

        private static CollisionShapeType ConvertShapeType(PhysicsShapeType2D shapeType)
        {
            return shapeType switch
            {
                PhysicsShapeType2D.Circle => CollisionShapeType.Circle,
                PhysicsShapeType2D.Capsule => CollisionShapeType.Capsule,
                PhysicsShapeType2D.Edges => CollisionShapeType.Edges,
                _ => CollisionShapeType.Polygon
            };
        }

        private void EnsureCollisionCapacity(int requiredShapes, int requiredVertices)
        {
            if (requiredShapes > m_CollisionShapes.Length)
                Resize(ref m_CollisionShapes, Mathf.NextPowerOfTwo(requiredShapes));

            if (requiredVertices > m_CollisionVertices.Length)
                Resize(ref m_CollisionVertices, Mathf.NextPowerOfTwo(requiredVertices));
        }

        private void AllocateCurveArrays()
        {
            m_SpeedSamples = new NativeArray<float>(k_CurveSamples, Allocator.Persistent);
            m_SizeSamples = new NativeArray<float>(k_CurveSamples, Allocator.Persistent);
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
            if (m_RenderSprite == null || m_RuntimeParticleMaterial == null || m_Particles.Count == 0)
                return;

            var renderParams = new RenderParams(m_RuntimeParticleMaterial)
            {
                layer = gameObject.layer,
                renderingLayerMask = 1,
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                worldBounds = new Bounds(Vector3.zero, new Vector3(100000f, 100000f, 100f))
            };
            var spriteParams = new SpriteParams(m_RenderSprite, Color.white, SpriteMaskInteraction.None);
            var activeRenderData = m_RenderData.GetSubArray(0, m_Particles.Count);
            Graphics.RenderSpriteInstanced(renderParams, spriteParams, 0, activeRenderData);
        }

        private void BakeCurvesIfRequired()
        {
            if (!m_CurvesDirty)
                return;

            colourOverLifetime ??= CreateWhiteGradient();
            EnsureRuntimeMaterial();
            var colourPixels = new Color[k_CurveSamples];
            for (var i = 0; i < k_CurveSamples; i++)
            {
                var time = (float)i / (k_CurveSamples - 1);
                m_SpeedSamples[i] = speedOverLifetime?.Evaluate(time) ?? 1f;
                m_SizeSamples[i] = sizeOverLifetime?.Evaluate(time) ?? 1f;
                var colour = colourOverLifetime.Evaluate(time);
                colour.a *= alphaOverLifetime?.Evaluate(time) ?? 1f;
                colourPixels[i] = colour;
            }
            m_ColourOverLifetimeTexture.SetPixels(colourPixels);
            m_ColourOverLifetimeTexture.Apply(false, false);
            m_CurvesDirty = false;
        }

        private void EnsureRuntimeMaterial()
        {
            if (m_RuntimeParticleMaterial != null && m_ColourOverLifetimeTexture != null)
                return;

            var source = particleMaterial;
            if (source == null)
            {
                var shader = Shader.Find("Shader Graphs/CPU Particle SRP Batcher");
                if (shader == null)
                    throw new InvalidOperationException("The CPU Particle SRP Batcher Shader Graph could not be found.");
                source = new Material(shader);
            }

            m_RuntimeParticleMaterial = new Material(source)
            {
                name = $"{source.name} ({name} Runtime)",
                hideFlags = HideFlags.HideAndDontSave
            };
            m_RuntimeParticleMaterial.enableInstancing = true;
            m_ColourOverLifetimeTexture = new Texture2D(k_CurveSamples, 1, TextureFormat.RGBA32, false, true)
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
            m_CollisionWorldDirty = true;
            m_CollisionSnapshotDirty = true;
        }

        private void OnDisable()
        {
            if (m_States.IsCreated)
                ClearParticles();
        }

        private void OnDestroy()
        {
            CompleteSimulation();
            if (m_Transforms.isCreated)
                m_Transforms.Dispose();
            DisposeIfCreated(ref m_States);
            DisposeIfCreated(ref m_SpeedSamples);
            DisposeIfCreated(ref m_SizeSamples);
            DisposeIfCreated(ref m_CollisionShapes);
            DisposeIfCreated(ref m_CollisionVertices);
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

        private struct ParticleState
        {
            public Vector2 Direction;
            public float StartSpeed;
            public float Age;
            public float Lifetime;
            public float StartSize;
            public float StartRotation;
            public float AngularVelocity;
            public byte Alive;
        }

        private enum CollisionShapeType : byte
        {
            Circle,
            Capsule,
            Edges,
            Polygon
        }

        private struct CollisionShapeData
        {
            public int VertexStart;
            public int VertexCount;
            public float Radius;
            public Vector2 BoundsMin;
            public Vector2 BoundsMax;
            public CollisionShapeType Type;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct ParticleRenderData
        {
            // Names are consumed by Graphics.RenderSpriteInstanced and the Shader Graph.
            public Matrix4x4 objectToWorld;
            public Vector4 _ParticleStartColour;
            public float _ParticleAge;
        }

        [BurstCompile(OptimizeFor = OptimizeFor.Performance, FloatMode = FloatMode.Fast, FloatPrecision = FloatPrecision.Low)]
        private struct ParticleTransformJob : IJobParallelForTransform
        {
            public float DeltaTime;
            public NativeArray<ParticleState> States;
            [ReadOnly] public NativeArray<float> SpeedSamples;
            [ReadOnly] public NativeArray<float> SizeSamples;
            public NativeArray<ParticleRenderData> RenderData;
            [ReadOnly] public NativeArray<CollisionShapeData> CollisionShapes;
            [ReadOnly] public NativeArray<Vector2> CollisionVertices;
            public int CollisionShapeCount;
            public bool EnableCollisions;
            public float ParticleRadius;
            public float Bounciness;
            public float CollisionSkin;

            public void Execute(int index, TransformAccess transform)
            {
                var state = States[index];
                var position = transform.position;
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
                position.x += state.Direction.x * currentSpeed * DeltaTime;
                position.y += state.Direction.y * currentSpeed * DeltaTime;
                var currentSize = state.StartSize * Sample(SizeSamples, normalizedAge);

                if (EnableCollisions)
                {
                    var resolved = new Vector2(position.x, position.y);
                    ResolveCollision(previous, ref resolved, ParticleRadius * currentSize, ref state);
                    position.x = resolved.x;
                    position.y = resolved.y;
                }

                transform.position = position;
                transform.rotation = Quaternion.Euler(0f, 0f, state.StartRotation + state.AngularVelocity * state.Age);

                transform.localScale = new Vector3(currentSize, currentSize, 1f);
                var renderData = RenderData[index];
                renderData.objectToWorld = Matrix4x4.TRS(position, transform.rotation,
                    new Vector3(currentSize, currentSize, 1f));
                renderData._ParticleAge = normalizedAge;
                RenderData[index] = renderData;
                States[index] = state;
            }

            private void ResolveCollision(Vector2 previous, ref Vector2 current, float radius, ref ParticleState state)
            {
                var displacement = current - previous;
                var distance = displacement.magnitude;
                if (distance <= 0.000001f)
                    return;

                var earliest = 2f;
                var hitNormal = Vector2.zero;
                var sweptMin = Vector2.Min(previous, current) - Vector2.one * radius;
                var sweptMax = Vector2.Max(previous, current) + Vector2.one * radius;
                for (var i = 0; i < CollisionShapeCount; i++)
                {
                    var shape = CollisionShapes[i];
                    if (sweptMax.x < shape.BoundsMin.x || sweptMin.x > shape.BoundsMax.x ||
                        sweptMax.y < shape.BoundsMin.y || sweptMin.y > shape.BoundsMax.y)
                        continue;

                    var hit = SweepShape(previous, displacement, radius, shape, out var hitTime, out var normal);
                    if (hit && hitTime < earliest)
                    {
                        earliest = hitTime;
                        hitNormal = normal;
                    }
                }

                if (earliest > 1f)
                    return;

                state.Direction = Vector2.Reflect(state.Direction, hitNormal).normalized;
                state.StartSpeed *= Bounciness;
                var impact = previous + displacement * earliest;
                var remainingDistance = distance * (1f - earliest) * Bounciness;
                current = impact + hitNormal * CollisionSkin + state.Direction * remainingDistance;
            }

            private bool SweepShape(Vector2 start, Vector2 displacement, float particleRadius,
                CollisionShapeData shape, out float time, out Vector2 normal)
            {
                var combinedRadius = particleRadius + shape.Radius;
                if (shape.Type == CollisionShapeType.Circle)
                    return SweepCircle(start, displacement, CollisionVertices[shape.VertexStart], combinedRadius,
                        out time, out normal);

                if (shape.Type == CollisionShapeType.Capsule)
                    return SweepSegmentCapsule(start, displacement,
                        CollisionVertices[shape.VertexStart], CollisionVertices[shape.VertexStart + 1],
                        combinedRadius, out time, out normal);

                var closed = shape.Type == CollisionShapeType.Polygon;
                if (closed && IsInsidePolygon(start, shape, out normal))
                {
                    time = 0f;
                    return true;
                }

                var earliest = 2f;
                var earliestNormal = Vector2.zero;
                var segmentCount = closed ? shape.VertexCount : shape.VertexCount - 1;
                for (var i = 0; i < segmentCount; i++)
                {
                    var next = closed ? (i + 1) % shape.VertexCount : i + 1;
                    var a = CollisionVertices[shape.VertexStart + i];
                    var b = CollisionVertices[shape.VertexStart + next];
                    if (SweepSegmentCapsule(start, displacement, a, b, combinedRadius,
                            out var candidateTime, out var candidateNormal) && candidateTime < earliest)
                    {
                        earliest = candidateTime;
                        earliestNormal = candidateNormal;
                    }
                }

                time = earliest;
                normal = earliestNormal;
                return earliest <= 1f;
            }

            private bool IsInsidePolygon(Vector2 point, CollisionShapeData shape, out Vector2 normal)
            {
                var signedArea = 0f;
                for (var i = 0; i < shape.VertexCount; i++)
                {
                    var next = (i + 1) % shape.VertexCount;
                    var a = CollisionVertices[shape.VertexStart + i];
                    var b = CollisionVertices[shape.VertexStart + next];
                    signedArea += a.x * b.y - b.x * a.y;
                }

                var inside = false;
                var nearestDistance = float.MaxValue;
                var nearestNormal = Vector2.zero;
                for (var i = 0; i < shape.VertexCount; i++)
                {
                    var next = (i + 1) % shape.VertexCount;
                    var a = CollisionVertices[shape.VertexStart + i];
                    var b = CollisionVertices[shape.VertexStart + next];
                    if ((a.y > point.y) != (b.y > point.y) &&
                        point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                        inside = !inside;

                    var closest = ClosestPointOnSegment(point, a, b);
                    var distance = (point - closest).sqrMagnitude;
                    if (distance < nearestDistance)
                    {
                        nearestDistance = distance;
                        var edge = (b - a).normalized;
                        nearestNormal = signedArea >= 0f
                            ? new Vector2(edge.y, -edge.x)
                            : new Vector2(-edge.y, edge.x);
                    }
                }

                normal = nearestNormal;
                return inside;
            }

            private static bool SweepSegmentCapsule(Vector2 start, Vector2 displacement, Vector2 a, Vector2 b,
                float radius, out float time, out Vector2 normal)
            {
                var closestAtStart = ClosestPointOnSegment(start, a, b);
                var fromSegment = start - closestAtStart;
                if (fromSegment.sqrMagnitude <= radius * radius)
                {
                    time = 0f;
                    normal = fromSegment.sqrMagnitude > 0.000001f
                        ? fromSegment.normalized
                        : -displacement.normalized;
                    return true;
                }

                var earliest = 2f;
                var earliestNormal = Vector2.zero;
                if (SweepCircle(start, displacement, a, radius, out var candidateTime, out var candidateNormal))
                {
                    earliest = candidateTime;
                    earliestNormal = candidateNormal;
                }
                if (SweepCircle(start, displacement, b, radius, out candidateTime, out candidateNormal) &&
                    candidateTime < earliest)
                {
                    earliest = candidateTime;
                    earliestNormal = candidateNormal;
                }

                var segment = b - a;
                var length = segment.magnitude;
                if (length > 0.000001f)
                {
                    var tangent = segment / length;
                    var perpendicular = new Vector2(-tangent.y, tangent.x);
                    var startNormalDistance = Vector2.Dot(start - a, perpendicular);
                    var normalVelocity = Vector2.Dot(displacement, perpendicular);
                    if (Mathf.Abs(normalVelocity) > 0.000001f)
                    {
                        for (var side = -1; side <= 1; side += 2)
                        {
                            var sideTime = (side * radius - startNormalDistance) / normalVelocity;
                            if (sideTime < 0f || sideTime > 1f || sideTime >= earliest)
                                continue;

                            var impact = start + displacement * sideTime;
                            var along = Vector2.Dot(impact - a, tangent);
                            if (along >= 0f && along <= length)
                            {
                                earliest = sideTime;
                                earliestNormal = perpendicular * side;
                            }
                        }
                    }
                }

                time = earliest;
                normal = earliestNormal;
                return earliest <= 1f;
            }

            private static bool SweepCircle(Vector2 start, Vector2 displacement, Vector2 center, float radius,
                out float time, out Vector2 normal)
            {
                var relative = start - center;
                var c = Vector2.Dot(relative, relative) - radius * radius;
                if (c <= 0f)
                {
                    time = 0f;
                    normal = relative.sqrMagnitude > 0.000001f ? relative.normalized : -displacement.normalized;
                    return true;
                }

                var a = Vector2.Dot(displacement, displacement);
                var b = Vector2.Dot(relative, displacement);
                var discriminant = b * b - a * c;
                if (discriminant < 0f || a <= 0.000001f)
                {
                    time = 0f;
                    normal = Vector2.zero;
                    return false;
                }

                time = (-b - Mathf.Sqrt(discriminant)) / a;
                if (time < 0f || time > 1f)
                {
                    normal = Vector2.zero;
                    return false;
                }

                normal = (start + displacement * time - center).normalized;
                return true;
            }

            private static Vector2 ClosestPointOnSegment(Vector2 point, Vector2 a, Vector2 b)
            {
                var segment = b - a;
                var lengthSquared = segment.sqrMagnitude;
                if (lengthSquared <= 0.000001f)
                    return a;
                return a + segment * Mathf.Clamp01(Vector2.Dot(point - a, segment) / lengthSquared);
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

            private static float Clamp01(float value)
            {
                if (value < 0f)
                    return 0f;
                return value > 1f ? 1f : value;
            }
        }
    }
}
