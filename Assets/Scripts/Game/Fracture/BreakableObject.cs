using System;
using System.Collections.Generic;
using CQC.Game.Destruction;
using CQC.Game.Loading;
using CQC.Game.Physics;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.U2D.Physics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Pool;
using UnityEngine.Rendering;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Random = UnityEngine.Random;

namespace CQC.Game.Fracture
{
    [Flags]
    public enum FragmentBehaviours
    {
        None = 0,
        Breakable = 1 << 0,
        PixelDestructible = 1 << 1,
        Despawn = 1 << 2
    }

    public sealed class FractureBreakResult
    {
        public FractureBreakResult(
            GameObject[] fragments,
            Vector3[] breakEffectPositions)
        {
            Fragments = fragments;
            BreakEffectPositions = breakEffectPositions;
        }

        public IReadOnlyList<GameObject> Fragments { get; }
        public IReadOnlyList<Vector3> BreakEffectPositions { get; }
    }

    [Serializable]
    public sealed class FractureBrokenUnityEvent :
        UnityEvent<FractureBreakResult>
    {
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    [AddComponentMenu("CQC/Destruction/Breakable Object")]
    public sealed partial class BreakableObject : MonoBehaviour, IBatchedLoadBeforePlay
    {
        private const int MinimumPieceCount = 2;
        private const int MaximumPieceCount = 32;
        private const int FragmentsPerLoadingFrame = 4;

        [SerializeField] private SpriteRenderer spriteRenderer;

        [SerializeField, Range(MinimumPieceCount, MaximumPieceCount)]
        [Tooltip("Minimum number of pieces that Break() can create.")]
        private int minimumPieceCount = 2;

        [SerializeField, Range(MinimumPieceCount, MaximumPieceCount)]
        [Tooltip("Maximum inclusive number of pieces that Break() can create.")]
        private int maximumPieceCount = 5;

        [SerializeField, Range(0f, 1f)]
        [Tooltip("Random edge-cost variation used to make cracks branch and zig-zag.")]
        private float crackJaggedness = 0.8f;

        [SerializeField, Min(1)]
        [Tooltip(
            "Size of one fracture grid cell in source texture pixels. Use the " +
            "number of texture pixels per visible pixel-art block so cracks do " +
            "not cut through an authored pixel.")]
        private int fracturePixelSize = 1;

        [SerializeField, Range(0f, 1f)]
        [Tooltip(
            "Darkens pixels beside a newly exposed fracture boundary. Zero " +
            "preserves the original color.")]
        private float exposedEdgeDarkening = 0.22f;

        [SerializeField, Range(1, 4)]
        [Tooltip("Width of the exposed fracture tint in source texture pixels.")]
        private int exposedEdgeWidthPixels = 1;

        [SerializeField]
        private FragmentBehaviours fragmentBehaviours = 0;

        [SerializeField, Min(0f)]
        [Tooltip("Seconds a fragment remains alive. Only the final three seconds fade out.")]
        private float fragmentLifetimeSeconds = 60f;

        [SerializeField]
        [Tooltip("Give every piece its own dynamic Physics Pose. Existing body settings are inherited.")]
        private bool createRigidbodies = true;

        [SerializeField]
        [Tooltip(
            "Allow fragments from the same break to collide with each other. " +
            "Enabled by default; disable only when large fragment groups create " +
            "an expensive contact island.")]
        private bool enableFragmentCollisions = true;

        [SerializeField, Min(0f)]
        [Tooltip(
            "Maximum collider contour simplification in source pixels. Higher " +
            "values reduce physics polygon complexity. Zero keeps every turn.")]
        private float colliderSimplificationPixels = 1f;

        [SerializeField, Min(0f)]
        private float separationImpulse = 0.35f;

        [SerializeField, Range(0f, 89f)]
        [Tooltip(
            "Maximum angle fragments can deviate from their outward direction. " +
            "Higher values produce a wider, less linear burst.")]
        private float scatterAngleDegrees = 70f;

        [SerializeField, Range(0f, 1f)]
        [Tooltip(
            "Per-fragment variation applied to the linear separation impulse.")]
        private float scatterImpulseVariation = 0.35f;

        [SerializeField, Min(0f)]
        [Tooltip(
            "Maximum angular impulse applied when fragments are revealed. " +
            "Pieces alternate spin direction to create a readable burst.")]
        private float angularSeparationImpulse = 0.12f;

        [SerializeField, Min(0f)]
        [Tooltip(
            "Minimum world-space distance between positions sampled along the " +
            "jagged break lines for spawning VFX Graph explosions.")]
        private float breakEffectPositionSpacing = 0.25f;

        [SerializeField]
        private FractureBrokenUnityEvent onBroken = new();

        [SerializeField]
        [Tooltip("Destroy this source GameObject once all replacement pieces exist.")]
        private bool destroyOriginalObject = true;

        private bool m_HasBroken;
        private bool m_IsPrepared;
        private bool m_PrepareFailed;
        private GameObject[] m_PreparedFragments = Array.Empty<GameObject>();
        private Vector3[] m_PreparedLocalEffectPositions = Array.Empty<Vector3>();
        private PhysicsPose[] m_PreparedBodies = Array.Empty<PhysicsPose>();
        private Vector2[] m_PreparedImpulseDirections = Array.Empty<Vector2>();
        private RuntimeFractureManager m_FragmentManager;
        private Transform m_PreparedFragmentGroup;
        private PartitionWork m_PartitionWork;
        private uint m_FractureVariationSeed;
        private float m_LoadProgress;
        private bool m_IsCompletingPreparation;
        private bool m_IsBeingDestroyed;

        private readonly struct FragmentPixelData
        {
            public FragmentPixelData(
                Color32[] pixels,
                Color32[] heightPixels,
                int width,
                int height,
                int2 offset,
                int opaquePixelCount)
            {
                Pixels = pixels;
                HeightPixels = heightPixels;
                Width = width;
                Height = height;
                Offset = offset;
                OpaquePixelCount = opaquePixelCount;
            }

            public Color32[] Pixels { get; }
            /// <summary>Cropped _HeightMap pixels, or null when the source is not height-lit.</summary>
            public Color32[] HeightPixels { get; }
            public int Width { get; }
            public int Height { get; }
            public int2 Offset { get; }
            public int OpaquePixelCount { get; }
        }

        private sealed class PartitionWork : IDisposable
        {
            public Sprite SourceSprite;
            public Color32[] SourcePixels;
            public Color32[] SourceHeights;
            public int Width;
            public int Height;
            public uint RandomSeed;
            public NativeArray<Color32> Pixels;
            public NativeArray<int> Labels;
            public NativeArray<int> Costs;
            public NativeArray<int> Seeds;
            public NativeArray<int> ActualPieceCount;
            public NativeList<FractureFrontierNode> Heap;
            public JobHandle Handle;

            public void Dispose()
            {
                Handle.Complete();
                if (Pixels.IsCreated)
                    Pixels.Dispose();
                if (Labels.IsCreated)
                    Labels.Dispose();
                if (Costs.IsCreated)
                    Costs.Dispose();
                if (Seeds.IsCreated)
                    Seeds.Dispose();
                if (ActualPieceCount.IsCreated)
                    ActualPieceCount.Dispose();
                if (Heap.IsCreated)
                    Heap.Dispose();
            }
        }

        public int PieceCount
        {
            get => PieceCountRange.y;
            set
            {
                int clamped = Mathf.Clamp(
                    value,
                    MinimumPieceCount,
                    MaximumPieceCount);
                minimumPieceCount = clamped;
                maximumPieceCount = clamped;
            }
        }

        public Vector2Int PieceCountRange
        {
            get => new(
                Mathf.Clamp(
                    minimumPieceCount,
                    MinimumPieceCount,
                    MaximumPieceCount),
                Mathf.Clamp(
                    Mathf.Max(minimumPieceCount, maximumPieceCount),
                    MinimumPieceCount,
                    MaximumPieceCount));
            set
            {
                minimumPieceCount = Mathf.Clamp(
                    Mathf.Min(value.x, value.y),
                    MinimumPieceCount,
                    MaximumPieceCount);
                maximumPieceCount = Mathf.Clamp(
                    Mathf.Max(value.x, value.y),
                    minimumPieceCount,
                    MaximumPieceCount);
            }
        }

        public float CrackJaggedness
        {
            get => Mathf.Clamp01(crackJaggedness);
            set => crackJaggedness = Mathf.Clamp01(value);
        }

        public int FracturePixelSize
        {
            get => Mathf.Max(1, fracturePixelSize);
            set => fracturePixelSize = Mathf.Max(1, value);
        }

        public float ExposedEdgeDarkening
        {
            get => Mathf.Clamp01(exposedEdgeDarkening);
            set => exposedEdgeDarkening = Mathf.Clamp01(value);
        }

        public int ExposedEdgeWidthPixels
        {
            get => Mathf.Clamp(exposedEdgeWidthPixels, 1, 4);
            set => exposedEdgeWidthPixels = Mathf.Clamp(value, 1, 4);
        }

        public FragmentBehaviours FragmentBehaviours
        {
            get => fragmentBehaviours;
            set => fragmentBehaviours = value;
        }

        public float FragmentLifetime
        {
            get => Mathf.Max(0f, fragmentLifetimeSeconds);
            set => fragmentLifetimeSeconds = Mathf.Max(0f, value);
        }

        public bool CreateRigidbodies
        {
            get => createRigidbodies;
            set => createRigidbodies = value;
        }

        public bool FragmentsCollideWithEachOther
        {
            get => enableFragmentCollisions;
            set => enableFragmentCollisions = value;
        }

        public float ColliderSimplificationPixels
        {
            get => Mathf.Max(0f, colliderSimplificationPixels);
            set => colliderSimplificationPixels = Mathf.Max(0f, value);
        }

        public float SeparationImpulse
        {
            get => Mathf.Max(0f, separationImpulse);
            set => separationImpulse = Mathf.Max(0f, value);
        }

        public float ScatterAngleDegrees
        {
            get => Mathf.Clamp(scatterAngleDegrees, 0f, 89f);
            set => scatterAngleDegrees = Mathf.Clamp(value, 0f, 89f);
        }

        public float ScatterImpulseVariation
        {
            get => Mathf.Clamp01(scatterImpulseVariation);
            set => scatterImpulseVariation = Mathf.Clamp01(value);
        }

        public float AngularSeparationImpulse
        {
            get => Mathf.Max(0f, angularSeparationImpulse);
            set => angularSeparationImpulse = Mathf.Max(0f, value);
        }

        public float BreakEffectPositionSpacing
        {
            get => Mathf.Max(0f, breakEffectPositionSpacing);
            set => breakEffectPositionSpacing = Mathf.Max(0f, value);
        }

        public FractureBrokenUnityEvent OnBroken => onBroken;

        public bool DestroyOriginalObject
        {
            get => destroyOriginalObject;
            set => destroyOriginalObject = value;
        }

        public event Action<BreakableObject, FractureBreakResult> Broken;

        public bool IsLoaded => m_IsPrepared;
        public bool HasLoadFailed => m_PrepareFailed;
        public float LoadProgress => m_IsPrepared || m_PrepareFailed
            ? 1f
            : m_LoadProgress;
        public string LoadingStatus => m_PrepareFailed
            ? $"Failed to pre-bake destruction for {name}"
            : $"Pre-baking destruction for {name}";

        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void OnValidate()
        {
            PieceCountRange = new Vector2Int(
                minimumPieceCount,
                maximumPieceCount);
            exposedEdgeDarkening = Mathf.Clamp01(exposedEdgeDarkening);
            exposedEdgeWidthPixels = Mathf.Clamp(
                exposedEdgeWidthPixels,
                1,
                4);
        }

        private void OnDestroy()
        {
            m_IsBeingDestroyed = true;
            if (!m_IsPrepared)
                m_PrepareFailed = true;
            m_PartitionWork?.Dispose();
            m_PartitionWork = null;
            if (m_HasBroken)
                return;

            for (int i = 0; i < m_PreparedFragments.Length; i++)
            {
                if (m_PreparedFragments[i] != null)
                {
                    if (m_FragmentManager != null)
                        m_FragmentManager.Unregister(m_PreparedFragments[i]);
                    Destroy(m_PreparedFragments[i]);
                }
            }
        }

        public async Awaitable LoadBeforePlayAsync()
        {
            await Awaitable.MainThreadAsync();
            ScheduleLoadBeforePlay();
            await CompleteLoadBeforePlayAsync();
        }

        [ContextMenu("Break")]
        public void Break()
        {
            TryBreak();
        }

        public bool TryBreak()
        {
            if (m_HasBroken || !m_IsPrepared)
                return false;

            // Let baked solid-space users (AI navigation) know this obstacle is going away.
            CQC.Game.Physics.ObstacleChanges.Raise(new Bounds(transform.position, transform.lossyScale * 2f));

            m_HasBroken = true;
            var worldEffectPositions = new Vector3[m_PreparedLocalEffectPositions.Length];
            for (int i = 0; i < worldEffectPositions.Length; i++)
                worldEffectPositions[i] = transform.TransformPoint(m_PreparedLocalEffectPositions[i]);

            m_PreparedFragmentGroup.gameObject.SetActive(true);
            var separationImpulses = new NativeList<PhysicsBody.BatchImpulse>(
                m_PreparedFragments.Length,
                Allocator.Temp);
            for (int i = 0; i < m_PreparedFragments.Length; i++)
            {
                if (TryCreateSeparationImpulse(
                        m_PreparedBodies[i],
                        transform.TransformVector(
                            m_PreparedImpulseDirections[i]).normalized,
                        i,
                        out PhysicsBody.BatchImpulse impulse))
                {
                    separationImpulses.Add(impulse);
                }

                if ((fragmentBehaviours & FragmentBehaviours.Despawn) != 0)
                {
                    m_FragmentManager.DespawnAfter(
                        m_PreparedFragments[i],
                        FragmentLifetime * DebrisDensity.Value);
                }
            }

            PhysicsBody.SetBatchImpulse(separationImpulses.AsArray().AsReadOnlySpan());
            separationImpulses.Dispose();

            var result = new FractureBreakResult(
                m_PreparedFragments,
                worldEffectPositions);
            onBroken?.Invoke(result);
            Broken?.Invoke(this, result);
            ReplaceOriginal();
            return true;
        }

        public void ScheduleLoadBeforePlay()
        {
            if (m_IsBeingDestroyed || m_IsPrepared || m_PrepareFailed || m_HasBroken ||
                m_PartitionWork != null)
            {
                return;
            }

            if (spriteRenderer == null || spriteRenderer.sprite == null)
            {
                m_PrepareFailed = true;
                return;
            }

            Sprite sourceSprite = spriteRenderer.sprite;
            if (!TryReadSpritePixels(
                    sourceSprite,
                    out Color32[] sourcePixels,
                    out int width,
                    out int height))
            {
                Debug.LogWarning(
                    $"{nameof(BreakableObject)} could not read '{sourceSprite.name}'.",
                    this);
                m_PrepareFailed = true;
                return;
            }

            Color32[] sourceHeights = null;
            if (HeightMapSource.TryGetHeightTexture(spriteRenderer, out Texture2D heightTexture) &&
                !TryReadTextureRect(heightTexture, sourceSprite.textureRect, true, out sourceHeights))
            {
                sourceHeights = null;
            }

            Vector2Int countRange = PieceCountRange;
            int requestedPieces = Mathf.Min(
                Random.Range(countRange.x, countRange.y + 1),
                sourcePixels.Length);
            uint randomSeed = (uint)math.hash(new int3(
                GetEntityId().GetHashCode(),
                Random.Range(1, int.MaxValue),
                Time.frameCount));
            if (randomSeed == 0)
                randomSeed = 1;

            var work = new PartitionWork
            {
                SourceSprite = sourceSprite,
                SourcePixels = sourcePixels,
                SourceHeights = sourceHeights,
                Width = width,
                Height = height,
                RandomSeed = randomSeed,
                Pixels = new NativeArray<Color32>(
                    sourcePixels,
                    Allocator.Persistent),
                Labels = new NativeArray<int>(
                    sourcePixels.Length,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                Costs = new NativeArray<int>(
                    sourcePixels.Length,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                Seeds = new NativeArray<int>(
                    requestedPieces,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                ActualPieceCount = new NativeArray<int>(
                    1,
                    Allocator.Persistent),
                Heap = new NativeList<FractureFrontierNode>(
                    sourcePixels.Length,
                    Allocator.Persistent)
            };
            var job = new SpriteFracturePartitionJob
            {
                Pixels = work.Pixels,
                Width = width,
                Height = height,
                RequestedPieceCount = requestedPieces,
                RandomSeed = randomSeed,
                Jaggedness = CrackJaggedness,
                FracturePixelSize = FracturePixelSize,
                WorldPixelScale = new float2(
                    Mathf.Abs(transform.lossyScale.x),
                    Mathf.Abs(transform.lossyScale.y)),
                Labels = work.Labels,
                Costs = work.Costs,
                Seeds = work.Seeds,
                ActualPieceCount = work.ActualPieceCount,
                Heap = work.Heap
            };
            work.Handle = job.Schedule();
            m_PartitionWork = work;
            m_LoadProgress = 0.1f;
        }

        public async Awaitable CompleteLoadBeforePlayAsync()
        {
            if (m_IsPrepared || m_PrepareFailed)
                return;

            await Awaitable.MainThreadAsync();
            if (m_IsBeingDestroyed)
                return;
            if (m_IsCompletingPreparation)
            {
                while (!m_IsBeingDestroyed && !m_IsPrepared && !m_PrepareFailed)
                    await Awaitable.NextFrameAsync();
                return;
            }

            m_IsCompletingPreparation = true;
            try
            {
                ScheduleLoadBeforePlay();
                PartitionWork work = m_PartitionWork;
                if (work == null)
                    return;

                while (!work.Handle.IsCompleted)
                {
                    await Awaitable.NextFrameAsync();
                    if (m_IsBeingDestroyed)
                        return;
                }

                work.Handle.Complete();
                int actualPieceCount = work.ActualPieceCount[0];
                int[] labels = actualPieceCount >= 2
                    ? work.Labels.ToArray()
                    : null;
                Sprite sourceSprite = work.SourceSprite;
                Color32[] sourcePixels = work.SourcePixels;
                Color32[] sourceHeights = work.SourceHeights;
                int width = work.Width;
                int height = work.Height;
                m_FractureVariationSeed = work.RandomSeed;
                work.Dispose();
                m_PartitionWork = null;
                m_LoadProgress = 0.35f;
                if (labels == null)
                {
                    m_PrepareFailed = true;
                    return;
                }

                await PrepareFractureAsync(
                    sourceSprite,
                    sourcePixels,
                    sourceHeights,
                    width,
                    height,
                    labels,
                    actualPieceCount);
            }
            finally
            {
                m_IsCompletingPreparation = false;
            }
        }

        private async Awaitable PrepareFractureAsync(
            Sprite sourceSprite,
            Color32[] sourcePixels,
            Color32[] sourceHeights,
            int width,
            int height,
            int[] labels,
            int actualPieceCount)
        {
            List<GameObject> fragments = ListPool<GameObject>.Get();
            try
            {
                FragmentPixelData[] fragmentPixelData =
                    BuildFragmentPixelData(
                        sourcePixels,
                        sourceHeights,
                        labels,
                        width,
                        height,
                        actualPieceCount,
                        ExposedEdgeDarkening,
                        ExposedEdgeWidthPixels);
                m_LoadProgress = 0.5f;
                int sourceOpaquePixelCount = 0;
                for (int i = 0; i < fragmentPixelData.Length; i++)
                    sourceOpaquePixelCount += fragmentPixelData[i].OpaquePixelCount;

                Vector3[] breakEffectPositions = BuildBreakEffectPositions(
                    labels,
                    width,
                    height,
                    sourceSprite.bounds);
                for (int i = 0; i < breakEffectPositions.Length; i++)
                    breakEffectPositions[i] = transform.InverseTransformPoint(breakEffectPositions[i]);
                PhysicsPose sourceBody = GetComponent<PhysicsPose>();
                PhysicsArea sourceCollider = GetComponent<PhysicsArea>();
                m_FragmentManager =
                    RuntimeFractureManager.GetOrCreate(gameObject.scene);
                m_PreparedFragmentGroup =
                    m_FragmentManager.CreatePreparedGroup(
                        $"{gameObject.name} Fragments");
                m_PreparedFragmentGroup.gameObject.SetActive(false);
                var preparedBodies = new PhysicsPose[actualPieceCount];
                var preparedImpulseDirections = new Vector2[actualPieceCount];
                for (int pieceIndex = 0;
                     pieceIndex < actualPieceCount;
                     pieceIndex++)
                {
                    GameObject fragment = CreateFragment(
                        sourceSprite,
                        fragmentPixelData[pieceIndex],
                        pieceIndex,
                        actualPieceCount,
                        sourceOpaquePixelCount,
                        sourceBody,
                        sourceCollider);
                    fragments.Add(fragment);
                    preparedBodies[pieceIndex] = fragment.GetComponent<PhysicsPose>();
                    preparedImpulseDirections[pieceIndex] =
                        CalculateSeparationDirection(
                            fragment.transform,
                            pieceIndex,
                            actualPieceCount);
                    m_LoadProgress = Mathf.Lerp(
                        0.5f,
                        0.95f,
                        (pieceIndex + 1f) / actualPieceCount);
                    if ((pieceIndex + 1) % FragmentsPerLoadingFrame == 0 &&
                        pieceIndex + 1 < actualPieceCount)
                    {
                        await Awaitable.NextFrameAsync();
                        if (m_IsBeingDestroyed)
                        {
                            ReleasePreparedFragments(fragments);
                            return;
                        }
                    }
                }

                ConfigureSiblingCollisions(fragments);
                m_PreparedFragments = fragments.ToArray();
                m_PreparedLocalEffectPositions = breakEffectPositions;
                m_PreparedBodies = preparedBodies;
                m_PreparedImpulseDirections = preparedImpulseDirections;
                m_IsPrepared = true;
                m_LoadProgress = 1f;
            }
            catch (Exception exception)
            {
                m_PrepareFailed = true;
                ReleasePreparedFragments(fragments);

                Debug.LogException(exception, this);
            }
            finally
            {
                ListPool<GameObject>.Release(fragments);
            }
        }

        private void ReleasePreparedFragments(IReadOnlyList<GameObject> fragments)
        {
            for (int i = 0; i < fragments.Count; i++)
            {
                GameObject fragment = fragments[i];
                if (fragment == null)
                    continue;

                if (m_FragmentManager != null)
                    m_FragmentManager.Unregister(fragment);
                Destroy(fragment);
            }

            if (m_PreparedFragmentGroup != null &&
                m_PreparedFragmentGroup.childCount == 0)
            {
                Destroy(m_PreparedFragmentGroup.gameObject);
            }
        }

        private GameObject CreateFragment(
            Sprite sourceSprite,
            FragmentPixelData pixelData,
            int pieceIndex,
            int actualPieceCount,
            int sourceOpaquePixelCount,
            PhysicsPose sourceBody,
            PhysicsArea sourceCollider)
        {
            var fragment = new GameObject(
                $"{gameObject.name} Fragment {pieceIndex + 1}");
            SceneManager.MoveGameObjectToScene(fragment, gameObject.scene);
            fragment.layer = gameObject.layer;
            fragment.tag = gameObject.tag;
            fragment.transform.SetParent(transform.parent, false);
            fragment.transform.localPosition = transform.localPosition;
            fragment.transform.localRotation = transform.localRotation;
            fragment.transform.localScale = transform.localScale;

            Texture2D texture = CreateFragmentTexture(
                sourceSprite,
                pixelData,
                pieceIndex);
            Texture2D heightTexture = CreateFragmentHeightTexture(
                sourceSprite,
                pixelData,
                pieceIndex);
            Sprite sprite = HeightMapSource.CreateSprite(
                texture,
                new Rect(0f, 0f, pixelData.Width, pixelData.Height),
                new Vector2(0.5f, 0.5f),
                sourceSprite.pixelsPerUnit,
                Vector4.zero,
                sourceSprite,
                false,
                heightTexture);
            sprite.name = $"{sourceSprite.name} Fragment {pieceIndex + 1}";

            Vector2 cropCenter = new Vector2(
                pixelData.Offset.x + pixelData.Width * 0.5f,
                pixelData.Offset.y + pixelData.Height * 0.5f);
            Vector2 localOffset =
                (cropCenter - sourceSprite.pivot) /
                sourceSprite.pixelsPerUnit;
            if (spriteRenderer.flipX)
                localOffset.x = -localOffset.x;
            if (spriteRenderer.flipY)
                localOffset.y = -localOffset.y;
            fragment.transform.position = transform.TransformPoint(localOffset);

            SpriteRenderer fragmentRenderer =
                fragment.AddComponent<SpriteRenderer>();
            CopyRenderer(spriteRenderer, fragmentRenderer, sprite);

            CreateBody(
                fragment,
                sourceBody,
                pixelData.OpaquePixelCount,
                sourceOpaquePixelCount);
            OutlineArea collider = BuildCollider(
                fragment,
                pixelData.Pixels,
                pixelData.Width,
                pixelData.Height,
                sprite.bounds,
                sourceCollider,
                spriteRenderer.flipX,
                spriteRenderer.flipY,
                ColliderSimplificationPixels);
            ApplyFragmentBehaviours(fragment);

            if (collider.PathCount == 0)
                collider.enabled = false;

            fragment.transform.SetParent(m_PreparedFragmentGroup, true);
            m_FragmentManager.Register(
                fragment,
                sprite,
                texture,
                m_PreparedFragmentGroup,
                heightTexture);

            return fragment;
        }

        private static Texture2D CreateFragmentTexture(
            Sprite sourceSprite,
            FragmentPixelData pixelData,
            int pieceIndex)
        {
            GraphicsFormat graphicsFormat =
                GraphicsFormatUtility.IsSRGBFormat(
                    sourceSprite.texture.graphicsFormat)
                    ? GraphicsFormat.R8G8B8A8_SRGB
                    : GraphicsFormat.R8G8B8A8_UNorm;
            var texture = new Texture2D(
                pixelData.Width,
                pixelData.Height,
                graphicsFormat,
                TextureCreationFlags.DontUploadUponCreate)
            {
                name = $"{sourceSprite.texture.name} Fragment {pieceIndex + 1}",
                filterMode = sourceSprite.texture.filterMode,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixelData.Pixels);
            // Fragment pixels are fully baked. TexturePixelReader can use its
            // GPU fallback if a fragment is configured for recursive damage,
            // so retaining a second CPU copy only wastes memory.
            texture.Apply(false, true);
            return texture;
        }

        private static Texture2D CreateFragmentHeightTexture(
            Sprite sourceSprite,
            FragmentPixelData pixelData,
            int pieceIndex)
        {
            if (pixelData.HeightPixels == null)
                return null;

            Texture2D texture = HeightMapSource.CreateHeightTexture(
                pixelData.Width,
                pixelData.Height,
                $"{sourceSprite.texture.name} Height Fragment {pieceIndex + 1}");
            texture.SetPixels32(pixelData.HeightPixels);
            texture.Apply(false, true);
            return texture;
        }

        private static void CopyRenderer(
            SpriteRenderer source,
            SpriteRenderer destination,
            Sprite sprite)
        {
            destination.sprite = sprite;
            destination.color = source.color;
            destination.flipX = source.flipX;
            destination.flipY = source.flipY;
            destination.sharedMaterial = source.sharedMaterial;
            destination.sortingLayerID = source.sortingLayerID;
            destination.sortingOrder = source.sortingOrder;
            destination.maskInteraction = source.maskInteraction;
            destination.spriteSortPoint = source.spriteSortPoint;
            destination.drawMode = source.drawMode;
            destination.size = source.size;
            destination.tileMode = source.tileMode;
            destination.adaptiveModeThreshold =
                source.adaptiveModeThreshold;
            destination.shadowCastingMode = source.shadowCastingMode;
            destination.receiveShadows = source.receiveShadows;
            destination.renderingLayerMask = source.renderingLayerMask;
        }

        private static OutlineArea BuildCollider(
            GameObject fragment,
            Color32[] pixels,
            int width,
            int height,
            Bounds spriteBounds,
            PhysicsArea sourceCollider,
            bool flipX,
            bool flipY,
            float simplificationPixels)
        {
            int maximumEdges = width * height * 4;
            using var nativePixels = new NativeArray<Color32>(
                pixels,
                Allocator.TempJob);
            using var edges = new NativeArray<byte>(
                (width + 1) * (height + 1),
                Allocator.TempJob);
            using var traceVertices = new NativeList<int2>(
                maximumEdges,
                Allocator.TempJob);
            using var colliderVertices = new NativeList<float2>(
                maximumEdges,
                Allocator.TempJob);
            using var pathRanges = new NativeList<int2>(
                width * height,
                Allocator.TempJob);

            var pathJob = new PixelColliderPathJob
            {
                Pixels = nativePixels,
                TextureWidth = width,
                TextureHeight = height,
                TextureRectMin = int2.zero,
                TextureRectSize = new int2(width, height),
                SpriteBoundsMin = new float2(
                    spriteBounds.min.x,
                    spriteBounds.min.y),
                SpriteBoundsSize = new float2(
                    spriteBounds.size.x,
                    spriteBounds.size.y),
                FlipX = flipX,
                FlipY = flipY,
                Edges = edges,
                TraceVertices = traceVertices,
                ColliderVertices = colliderVertices,
                PathRanges = pathRanges
            };
            pathJob.Schedule().Complete();

            OutlineArea collider =
                fragment.AddComponent<OutlineArea>();
            collider.ClearPaths();
            float localPixelSize = Mathf.Min(
                spriteBounds.size.x / width,
                spriteBounds.size.y / height);
            float simplificationTolerance =
                simplificationPixels * localPixelSize;
            for (int pathIndex = 0; pathIndex < pathRanges.Length; pathIndex++)
            {
                int2 range = pathRanges[pathIndex];
                var path = new Vector2[range.y];
                for (int pointIndex = 0; pointIndex < range.y; pointIndex++)
                {
                    float2 point = colliderVertices[range.x + pointIndex];
                    path[pointIndex] = new Vector2(point.x, point.y);
                }

                collider.AddPath(
                    SimplifyClosedPath(path, simplificationTolerance));
            }

            if (sourceCollider != null)
            {
                collider.definition = sourceCollider.definition;
                collider.definitionAsset = sourceCollider.definitionAsset;
                collider.contactAsset = sourceCollider.contactAsset;
                collider.materialAsset = sourceCollider.materialAsset;
            }
            else
            {
                collider.definition = PhysicsDefaults2D.ShapeDefinition;
            }

            collider.ApplyGeometry();
            return collider;
        }

        private static Vector2[] SimplifyClosedPath(
            Vector2[] path,
            float tolerance)
        {
            if (path.Length <= 3 || tolerance <= 0f)
                return path;

            List<Vector2> simplified = ListPool<Vector2>.Get();
            try
            {
                simplified.AddRange(path);
                bool removedPoint;
                do
                {
                    removedPoint = false;
                    for (int i = 0; i < simplified.Count && simplified.Count > 3; i++)
                    {
                        Vector2 previous = simplified[
                            (i - 1 + simplified.Count) % simplified.Count];
                        Vector2 current = simplified[i];
                        Vector2 next = simplified[(i + 1) % simplified.Count];
                        if (DistanceToSegment(current, previous, next) > tolerance)
                            continue;

                        simplified.RemoveAt(i);
                        removedPoint = true;
                        i--;
                    }
                }
                while (removedPoint && simplified.Count > 3);

                return simplified.ToArray();
            }
            finally
            {
                ListPool<Vector2>.Release(simplified);
            }
        }

        private static float DistanceToSegment(
            Vector2 point,
            Vector2 start,
            Vector2 end)
        {
            Vector2 segment = end - start;
            float lengthSquared = segment.sqrMagnitude;
            if (lengthSquared <= Mathf.Epsilon)
                return Vector2.Distance(point, start);

            float amount = Mathf.Clamp01(
                Vector2.Dot(point - start, segment) / lengthSquared);
            return Vector2.Distance(point, start + segment * amount);
        }

        private PhysicsPose CreateBody(
            GameObject fragment,
            PhysicsPose source,
            int fragmentOpaquePixelCount,
            int sourceOpaquePixelCount)
        {
            PhysicsPose pose = fragment.AddComponent<PhysicsPose>();
            bool sourceIsMoving = source != null &&
                source.activeDefinition.type != PhysicsBody.BodyType.Static;
            if (!createRigidbodies && !sourceIsMoving)
                return pose;

            pose.definition = sourceIsMoving
                ? CreateFragmentDefinition(source, fragmentOpaquePixelCount, sourceOpaquePixelCount)
                : PhysicsDefaults2D.DynamicBodyDefinition;
            pose.ApplyDefinition();
            return pose;
        }

        private static PhysicsBodyDefinition CreateFragmentDefinition(
            PhysicsPose source,
            int fragmentOpaquePixelCount,
            int sourceOpaquePixelCount)
        {
            PhysicsBodyDefinition definition = source.activeDefinition;
            PhysicsBody sourceBody = source.body;
            if (sourceBody.isValid)
            {
                definition.linearVelocity = sourceBody.linearVelocity;
                definition.angularVelocity = sourceBody.angularVelocity;
            }

            if ((definition.massOverride & PhysicsBody.MassOverride.Mass) != 0)
            {
                float sourceMass = sourceBody.isValid
                    ? sourceBody.mass
                    : definition.massConfiguration.mass;
                float massRatio = fragmentOpaquePixelCount /
                    (float)Mathf.Max(1, sourceOpaquePixelCount);
                PhysicsBody.MassConfiguration massConfiguration = definition.massConfiguration;
                massConfiguration.mass = Mathf.Max(0.0001f, sourceMass * massRatio);
                definition.massConfiguration = massConfiguration;
            }

            return definition;
        }

        private void ApplyFragmentBehaviours(GameObject fragment)
        {
            if ((fragmentBehaviours & FragmentBehaviours.Breakable) != 0)
            {
                BreakableObject breakable =
                    fragment.AddComponent<BreakableObject>();
                breakable.CopyConfigurationFrom(this);
            }

            if ((fragmentBehaviours & FragmentBehaviours.PixelDestructible) != 0)
                fragment.AddComponent<DestructionObject>();

        }

        private void ConfigureSiblingCollisions(
            IReadOnlyList<GameObject> fragments)
        {
            if (enableFragmentCollisions)
                return;

            int siblingGroup = PhysicsContactGroups.CreateNoContactGroup();
            foreach (GameObject fragment in fragments)
            {
                foreach (PhysicsArea area in fragment.GetComponents<PhysicsArea>())
                    PhysicsContactGroups.SetGroup(area, siblingGroup);
            }
        }

        private void CopyConfigurationFrom(BreakableObject source)
        {
            minimumPieceCount = source.minimumPieceCount;
            maximumPieceCount = source.maximumPieceCount;
            crackJaggedness = source.crackJaggedness;
            fracturePixelSize = source.fracturePixelSize;
            exposedEdgeDarkening = source.exposedEdgeDarkening;
            exposedEdgeWidthPixels = source.exposedEdgeWidthPixels;
            fragmentBehaviours = source.fragmentBehaviours;
            fragmentLifetimeSeconds = source.fragmentLifetimeSeconds;
            createRigidbodies = source.createRigidbodies;
            enableFragmentCollisions =
                source.enableFragmentCollisions;
            colliderSimplificationPixels =
                source.colliderSimplificationPixels;
            separationImpulse = source.separationImpulse;
            scatterAngleDegrees = source.scatterAngleDegrees;
            scatterImpulseVariation = source.scatterImpulseVariation;
            angularSeparationImpulse = source.angularSeparationImpulse;
            breakEffectPositionSpacing = source.breakEffectPositionSpacing;
            destroyOriginalObject = source.destroyOriginalObject;
        }

        private Vector3[] BuildBreakEffectPositions(
            int[] labels,
            int width,
            int height,
            Bounds spriteBounds)
        {
            using var nativeLabels = new NativeArray<int>(
                labels,
                Allocator.TempJob);
            using var positions = new NativeList<float2>(
                width * height,
                Allocator.TempJob);
            var job = new SpriteCrackSampleJob
            {
                Labels = nativeLabels,
                Width = width,
                Height = height,
                SpriteBoundsMin = new float2(
                    spriteBounds.min.x,
                    spriteBounds.min.y),
                SpriteBoundsSize = new float2(
                    spriteBounds.size.x,
                    spriteBounds.size.y),
                LocalToWorld = transform.localToWorldMatrix,
                MinimumWorldSpacing = BreakEffectPositionSpacing,
                WorldPositions = positions
            };
            job.Schedule().Complete();

            var result = new Vector3[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                result[i] = new Vector3(
                    positions[i].x,
                    positions[i].y,
                    transform.position.z);
            }

            return result;
        }

        private bool TryCreateSeparationImpulse(
            PhysicsPose pose,
            Vector2 direction,
            int pieceIndex,
            out PhysicsBody.BatchImpulse impulse)
        {
            impulse = default;
            PhysicsBody body = pose != null ? pose.body : default;
            if (!body.isValid ||
                body.type != PhysicsBody.BodyType.Dynamic ||
                SeparationImpulse <= 0f)
            {
                return false;
            }

            impulse = new PhysicsBody.BatchImpulse(body);
            float impulseVariation = Mathf.Lerp(
                1f - ScatterImpulseVariation,
                1f + ScatterImpulseVariation,
                PseudoRandom01(pieceIndex, 23));
            impulse.ApplyLinearImpulseToCenter(
                direction * SeparationImpulse * impulseVariation);
            if (AngularSeparationImpulse > 0f)
            {
                float spinDirection = PseudoRandom01(pieceIndex, 131) < 0.5f
                    ? -1f
                    : 1f;
                float spinVariation = Mathf.Lerp(
                    0.65f,
                    1f,
                    PseudoRandom01(pieceIndex, 167));
                impulse.ApplyAngularImpulse(
                    spinDirection * AngularSeparationImpulse * spinVariation);
            }

            return true;
        }

        private Vector2 CalculateSeparationDirection(
            Transform fragmentTransform,
            int pieceIndex,
            int actualPieceCount)
        {
            Vector2 direction = transform
                .InverseTransformPoint(fragmentTransform.position)
                .normalized;

            if (direction.sqrMagnitude < Mathf.Epsilon)
            {
                float angle = pieceIndex * Mathf.PI * 2f / actualPieceCount;
                direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            float scatterMagnitude = Mathf.Lerp(
                0.5f,
                1f,
                PseudoRandom01(pieceIndex, 47));
            float scatterSign = PseudoRandom01(pieceIndex, 83) < 0.5f
                ? -1f
                : 1f;
            float scatterRadians = scatterSign * scatterMagnitude *
                ScatterAngleDegrees * Mathf.Deg2Rad;
            float sine = Mathf.Sin(scatterRadians);
            float cosine = Mathf.Cos(scatterRadians);
            return new Vector2(
                direction.x * cosine - direction.y * sine,
                direction.x * sine + direction.y * cosine);
        }

        private float PseudoRandom01(int pieceIndex, int salt)
        {
            uint value = math.hash(new uint3(
                m_FractureVariationSeed,
                (uint)(pieceIndex + 1),
                (uint)salt));
            return (value & 0x00ffffffu) / 16777216f;
        }

        private void ReplaceOriginal()
        {
            if (destroyOriginalObject)
            {
                Destroy(gameObject);
                return;
            }

            spriteRenderer.enabled = false;
            foreach (PhysicsArea area in GetComponents<PhysicsArea>())
                area.enabled = false;

            PhysicsPose pose = GetComponent<PhysicsPose>();
            if (pose != null)
            {
                PhysicsBodyDefinition definition = pose.definition;
                definition.enabled = false;
                pose.definition = definition;
                pose.ApplyDefinition();
            }

            enabled = false;
        }

        private static FragmentPixelData[] BuildFragmentPixelData(
            Color32[] source,
            Color32[] sourceHeights,
            int[] labels,
            int width,
            int height,
            int pieceCount,
            float exposedEdgeDarkening,
            int exposedEdgeWidthPixels)
        {
            using var nativeSource = new NativeArray<Color32>(
                source,
                Allocator.TempJob);
            bool hasHeights = sourceHeights != null && sourceHeights.Length == source.Length;
            using var nativeHeights = hasHeights
                ? new NativeArray<Color32>(sourceHeights, Allocator.TempJob)
                : new NativeArray<Color32>(0, Allocator.TempJob);
            using var nativeLabels = new NativeArray<int>(
                labels,
                Allocator.TempJob);
            using var bounds = new NativeArray<int4>(
                pieceCount,
                Allocator.TempJob);
            using var opaquePixelCounts = new NativeArray<int>(
                pieceCount,
                Allocator.TempJob);
            new FragmentBoundsJob
            {
                Pixels = nativeSource,
                Labels = nativeLabels,
                Width = width,
                Height = height,
                Bounds = bounds,
                OpaquePixelCounts = opaquePixelCounts
            }.Schedule(pieceCount, 1).Complete();

            var croppedPixels = new NativeArray<Color32>[pieceCount];
            var croppedHeights = new NativeArray<Color32>[pieceCount];
            var result = new FragmentPixelData[pieceCount];
            JobHandle cropHandle = default;
            try
            {
                for (int pieceIndex = 0;
                     pieceIndex < pieceCount;
                     pieceIndex++)
                {
                    int4 pieceBounds = bounds[pieceIndex];
                    int cropWidth = math.max(1, pieceBounds.z - pieceBounds.x);
                    int cropHeight = math.max(1, pieceBounds.w - pieceBounds.y);
                    croppedPixels[pieceIndex] = new NativeArray<Color32>(
                        cropWidth * cropHeight,
                        Allocator.TempJob,
                        NativeArrayOptions.UninitializedMemory);
                    croppedHeights[pieceIndex] = new NativeArray<Color32>(
                        hasHeights ? cropWidth * cropHeight : 0,
                        Allocator.TempJob,
                        NativeArrayOptions.UninitializedMemory);
                    JobHandle pieceHandle = new CropFragmentPixelsJob
                    {
                        SourcePixels = nativeSource,
                        Labels = nativeLabels,
                        PieceIndex = pieceIndex,
                        SourceWidth = width,
                        SourceHeight = height,
                        CropOffset = pieceBounds.xy,
                        CropWidth = cropWidth,
                        ExposedEdgeDarkening = exposedEdgeDarkening,
                        ExposedEdgeWidthPixels = exposedEdgeWidthPixels,
                        SourceHeights = nativeHeights,
                        CroppedPixels = croppedPixels[pieceIndex],
                        CroppedHeights = croppedHeights[pieceIndex]
                    }.Schedule(croppedPixels[pieceIndex].Length, 64);
                    cropHandle = JobHandle.CombineDependencies(
                        cropHandle,
                        pieceHandle);
                }

                cropHandle.Complete();
                for (int pieceIndex = 0;
                     pieceIndex < pieceCount;
                     pieceIndex++)
                {
                    int4 pieceBounds = bounds[pieceIndex];
                    int cropWidth = math.max(1, pieceBounds.z - pieceBounds.x);
                    int cropHeight = math.max(1, pieceBounds.w - pieceBounds.y);
                    result[pieceIndex] = new FragmentPixelData(
                        croppedPixels[pieceIndex].ToArray(),
                        hasHeights ? croppedHeights[pieceIndex].ToArray() : null,
                        cropWidth,
                        cropHeight,
                        pieceBounds.xy,
                        opaquePixelCounts[pieceIndex]);
                }
            }
            finally
            {
                cropHandle.Complete();
                for (int i = 0; i < croppedPixels.Length; i++)
                {
                    if (croppedPixels[i].IsCreated)
                        croppedPixels[i].Dispose();
                    if (croppedHeights[i].IsCreated)
                        croppedHeights[i].Dispose();
                }
            }

            return result;
        }

        private static bool TryReadSpritePixels(
            Sprite sprite,
            out Color32[] pixels,
            out int width,
            out int height)
        {
            Rect rect = sprite.textureRect;
            width = Mathf.RoundToInt(rect.width);
            height = Mathf.RoundToInt(rect.height);
            return TryReadTextureRect(sprite.texture, rect, false, out pixels);
        }

        // Linear reads keep data textures (height maps) byte-exact.
        private static bool TryReadTextureRect(
            Texture2D texture,
            Rect rect,
            bool linear,
            out Color32[] pixels)
        {
            int rectX = Mathf.RoundToInt(rect.x);
            int rectY = Mathf.RoundToInt(rect.y);
            int width = Mathf.RoundToInt(rect.width);
            int height = Mathf.RoundToInt(rect.height);
            pixels = null;

            if (width <= 0 || height <= 0)
                return false;

            var fullTexturePixels = new NativeArray<Color32>(
                texture.width * texture.height,
                Allocator.Temp,
                NativeArrayOptions.UninitializedMemory);
            if (!TexturePixelReader.CopyTo(texture, fullTexturePixels, linear))
            {
                fullTexturePixels.Dispose();
                return false;
            }

            try
            {
                pixels = new Color32[width * height];
                for (int y = 0; y < height; y++)
                {
                    int sourceStart = (rectY + y) * texture.width + rectX;
                    for (int x = 0; x < width; x++)
                        pixels[y * width + x] = fullTexturePixels[sourceStart + x];
                }

                return true;
            }
            finally
            {
                fullTexturePixels.Dispose();
            }
        }
    }
}
