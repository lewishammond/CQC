using System.Collections.Generic;
using CQC.Game.ExecutionOrder;
using CQC.Game.Physics;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace CQC.Game.Destruction
{
    [SchedulesJobs]
    public partial class DestructionObject
    {
        private readonly List<RunningCollisionJob> runningCollisionJobs = new();

        private NativeArray<Color32> workingPixels;
        // Same size as workingPixels when the sprite has a _HeightMap, otherwise empty.
        private NativeArray<Color32> workingHeights;
        private NativeArray<byte> colliderEdges;
        private NativeList<int2> contourTraceVertices;
        private NativeList<float2> colliderVertices;
        private NativeList<int2> colliderPathRanges;
        private NativeArray<byte> opaqueRegionVisited;
        private NativeArray<int> opaqueRegionQueue;
        private NativeArray<int> opaqueRegionCount;
        private JobHandle lastPixelMutationHandle;
        private JobHandle colliderPathHandle;
        private JobHandle opaqueRegionHandle;
        private bool colliderPathScheduled;
        private bool opaqueRegionScheduled;
        private int previousOpaqueRegionCount;

        private struct RunningCollisionJob
        {
            public NativeArray<TextureCollisionPoint> Output;
            public NativeArray<int> DestroyedPixelCount;
            public Vector2 ImpactNormal;
            public Vector2 CarrierVelocity;
            // A body that stays at the contact (a ramming ship) rather than a spent projectile.
            public bool Rammed;
        }

        private void ScheduleDestruction(Vector2 worldPoint, Vector2 impactNormal, Vector2 carrierVelocity = default, float holeScale = 1f, bool rammed = false)
        {
            if (!workingPixels.IsCreated)
                BeginDestructionBatch(spriteRenderer.sprite);

            // The hit is mapped into the sprite through the Transform, which an off-screen spinning rock leaves stale.
            if (m_Pose != null)
                PhysicsTransformSync.SyncIfNotWritten(m_Pose.body);

            JobHandle dependency = colliderPathScheduled
                ? CompleteOutputDependency()
                : lastPixelMutationHandle;

            if (!CreateCollisionPixelJob(
                    worldPoint,
                    workingPixels,
                    dependency,
                    out NativeArray<TextureCollisionPoint> output,
                    out JobHandle collisionFindHandle))
            {
                if (runningCollisionJobs.Count == 0)
                    DisposeBatchBuffers();

                return;
            }

            if (!CreateHoleJob(
                    output,
                    workingPixels,
                    m_DestructionMap,
                    collisionFindHandle,
                    holeScale,
                    impactNormal,
                    rammed,
                    out NativeArray<int> destroyedPixelCount,
                    out JobHandle holeJobHandle))
            {
                collisionFindHandle.Complete();
                output.Dispose();
                destroyedPixelCount.Dispose();

                if (runningCollisionJobs.Count == 0)
                    DisposeBatchBuffers();

                return;
            }

            lastPixelMutationHandle = holeJobHandle;
            colliderPathHandle = CreateColliderPathJob(
                workingPixels,
                holeJobHandle);
            if (!colliderPathScheduled)
                DestructionObjectTicker.Add(this);
            colliderPathScheduled = true;
            if (detectSevering && opaqueRegionCount.IsCreated)
            {
                opaqueRegionHandle =
                    CreateOpaqueRegionCountJob().Schedule(holeJobHandle);
                opaqueRegionScheduled = true;
            }

            runningCollisionJobs.Add(new RunningCollisionJob
            {
                Output = output,
                DestroyedPixelCount = destroyedPixelCount,
                ImpactNormal = impactNormal.sqrMagnitude > Mathf.Epsilon
                    ? impactNormal.normalized
                    : Vector2.up,
                CarrierVelocity = carrierVelocity,
                Rammed = rammed
            });
        }

        private void BeginDestructionBatch(Sprite sprite)
        {
            Rect textureRect = sprite.textureRect;
            int rectWidth = Mathf.RoundToInt(textureRect.width);
            int rectHeight = Mathf.RoundToInt(textureRect.height);
            int cellCount = math.max(1, rectWidth * rectHeight);
            int maximumBoundaryEdges = cellCount * 4;

            workingPixels = new NativeArray<Color32>(
                sprite.texture.width * sprite.texture.height,
                Allocator.Persistent,
                NativeArrayOptions.UninitializedMemory);
            if (!TexturePixelReader.CopyTo(sprite.texture, workingPixels))
            {
                workingPixels.Dispose();
                workingPixels = default;
                return;
            }
            BeginHeightBatch(sprite);
            colliderEdges = new NativeArray<byte>(
                math.max(1, (rectWidth + 1) * (rectHeight + 1)),
                Allocator.Persistent,
                NativeArrayOptions.UninitializedMemory);
            contourTraceVertices = new NativeList<int2>(
                maximumBoundaryEdges,
                Allocator.Persistent);
            colliderVertices = new NativeList<float2>(
                maximumBoundaryEdges,
                Allocator.Persistent);
            colliderPathRanges = new NativeList<int2>(
                cellCount,
                Allocator.Persistent);
            lastPixelMutationHandle = default;
            colliderPathHandle = default;
            opaqueRegionHandle = default;
            colliderPathScheduled = false;
            opaqueRegionScheduled = false;

            if (detectSevering)
            {
                opaqueRegionVisited = new NativeArray<byte>(
                    cellCount,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory);
                opaqueRegionQueue = new NativeArray<int>(
                    cellCount,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory);
                opaqueRegionCount = new NativeArray<int>(
                    1,
                    Allocator.Persistent);

                OpaquePixelRegionCountJob initialRegionJob =
                    CreateOpaqueRegionCountJob();
                initialRegionJob.Execute();
                previousOpaqueRegionCount = opaqueRegionCount[0];
            }
        }

        private void BeginHeightBatch(Sprite sprite)
        {
            if (HeightMapSource.TryGetHeightTexture(spriteRenderer, out Texture2D heightTexture))
            {
                workingHeights = new NativeArray<Color32>(
                    workingPixels.Length,
                    Allocator.Persistent,
                    NativeArrayOptions.UninitializedMemory);
                if (HeightMapSource.CopyHeights(heightTexture, workingHeights))
                    return;

                workingHeights.Dispose();
            }

            // Jobs need a valid container, so an empty one means "no height map".
            workingHeights = new NativeArray<Color32>(0, Allocator.Persistent);
        }

        private bool CreateHoleJob(
            NativeArray<TextureCollisionPoint> output,
            NativeArray<Color32> pixels,
            DestructionMap destructionMap,
            JobHandle dependency,
            float holeScale,
            Vector2 impactNormal,
            bool rammed,
            out NativeArray<int> destroyedPixelCount,
            out JobHandle jobHandle)
        {
            Sprite sprite = spriteRenderer.sprite;
            Rect textureRect = sprite.textureRect;
            Bounds bounds = sprite.bounds;
            Transform spriteTransform = spriteRenderer.transform;
            destroyedPixelCount = new NativeArray<int>(
                1,
                Allocator.Persistent,
                NativeArrayOptions.UninitializedMemory);

            var holeJob = new TextureHoleFromCollisionJob
            {
                CollisionResult = output,
                Radius = settings.DestructionRadius * DestructionMultiplier * holeScale,
                WorldPixelSize =
                    settings.DestructionPixelSize * DestructionMultiplier,
                WorldToLocal = spriteTransform.worldToLocalMatrix,
                LocalToWorld = spriteTransform.localToWorldMatrix,
                SpriteBoundsMin = new float2(bounds.min.x, bounds.min.y),
                SpriteBoundsSize = new float2(bounds.size.x, bounds.size.y),
                TextureRectMin = new int2(
                    Mathf.RoundToInt(textureRect.x),
                    Mathf.RoundToInt(textureRect.y)),
                TextureRectSize = new int2(
                    Mathf.RoundToInt(textureRect.width),
                    Mathf.RoundToInt(textureRect.height)),
                TextureWidth = sprite.texture.width,
                TextureHeight = sprite.texture.height,
                DestructionMap = destructionMap.Pixels,
                DestructionMapSize = destructionMap.Size,
                BrowningColor = settings.BrowningColor,
                BrowningStrength =
                    settings.BrowningStrength * DestructionMultiplier,
                BrowningRadius =
                    settings.BrowningRadius * DestructionMultiplier,
                CraterDepth = settings.CraterDepth * DestructionMultiplier,
                CraterRadius = settings.CraterRadius * DestructionMultiplier,
                FlipX = spriteRenderer.flipX,
                FlipY = spriteRenderer.flipY,
                Pixels = pixels,
                Heights = workingHeights,
                DestroyedPixelCount = destroyedPixelCount,
                KeepConnected = keepConnected,
                random = Unity.Mathematics.Random.CreateFromIndex(Time.timeAsRational.Ticks.Numerator),
                EdgeRoughness = rammed ? settings.CollisionEdgeRoughness : settings.EdgeRoughness,
                // A collision gouges along the surface it struck.
                Elongation = rammed ? settings.CollisionElongation : 1f,
                ElongationAxis = new float2(-impactNormal.y, impactNormal.x)
            };

            jobHandle = holeJob.Schedule(dependency);
            return true;
        }

        private JobHandle CreateColliderPathJob(
            NativeArray<Color32> pixels,
            JobHandle dependency)
        {
            Sprite sprite = spriteRenderer.sprite;
            Rect textureRect = sprite.textureRect;
            Bounds bounds = sprite.bounds;

            var colliderPathJob = new PixelColliderPathJob
            {
                Pixels = pixels,
                TextureWidth = sprite.texture.width,
                TextureHeight = sprite.texture.height,
                TextureRectMin = new int2(
                    Mathf.RoundToInt(textureRect.x),
                    Mathf.RoundToInt(textureRect.y)),
                TextureRectSize = new int2(
                    Mathf.RoundToInt(textureRect.width),
                    Mathf.RoundToInt(textureRect.height)),
                SpriteBoundsMin = new float2(bounds.min.x, bounds.min.y),
                SpriteBoundsSize = new float2(bounds.size.x, bounds.size.y),
                FlipX = spriteRenderer.flipX,
                FlipY = spriteRenderer.flipY,
                Edges = colliderEdges,
                TraceVertices = contourTraceVertices,
                ColliderVertices = colliderVertices,
                PathRanges = colliderPathRanges
            };

            return colliderPathJob.Schedule(dependency);
        }

        private OpaquePixelRegionCountJob CreateOpaqueRegionCountJob()
        {
            Sprite sprite = spriteRenderer.sprite;
            Rect textureRect = sprite.textureRect;

            return new OpaquePixelRegionCountJob
            {
                Pixels = workingPixels,
                TextureWidth = sprite.texture.width,
                TextureHeight = sprite.texture.height,
                TextureRectMin = new int2(
                    Mathf.RoundToInt(textureRect.x),
                    Mathf.RoundToInt(textureRect.y)),
                TextureRectSize = new int2(
                    Mathf.RoundToInt(textureRect.width),
                    Mathf.RoundToInt(textureRect.height)),
                Visited = opaqueRegionVisited,
                Queue = opaqueRegionQueue,
                RegionCount = opaqueRegionCount
            };
        }

        private bool CompleteScheduledDestruction()
        {
            if (!colliderPathScheduled)
                return false;

            CompleteOutputDependency().Complete();
            return true;
        }

        private JobHandle CompleteOutputDependency()
        {
            return opaqueRegionScheduled
                ? JobHandle.CombineDependencies(
                    colliderPathHandle,
                    opaqueRegionHandle)
                : colliderPathHandle;
        }

        private bool UpdateOpaqueRegionCount()
        {
            if (!opaqueRegionScheduled || !opaqueRegionCount.IsCreated)
                return false;

            int currentRegionCount = opaqueRegionCount[0];
            bool wasSevered = currentRegionCount > previousOpaqueRegionCount;
            previousOpaqueRegionCount = currentRegionCount;
            return wasSevered;
        }

        private void CompleteAndDisposeDestructionJobs()
        {
            if (workingPixels.IsCreated)
            {
                if (colliderPathScheduled)
                {
                    CompleteOutputDependency().Complete();
                    UpdateOpaqueRegionCount();
                }
                else
                    lastPixelMutationHandle.Complete();
            }

            DisposeDestructionJobs();
        }

        private void DisposeDestructionJobs()
        {
            for (int i = 0; i < runningCollisionJobs.Count; i++)
            {
                NativeArray<TextureCollisionPoint> output =
                    runningCollisionJobs[i].Output;

                if (output.IsCreated)
                    output.Dispose();

                NativeArray<int> destroyedPixelCount =
                    runningCollisionJobs[i].DestroyedPixelCount;
                if (destroyedPixelCount.IsCreated)
                    destroyedPixelCount.Dispose();
            }

            runningCollisionJobs.Clear();
            DisposeBatchBuffers();
        }

        private void DisposeBatchBuffers()
        {
            if (workingPixels.IsCreated)
                workingPixels.Dispose();

            if (workingHeights.IsCreated)
                workingHeights.Dispose();

            if (colliderEdges.IsCreated)
                colliderEdges.Dispose();

            if (contourTraceVertices.IsCreated)
                contourTraceVertices.Dispose();

            if (colliderVertices.IsCreated)
                colliderVertices.Dispose();

            if (colliderPathRanges.IsCreated)
                colliderPathRanges.Dispose();

            if (opaqueRegionVisited.IsCreated)
                opaqueRegionVisited.Dispose();

            if (opaqueRegionQueue.IsCreated)
                opaqueRegionQueue.Dispose();

            if (opaqueRegionCount.IsCreated)
                opaqueRegionCount.Dispose();

            lastPixelMutationHandle = default;
            colliderPathHandle = default;
            opaqueRegionHandle = default;
            colliderPathScheduled = false;
            opaqueRegionScheduled = false;
        }
    }
}
