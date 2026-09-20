using System;
using System.Collections.Generic;
using CQC.Game.Destruction;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Pool;
using UnityEngine.Rendering;
using UnityEngine.Events;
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
    public sealed partial class BreakableObject : MonoBehaviour
    {
        private const int MinimumPieceCount = 2;
        private const int MaximumPieceCount = 32;
        private const int MaximumFractureGridDimension = 48;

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

        [SerializeField]
        private FragmentBehaviours fragmentBehaviours = 0;

        [SerializeField, Min(0f)]
        private float fragmentLifetime = 8f;

        [SerializeField]
        [Tooltip("Give every piece its own Rigidbody2D. Existing body settings are inherited.")]
        private bool createRigidbodies = true;

        [SerializeField]
        [Tooltip(
            "Allow fragments from the same break to collide with each other. " +
            "Disabled by default to avoid building an expensive contact island " +
            "between adjacent crack faces.")]
        private bool fragmentsCollideWithEachOther = true;

        [SerializeField, Min(0f)]
        [Tooltip(
            "Maximum collider contour simplification in source pixels. Higher " +
            "values reduce Physics2D polygon complexity. Zero keeps every turn.")]
        private float colliderSimplificationPixels = 1f;

        [SerializeField, Min(0f)]
        private float separationImpulse = 0.35f;

        [SerializeField, Min(0f)]
        [Tooltip(
            "Maximum angular impulse applied to fragments. Impact fractures " +
            "alternate spin direction to create a more readable burst.")]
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
        private PendingPartition m_PendingPartition;

        private readonly struct FragmentPixelData
        {
            public FragmentPixelData(
                Color32[] pixels,
                int width,
                int height,
                int2 offset,
                int opaquePixelCount,
                Vector2[][] colliderPaths)
            {
                Pixels = pixels;
                Width = width;
                Height = height;
                Offset = offset;
                OpaquePixelCount = opaquePixelCount;
                ColliderPaths = colliderPaths;
            }

            public Color32[] Pixels { get; }
            public int Width { get; }
            public int Height { get; }
            public int2 Offset { get; }
            public int OpaquePixelCount { get; }
            public Vector2[][] ColliderPaths { get; }
        }

        private sealed class PendingPartition : IDisposable
        {
            public int Width;
            public int Height;
            public Sprite SourceSprite;
            public Vector2? ImpactPoint;
            public bool FlipX;
            public bool FlipY;
            public NativeArray<Color32> Pixels;
            public NativeArray<Color32> SourceNativePixels;
            public NativeArray<int> Labels;
            public NativeArray<int> GridLabels;
            public NativeArray<int> Seeds;
            public NativeArray<int> ActualPieceCount;
            public NativeArray<int> FrontierBucketHeads;
            public NativeArray<int> FrontierNext;
            public NativeArray<int4> Bounds;
            public NativeArray<int> OpaquePixelCounts;
            public NativeArray<Color32>[] CroppedPixels;
            public NativeArray<byte>[] ColliderEdges;
            public NativeList<int2>[] TraceVertices;
            public NativeList<float2>[] ColliderVertices;
            public NativeList<int2>[] PathRanges;
            public NativeList<float2> BreakEffectPositions;
            public float BreakEffectZ;
            public bool CropsScheduled;
            public JobHandle Handle;

            public void Dispose()
            {
                Handle.Complete();
                if (CroppedPixels != null)
                {
                    for (int i = 0; i < CroppedPixels.Length; i++)
                    {
                        if (CroppedPixels[i].IsCreated)
                            CroppedPixels[i].Dispose();
                    }
                }
                DisposeAll(ColliderEdges);
                DisposeAll(TraceVertices);
                DisposeAll(ColliderVertices);
                DisposeAll(PathRanges);
                if (BreakEffectPositions.IsCreated)
                    BreakEffectPositions.Dispose();
                if (OpaquePixelCounts.IsCreated)
                    OpaquePixelCounts.Dispose();
                if (Bounds.IsCreated)
                    Bounds.Dispose();
                if (FrontierNext.IsCreated)
                    FrontierNext.Dispose();
                if (FrontierBucketHeads.IsCreated)
                    FrontierBucketHeads.Dispose();
                if (ActualPieceCount.IsCreated)
                    ActualPieceCount.Dispose();
                if (Seeds.IsCreated)
                    Seeds.Dispose();
                if (Labels.IsCreated)
                    Labels.Dispose();
                if (GridLabels.IsCreated)
                    GridLabels.Dispose();
                if (Pixels.IsCreated)
                    Pixels.Dispose();
                if (SourceNativePixels.IsCreated)
                    SourceNativePixels.Dispose();
            }

            private static void DisposeAll(NativeArray<byte>[] arrays)
            {
                if (arrays == null)
                    return;
                for (int i = 0; i < arrays.Length; i++)
                {
                    if (arrays[i].IsCreated)
                        arrays[i].Dispose();
                }
            }

            private static void DisposeAll(NativeList<int2>[] lists)
            {
                if (lists == null)
                    return;
                for (int i = 0; i < lists.Length; i++)
                {
                    if (lists[i].IsCreated)
                        lists[i].Dispose();
                }
            }

            private static void DisposeAll(NativeList<float2>[] lists)
            {
                if (lists == null)
                    return;
                for (int i = 0; i < lists.Length; i++)
                {
                    if (lists[i].IsCreated)
                        lists[i].Dispose();
                }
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

        public FragmentBehaviours FragmentBehaviours
        {
            get => fragmentBehaviours;
            set => fragmentBehaviours = value;
        }

        public float FragmentLifetime
        {
            get => Mathf.Max(0f, fragmentLifetime);
            set => fragmentLifetime = Mathf.Max(0f, value);
        }

        public bool CreateRigidbodies
        {
            get => createRigidbodies;
            set => createRigidbodies = value;
        }

        public bool FragmentsCollideWithEachOther
        {
            get => fragmentsCollideWithEachOther;
            set => fragmentsCollideWithEachOther = value;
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

        private void Awake()
        {
            if (spriteRenderer == null)
                spriteRenderer = GetComponent<SpriteRenderer>();
        }

        private void FixedUpdate()
        {
            PendingPartition pending = m_PendingPartition;
            if (pending == null)
                return;

            CompletePendingPartition(pending);
        }

        private void OnDestroy()
        {
            if (m_PendingPartition == null)
                return;

            m_PendingPartition.Dispose();
            m_PendingPartition = null;
        }

        private void OnValidate()
        {
            PieceCountRange = new Vector2Int(
                minimumPieceCount,
                maximumPieceCount);
        }

        [ContextMenu("Break")]
        public void Break()
        {
            TryBreak();
        }

        public void Break(Vector2 impactPoint)
        {
            TryBreak(impactPoint);
        }

        public bool TryBreak()
        {
            return TryBreakInternal(null);
        }

        /// <summary>
        /// Schedules a break around a world-space impact point. Fracture lines
        /// radiate from the hit and fragment impulses travel away from it. The
        /// completed result is delivered through OnBroken/Broken after the
        /// two-stage job pipeline finishes on subsequent fixed updates.
        /// </summary>
        public bool TryBreak(Vector2 impactPoint)
        {
            return TryBreakInternal(impactPoint);
        }

        private bool TryBreakInternal(Vector2? impactPoint)
        {
            if (m_HasBroken ||
                spriteRenderer == null ||
                spriteRenderer.sprite == null)
            {
                return false;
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
                return false;
            }

            if (!TryBeginPartition(
                    sourcePixels,
                    width,
                    height,
                    sourceSprite,
                    impactPoint))
            {
                return false;
            }

            m_HasBroken = true;
            return true;
        }

        private void CompletePendingPartition(PendingPartition pending)
        {
            bool retainPending = false;
            try
            {
                pending.Handle.Complete();
                int actualPieceCount = pending.ActualPieceCount[0];
                if (actualPieceCount < MinimumPieceCount)
                {
                    m_HasBroken = false;
                    return;
                }

                if (!pending.CropsScheduled)
                {
                    SchedulePendingCrops(pending, actualPieceCount);
                    retainPending = true;
                    return;
                }

                FragmentPixelData[] fragmentPixelData =
                    ReadPendingFragmentPixels(pending, actualPieceCount);
                Vector3[] breakEffectPositions =
                    ReadPendingBreakEffectPositions(pending);
                FinalizeBreak(
                    pending.SourceSprite,
                    pending.ImpactPoint,
                    actualPieceCount,
                    fragmentPixelData,
                    breakEffectPositions);
            }
            catch (Exception exception)
            {
                m_HasBroken = false;
                Debug.LogException(exception, this);
            }
            finally
            {
                if (!retainPending)
                {
                    if (ReferenceEquals(m_PendingPartition, pending))
                        m_PendingPartition = null;
                    pending.Dispose();
                }
            }
        }

        private static void SchedulePendingCrops(
            PendingPartition pending,
            int actualPieceCount)
        {
            pending.CroppedPixels =
                new NativeArray<Color32>[actualPieceCount];
            pending.ColliderEdges =
                new NativeArray<byte>[actualPieceCount];
            pending.TraceVertices =
                new NativeList<int2>[actualPieceCount];
            pending.ColliderVertices =
                new NativeList<float2>[actualPieceCount];
            pending.PathRanges =
                new NativeList<int2>[actualPieceCount];
            JobHandle colliderHandle = default;
            for (int pieceIndex = 0;
                 pieceIndex < actualPieceCount;
                 pieceIndex++)
            {
                int4 pieceBounds = pending.Bounds[pieceIndex];
                int cropWidth = math.max(1, pieceBounds.z - pieceBounds.x);
                int cropHeight = math.max(1, pieceBounds.w - pieceBounds.y);
                pending.CroppedPixels[pieceIndex] =
                    new NativeArray<Color32>(
                        cropWidth * cropHeight,
                        Allocator.Persistent,
                        NativeArrayOptions.UninitializedMemory);
                JobHandle pieceHandle = new CropFragmentPixelsJob
                {
                    SourcePixels = pending.SourceNativePixels,
                    Labels = pending.Labels,
                    PieceIndex = pieceIndex,
                    SourceWidth = pending.Width,
                    CropOffset = pieceBounds.xy,
                    CropWidth = cropWidth,
                    CroppedPixels = pending.CroppedPixels[pieceIndex]
                }.Schedule(
                    pending.CroppedPixels[pieceIndex].Length,
                    64);
                int maximumEdges = cropWidth * cropHeight * 4;
                pending.ColliderEdges[pieceIndex] =
                    new NativeArray<byte>(
                        (cropWidth + 1) * (cropHeight + 1),
                        Allocator.Persistent);
                pending.TraceVertices[pieceIndex] =
                    new NativeList<int2>(maximumEdges, Allocator.Persistent);
                pending.ColliderVertices[pieceIndex] =
                    new NativeList<float2>(maximumEdges, Allocator.Persistent);
                pending.PathRanges[pieceIndex] =
                    new NativeList<int2>(
                        cropWidth * cropHeight,
                        Allocator.Persistent);
                float2 spriteSize = new float2(cropWidth, cropHeight) /
                    pending.SourceSprite.pixelsPerUnit;
                JobHandle pathHandle = new PixelColliderPathJob
                {
                    Pixels = pending.CroppedPixels[pieceIndex],
                    TextureWidth = cropWidth,
                    TextureHeight = cropHeight,
                    TextureRectMin = int2.zero,
                    TextureRectSize = new int2(cropWidth, cropHeight),
                    SpriteBoundsMin = -spriteSize * 0.5f,
                    SpriteBoundsSize = spriteSize,
                    FlipX = pending.FlipX,
                    FlipY = pending.FlipY,
                    Edges = pending.ColliderEdges[pieceIndex],
                    TraceVertices = pending.TraceVertices[pieceIndex],
                    ColliderVertices = pending.ColliderVertices[pieceIndex],
                    PathRanges = pending.PathRanges[pieceIndex]
                }.Schedule(pieceHandle);
                colliderHandle = JobHandle.CombineDependencies(
                    colliderHandle,
                    pathHandle);
            }

            pending.Handle = colliderHandle;
            pending.CropsScheduled = true;
            JobHandle.ScheduleBatchedJobs();
        }

        private static FragmentPixelData[] ReadPendingFragmentPixels(
            PendingPartition pending,
            int actualPieceCount)
        {
            var result = new FragmentPixelData[actualPieceCount];
            for (int pieceIndex = 0;
                 pieceIndex < actualPieceCount;
                 pieceIndex++)
            {
                int4 pieceBounds = pending.Bounds[pieceIndex];
                int cropWidth = math.max(1, pieceBounds.z - pieceBounds.x);
                int cropHeight = math.max(1, pieceBounds.w - pieceBounds.y);
                result[pieceIndex] = new FragmentPixelData(
                    pending.CroppedPixels[pieceIndex].ToArray(),
                    cropWidth,
                    cropHeight,
                    pieceBounds.xy,
                    pending.OpaquePixelCounts[pieceIndex],
                    ReadColliderPaths(pending, pieceIndex));
            }

            return result;
        }

        private static Vector2[][] ReadColliderPaths(
            PendingPartition pending,
            int pieceIndex)
        {
            NativeList<int2> ranges = pending.PathRanges[pieceIndex];
            NativeList<float2> vertices = pending.ColliderVertices[pieceIndex];
            var result = new Vector2[ranges.Length][];
            for (int pathIndex = 0; pathIndex < ranges.Length; pathIndex++)
            {
                int2 range = ranges[pathIndex];
                var path = new Vector2[range.y];
                for (int pointIndex = 0; pointIndex < range.y; pointIndex++)
                {
                    float2 point = vertices[range.x + pointIndex];
                    path[pointIndex] = new Vector2(point.x, point.y);
                }
                result[pathIndex] = path;
            }

            return result;
        }

        private static Vector3[] ReadPendingBreakEffectPositions(
            PendingPartition pending)
        {
            var result = new Vector3[pending.BreakEffectPositions.Length];
            for (int i = 0; i < result.Length; i++)
            {
                float2 point = pending.BreakEffectPositions[i];
                result[i] = new Vector3(
                    point.x,
                    point.y,
                    pending.BreakEffectZ);
            }

            return result;
        }

        private void FinalizeBreak(
            Sprite sourceSprite,
            Vector2? impactPoint,
            int actualPieceCount,
            FragmentPixelData[] fragmentPixelData,
            Vector3[] breakEffectPositions)
        {
            List<GameObject> fragments = ListPool<GameObject>.Get();
            try
            {
                int sourceOpaquePixelCount = 0;
                for (int i = 0; i < fragmentPixelData.Length; i++)
                    sourceOpaquePixelCount += fragmentPixelData[i].OpaquePixelCount;

                Rigidbody2D sourceBody = GetComponent<Rigidbody2D>();
                Collider2D sourceCollider = GetComponent<Collider2D>();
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
                        sourceCollider,
                        impactPoint);
                    fragments.Add(fragment);
                }

                ConfigureSiblingCollisions(fragments);

                var result = new FractureBreakResult(
                    fragments.ToArray(),
                    breakEffectPositions);
                onBroken?.Invoke(result);
                Broken?.Invoke(this, result);
                ReplaceOriginal();
            }
            catch (Exception exception)
            {
                m_HasBroken = false;
                for (int i = 0; i < fragments.Count; i++)
                {
                    if (fragments[i] != null)
                        Destroy(fragments[i]);
                }

                Debug.LogException(exception, this);
            }
            finally
            {
                ListPool<GameObject>.Release(fragments);
            }
        }

        private bool TryBeginPartition(
            Color32[] sourcePixels,
            int width,
            int height,
            Sprite sourceSprite,
            Vector2? impactPoint)
        {
            Vector2Int countRange = PieceCountRange;
            int requestedPieces = Mathf.Min(
                Random.Range(countRange.x, countRange.y + 1),
                sourcePixels.Length);
            int processingPixelSize = Mathf.Max(
                FracturePixelSize,
                Mathf.CeilToInt(
                    Mathf.Max(width, height) /
                    (float)MaximumFractureGridDimension));
            int gridWidth = Mathf.CeilToInt(width / (float)processingPixelSize);
            int gridHeight = Mathf.CeilToInt(height / (float)processingPixelSize);
            int gridLength = gridWidth * gridHeight;
            var pending = new PendingPartition
            {
                Width = width,
                Height = height,
                SourceSprite = sourceSprite,
                ImpactPoint = impactPoint,
                FlipX = spriteRenderer.flipX,
                FlipY = spriteRenderer.flipY,
                Pixels = new NativeArray<Color32>(
                    gridLength,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                Labels = new NativeArray<int>(
                    sourcePixels.Length,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                GridLabels = new NativeArray<int>(
                    gridLength,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                Seeds = new NativeArray<int>(
                    requestedPieces,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                ActualPieceCount = new NativeArray<int>(
                    1,
                    Allocator.Persistent),
                FrontierBucketHeads = new NativeArray<int>(
                    SpriteFracturePartitionJob.FrontierBucketCapacity,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                FrontierNext = new NativeArray<int>(
                    gridLength,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                Bounds = new NativeArray<int4>(
                    requestedPieces,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                OpaquePixelCounts = new NativeArray<int>(
                    requestedPieces,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory),
                SourceNativePixels = new NativeArray<Color32>(
                    sourcePixels,
                    Allocator.Persistent),
                BreakEffectPositions = new NativeList<float2>(
                    width * height,
                    Allocator.Persistent),
                BreakEffectZ = transform.position.z
            };

            bool hasImpact = impactPoint.HasValue;
            int2 sourceImpactPixel = hasImpact
                ? WorldToPixel(impactPoint.Value, sourceSprite, width, height)
                : default;
            int2 impactPixel = sourceImpactPixel / processingPixelSize;

            JobHandle buildGridHandle = new BuildFractureGridJob
            {
                SourcePixels = pending.SourceNativePixels,
                SourceWidth = width,
                SourceHeight = height,
                GridWidth = gridWidth,
                PixelSize = processingPixelSize,
                GridPixels = pending.Pixels
            }.Schedule(gridLength, 32);

            var job = new SpriteFracturePartitionJob
            {
                Pixels = pending.Pixels,
                Width = gridWidth,
                Height = gridHeight,
                RequestedPieceCount = requestedPieces,
                RandomSeed = (uint)(GetEntityId().GetHashCode() * Random.Range(0, 1987) ^ Time.frameCount),
                Jaggedness = CrackJaggedness,
                FracturePixelSize = 1,
                HasImpact = hasImpact ? (byte)1 : (byte)0,
                ImpactPixel = impactPixel,
                Labels = pending.GridLabels,
                Seeds = pending.Seeds,
                ActualPieceCount = pending.ActualPieceCount,
                FrontierBucketHeads = pending.FrontierBucketHeads,
                FrontierNext = pending.FrontierNext
            };

            try
            {
                JobHandle partitionHandle = job.Schedule(buildGridHandle);
                JobHandle expandHandle = new ExpandFractureLabelsJob
                {
                    SourcePixels = pending.SourceNativePixels,
                    GridLabels = pending.GridLabels,
                    SourceWidth = width,
                    GridWidth = gridWidth,
                    PixelSize = processingPixelSize,
                    Labels = pending.Labels
                }.Schedule(sourcePixels.Length, 128, partitionHandle);
                JobHandle boundsHandle = new FragmentBoundsJob
                {
                    Pixels = pending.SourceNativePixels,
                    Labels = pending.Labels,
                    Width = width,
                    Height = height,
                    Bounds = pending.Bounds,
                    OpaquePixelCounts = pending.OpaquePixelCounts
                }.Schedule(requestedPieces, 1, expandHandle);
                Bounds sourceBounds = sourceSprite.bounds;
                JobHandle crackHandle = new SpriteCrackSampleJob
                {
                    Labels = pending.Labels,
                    Width = width,
                    Height = height,
                    SpriteBoundsMin = new float2(
                        sourceBounds.min.x,
                        sourceBounds.min.y),
                    SpriteBoundsSize = new float2(
                        sourceBounds.size.x,
                        sourceBounds.size.y),
                    LocalToWorld = transform.localToWorldMatrix,
                    MinimumWorldSpacing = BreakEffectPositionSpacing,
                    WorldPositions = pending.BreakEffectPositions
                }.Schedule(expandHandle);
                pending.Handle = JobHandle.CombineDependencies(
                    boundsHandle,
                    crackHandle);
                JobHandle.ScheduleBatchedJobs();
                m_PendingPartition = pending;
                return true;
            }
            catch
            {
                pending.Dispose();
                throw;
            }
        }

        private GameObject CreateFragment(
            Sprite sourceSprite,
            FragmentPixelData pixelData,
            int pieceIndex,
            int actualPieceCount,
            int sourceOpaquePixelCount,
            Rigidbody2D sourceBody,
            Collider2D sourceCollider,
            Vector2? impactPoint)
        {
            var fragment = new GameObject(
                $"{gameObject.name} Fragment {pieceIndex + 1}");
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
            Sprite sprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, pixelData.Width, pixelData.Height),
                new Vector2(0.5f, 0.5f),
                sourceSprite.pixelsPerUnit,
                0,
                SpriteMeshType.FullRect,
                Vector4.zero);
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
            var runtimeAssets = fragment.AddComponent<RuntimeFractureFragment>();
            runtimeAssets.SetAssets(sprite, texture);

            PolygonCollider2D collider = BuildCollider(
                fragment,
                pixelData.ColliderPaths,
                pixelData.Width,
                pixelData.Height,
                sprite.bounds,
                sourceCollider,
                ColliderSimplificationPixels);
            Rigidbody2D body = CreateBody(
                fragment,
                sourceBody,
                pixelData.OpaquePixelCount,
                sourceOpaquePixelCount);
            ApplyFragmentBehaviours(fragment);
            ApplySeparationImpulse(
                body,
                pixelData.Pixels,
                pixelData.Width,
                pixelData.Height,
                sprite,
                pieceIndex,
                actualPieceCount,
                impactPoint);

            if (collider.pathCount == 0)
                collider.enabled = false;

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
            texture.Apply(false, false);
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

        private static PolygonCollider2D BuildCollider(
            GameObject fragment,
            Vector2[][] paths,
            int width,
            int height,
            Bounds spriteBounds,
            Collider2D sourceCollider,
            float simplificationPixels)
        {
            PolygonCollider2D collider =
                fragment.AddComponent<PolygonCollider2D>();
            collider.pathCount = paths.Length;
            float localPixelSize = Mathf.Min(
                spriteBounds.size.x / width,
                spriteBounds.size.y / height);
            float simplificationTolerance =
                simplificationPixels * localPixelSize;
            for (int pathIndex = 0; pathIndex < paths.Length; pathIndex++)
            {
                collider.SetPath(
                    pathIndex,
                    SimplifyClosedPath(
                        paths[pathIndex],
                        simplificationTolerance));
            }

            if (sourceCollider != null)
            {
                collider.sharedMaterial = sourceCollider.sharedMaterial;
                collider.isTrigger = sourceCollider.isTrigger;
                collider.usedByEffector = sourceCollider.usedByEffector;
            }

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

        private Rigidbody2D CreateBody(
            GameObject fragment,
            Rigidbody2D source,
            int fragmentOpaquePixelCount,
            int sourceOpaquePixelCount)
        {
            if (!createRigidbodies && source == null)
                return null;

            Rigidbody2D body = fragment.AddComponent<Rigidbody2D>();
            if (source == null)
                return body;

            body.bodyType = source.bodyType;
            body.simulated = source.simulated;
            body.useAutoMass = source.useAutoMass;
            if (!source.useAutoMass)
            {
                float massRatio = fragmentOpaquePixelCount /
                    (float)Mathf.Max(1, sourceOpaquePixelCount);
                body.mass = Mathf.Max(0.0001f, source.mass * massRatio);
            }
            body.gravityScale = source.gravityScale;
            body.linearDamping = source.linearDamping;
            body.angularDamping = source.angularDamping;
            body.linearVelocity = source.linearVelocity;
            body.angularVelocity = source.angularVelocity;
            body.collisionDetectionMode = source.collisionDetectionMode;
            body.sleepMode = source.sleepMode;
            body.interpolation = source.interpolation;
            body.constraints = source.constraints;
            return body;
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

            if ((fragmentBehaviours & FragmentBehaviours.Despawn) != 0)
            {
                fragment.GetComponent<RuntimeFractureFragment>()
                    .DespawnAfter(FragmentLifetime);
            }
        }

        private void ConfigureSiblingCollisions(
            IReadOnlyList<GameObject> fragments)
        {
            if (fragmentsCollideWithEachOther)
                return;

            for (int firstIndex = 0;
                 firstIndex < fragments.Count;
                 firstIndex++)
            {
                Collider2D first =
                    fragments[firstIndex].GetComponent<Collider2D>();
                if (first == null || !first.enabled)
                    continue;

                for (int secondIndex = firstIndex + 1;
                     secondIndex < fragments.Count;
                     secondIndex++)
                {
                    Collider2D second =
                        fragments[secondIndex].GetComponent<Collider2D>();
                    if (second != null && second.enabled)
                        Physics2D.IgnoreCollision(first, second, true);
                }
            }
        }

        private void CopyConfigurationFrom(BreakableObject source)
        {
            minimumPieceCount = source.minimumPieceCount;
            maximumPieceCount = source.maximumPieceCount;
            crackJaggedness = source.crackJaggedness;
            fracturePixelSize = source.fracturePixelSize;
            fragmentBehaviours = source.fragmentBehaviours;
            fragmentLifetime = source.fragmentLifetime;
            createRigidbodies = source.createRigidbodies;
            fragmentsCollideWithEachOther =
                source.fragmentsCollideWithEachOther;
            colliderSimplificationPixels =
                source.colliderSimplificationPixels;
            separationImpulse = source.separationImpulse;
            angularSeparationImpulse = source.angularSeparationImpulse;
            breakEffectPositionSpacing = source.breakEffectPositionSpacing;
            destroyOriginalObject = source.destroyOriginalObject;
        }

        private void ApplySeparationImpulse(
            Rigidbody2D body,
            Color32[] fragmentPixels,
            int width,
            int height,
            Sprite sourceSprite,
            int pieceIndex,
            int actualPieceCount,
            Vector2? impactPoint)
        {
            if (body == null ||
                body.bodyType != RigidbodyType2D.Dynamic ||
                SeparationImpulse <= 0f)
            {
                return;
            }

            Vector2 centroid = CalculateCentroid(fragmentPixels, width, height);
            if (spriteRenderer.flipX)
                centroid.x = 1f - centroid.x;
            if (spriteRenderer.flipY)
                centroid.y = 1f - centroid.y;

            Vector2 localOffset = sourceSprite.bounds.min +
                Vector3.Scale(centroid, sourceSprite.bounds.size);
            Vector2 direction;
            if (impactPoint.HasValue)
            {
                Vector2 fragmentWorldPosition =
                    transform.TransformPoint(localOffset);
                direction = (fragmentWorldPosition - impactPoint.Value).normalized;
            }
            else
            {
                direction = transform.TransformVector(localOffset).normalized;
            }

            if (direction.sqrMagnitude < Mathf.Epsilon)
            {
                float angle = pieceIndex * Mathf.PI * 2f / actualPieceCount;
                direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }

            body.AddForce(direction * SeparationImpulse, ForceMode2D.Impulse);
            if (AngularSeparationImpulse > 0f)
            {
                float spinDirection = (pieceIndex & 1) == 0 ? 1f : -1f;
                float spinVariation = 0.65f +
                    Mathf.Abs(Mathf.Sin((pieceIndex + 1) * 2.17f)) * 0.35f;
                body.AddTorque(
                    spinDirection * AngularSeparationImpulse * spinVariation,
                    ForceMode2D.Impulse);
            }
        }

        private int2 WorldToPixel(
            Vector2 worldPoint,
            Sprite sourceSprite,
            int width,
            int height)
        {
            Vector2 localPoint = transform.InverseTransformPoint(worldPoint);
            Bounds bounds = sourceSprite.bounds;
            float normalizedX = Mathf.InverseLerp(
                bounds.min.x,
                bounds.max.x,
                localPoint.x);
            float normalizedY = Mathf.InverseLerp(
                bounds.min.y,
                bounds.max.y,
                localPoint.y);

            if (spriteRenderer.flipX)
                normalizedX = 1f - normalizedX;
            if (spriteRenderer.flipY)
                normalizedY = 1f - normalizedY;

            return new int2(
                Mathf.Clamp(Mathf.FloorToInt(normalizedX * width), 0, width - 1),
                Mathf.Clamp(Mathf.FloorToInt(normalizedY * height), 0, height - 1));
        }

        private void ReplaceOriginal()
        {
            if (destroyOriginalObject)
            {
                Destroy(gameObject);
                return;
            }

            spriteRenderer.enabled = false;
            foreach (Collider2D collider in GetComponents<Collider2D>())
                collider.enabled = false;

            Rigidbody2D body = GetComponent<Rigidbody2D>();
            if (body != null)
                body.simulated = false;

            enabled = false;
        }

        private static Vector2 CalculateCentroid(
            Color32[] pixels,
            int width,
            int height)
        {
            Vector2 sum = Vector2.zero;
            int count = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a == 0)
                    continue;

                sum += new Vector2(
                    (i % width + 0.5f) / width,
                    (i / width + 0.5f) / height);
                count++;
            }

            return count > 0 ? sum / count : new Vector2(0.5f, 0.5f);
        }

        private static bool TryReadSpritePixels(
            Sprite sprite,
            out Color32[] pixels,
            out int width,
            out int height)
        {
            Rect rect = sprite.textureRect;
            int rectX = Mathf.RoundToInt(rect.x);
            int rectY = Mathf.RoundToInt(rect.y);
            width = Mathf.RoundToInt(rect.width);
            height = Mathf.RoundToInt(rect.height);
            pixels = null;

            if (width <= 0 || height <= 0)
                return false;

            var fullTexturePixels = new NativeArray<Color32>(
                sprite.texture.width * sprite.texture.height,
                Allocator.Temp,
                NativeArrayOptions.UninitializedMemory);
            if (!TexturePixelReader.CopyTo(sprite.texture, fullTexturePixels))
            {
                fullTexturePixels.Dispose();
                return false;
            }

            try
            {
                pixels = new Color32[width * height];
                for (int y = 0; y < height; y++)
                {
                    int sourceStart = (rectY + y) * sprite.texture.width + rectX;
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
