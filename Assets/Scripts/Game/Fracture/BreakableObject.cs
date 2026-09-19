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

        private readonly struct FragmentPixelData
        {
            public FragmentPixelData(
                Color32[] pixels,
                int width,
                int height,
                int2 offset,
                int opaquePixelCount)
            {
                Pixels = pixels;
                Width = width;
                Height = height;
                Offset = offset;
                OpaquePixelCount = opaquePixelCount;
            }

            public Color32[] Pixels { get; }
            public int Width { get; }
            public int Height { get; }
            public int2 Offset { get; }
            public int OpaquePixelCount { get; }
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
        /// Breaks the sprite around a world-space impact point. Fracture lines
        /// radiate from the hit and fragment impulses travel away from it.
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

            if (!TryPartition(
                    sourcePixels,
                    width,
                    height,
                    sourceSprite,
                    impactPoint,
                    out int[] labels,
                    out int actualPieceCount))
            {
                return false;
            }

            m_HasBroken = true;
            List<GameObject> fragments = ListPool<GameObject>.Get();
            try
            {
                FragmentPixelData[] fragmentPixelData =
                    BuildFragmentPixelData(
                        sourcePixels,
                        labels,
                        width,
                        height,
                        actualPieceCount);
                int sourceOpaquePixelCount = 0;
                for (int i = 0; i < fragmentPixelData.Length; i++)
                    sourceOpaquePixelCount += fragmentPixelData[i].OpaquePixelCount;

                Vector3[] breakEffectPositions = BuildBreakEffectPositions(
                    labels,
                    width,
                    height,
                    sourceSprite.bounds);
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
                return true;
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
                return false;
            }
            finally
            {
                ListPool<GameObject>.Release(fragments);
            }
        }

        private bool TryPartition(
            Color32[] sourcePixels,
            int width,
            int height,
            Sprite sourceSprite,
            Vector2? impactPoint,
            out int[] labels,
            out int actualPieceCount)
        {
            Vector2Int countRange = PieceCountRange;
            int requestedPieces = Mathf.Min(
                Random.Range(countRange.x, countRange.y + 1),
                sourcePixels.Length);
            using var pixels = new NativeArray<Color32>(
                sourcePixels,
                Allocator.TempJob);
            using var nativeLabels = new NativeArray<int>(
                sourcePixels.Length,
                Allocator.TempJob,
                NativeArrayOptions.UninitializedMemory);
            using var seeds = new NativeArray<int>(
                requestedPieces,
                Allocator.TempJob,
                NativeArrayOptions.UninitializedMemory);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var heap = new NativeList<FractureFrontierNode>(
                sourcePixels.Length,
                Allocator.TempJob);

            bool hasImpact = impactPoint.HasValue;
            int2 impactPixel = hasImpact
                ? WorldToPixel(impactPoint.Value, sourceSprite, width, height)
                : default;

            var job = new SpriteFracturePartitionJob
            {
                Pixels = pixels,
                Width = width,
                Height = height,
                RequestedPieceCount = requestedPieces,
                RandomSeed = (uint)(GetEntityId().GetHashCode() * Random.Range(0, 1987) ^ Time.frameCount),
                Jaggedness = CrackJaggedness,
                FracturePixelSize = FracturePixelSize,
                HasImpact = hasImpact ? (byte)1 : (byte)0,
                ImpactPixel = impactPixel,
                Labels = nativeLabels,
                Seeds = seeds,
                ActualPieceCount = count,
                Heap = heap
            };

            job.Schedule().Complete();
            actualPieceCount = count[0];
            labels = actualPieceCount >= 2
                ? nativeLabels.ToArray()
                : null;
            return labels != null;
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
                pixelData.Pixels,
                pixelData.Width,
                pixelData.Height,
                sprite.bounds,
                sourceCollider,
                spriteRenderer.flipX,
                spriteRenderer.flipY,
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
            Color32[] pixels,
            int width,
            int height,
            Bounds spriteBounds,
            Collider2D sourceCollider,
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

            PolygonCollider2D collider =
                fragment.AddComponent<PolygonCollider2D>();
            collider.pathCount = pathRanges.Length;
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

                collider.SetPath(
                    pathIndex,
                    SimplifyClosedPath(path, simplificationTolerance));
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

        private static FragmentPixelData[] BuildFragmentPixelData(
            Color32[] source,
            int[] labels,
            int width,
            int height,
            int pieceCount)
        {
            using var nativeSource = new NativeArray<Color32>(
                source,
                Allocator.TempJob);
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
                    JobHandle pieceHandle = new CropFragmentPixelsJob
                    {
                        SourcePixels = nativeSource,
                        Labels = nativeLabels,
                        PieceIndex = pieceIndex,
                        SourceWidth = width,
                        CropOffset = pieceBounds.xy,
                        CropWidth = cropWidth,
                        CroppedPixels = croppedPixels[pieceIndex]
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
                }
            }

            return result;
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
