using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction.Tests
{
    public class PixelColliderPathJobTests
    {
        [Test]
        public void Schedule_AfterHoleJob_CreatesAPhysicsHole()
        {
            const int size = 8;
            const int maximumEdges = size * size * 4;
            var pixels = new NativeArray<Color32>(
                size * size,
                Allocator.TempJob);
            var collisionResult = new NativeArray<TextureCollisionPoint>(
                1,
                Allocator.TempJob);
            var destructionMap = new NativeArray<byte>(0, Allocator.TempJob);
            var destroyedPixelCount = new NativeArray<int>(1, Allocator.TempJob);
            var edges = new NativeArray<byte>(
                (size + 1) * (size + 1),
                Allocator.TempJob);
            var traceVertices = new NativeList<int2>(
                maximumEdges,
                Allocator.TempJob);
            var colliderVertices = new NativeList<float2>(
                maximumEdges,
                Allocator.TempJob);
            var pathRanges = new NativeList<int2>(
                size * size,
                Allocator.TempJob);
            GameObject colliderObject = null;

            try
            {
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(255, 255, 255, 255);

                collisionResult[0] = new TextureCollisionPoint
                {
                    Pixel = new int2(size / 2),
                    PixelIndex = size / 2 * size + size / 2,
                    WorldPosition = float2.zero,
                    IsInside = 1
                };

                var holeJob = new TextureHoleFromCollisionJob
                {
                    CollisionResult = collisionResult,
                    Radius = 0.3f,
                    WorldPixelSize = 0.25f,
                    WorldToLocal = float4x4.identity,
                    LocalToWorld = float4x4.identity,
                    SpriteBoundsMin = new float2(-0.5f),
                    SpriteBoundsSize = new float2(1f),
                    TextureRectMin = int2.zero,
                    TextureRectSize = new int2(size),
                    TextureWidth = size,
                    TextureHeight = size,
                    DestructionMap = destructionMap,
                    DestroyedPixelCount = destroyedPixelCount,
                    random = new Unity.Mathematics.Random(1),
                    Pixels = pixels
                };
                JobHandle holeHandle = holeJob.Schedule();

                var pathJob = new PixelColliderPathJob
                {
                    Pixels = pixels,
                    TextureWidth = size,
                    TextureHeight = size,
                    TextureRectMin = int2.zero,
                    TextureRectSize = new int2(size),
                    SpriteBoundsMin = new float2(-0.5f),
                    SpriteBoundsSize = new float2(1f),
                    Edges = edges,
                    TraceVertices = traceVertices,
                    ColliderVertices = colliderVertices,
                    PathRanges = pathRanges
                };
                JobHandle pathHandle = pathJob.Schedule(holeHandle);
                pathHandle.Complete();

                Assert.That(pathRanges.Length, Is.EqualTo(2));
                Assert.That(destroyedPixelCount[0], Is.GreaterThan(0));
                Assert.That(pathRanges[0].y, Is.EqualTo(4));
                Assert.That(pathRanges[1].y, Is.EqualTo(4));

                colliderObject = new GameObject("Pixel collider job test");
                PolygonCollider2D collider =
                    colliderObject.AddComponent<PolygonCollider2D>();
                collider.pathCount = pathRanges.Length;

                for (int pathIndex = 0;
                     pathIndex < pathRanges.Length;
                     pathIndex++)
                {
                    int2 range = pathRanges[pathIndex];
                    var path = new Vector2[range.y];

                    for (int pointIndex = 0;
                         pointIndex < range.y;
                         pointIndex++)
                    {
                        float2 point = colliderVertices[range.x + pointIndex];
                        path[pointIndex] = new Vector2(point.x, point.y);
                    }

                    collider.SetPath(pathIndex, path);
                }

                Physics2D.SyncTransforms();

                Assert.That(collider.OverlapPoint(new Vector2(-0.4f, 0f)), Is.True);
                Assert.That(collider.OverlapPoint(Vector2.zero), Is.False);
            }
            finally
            {
                if (colliderObject != null)
                    Object.DestroyImmediate(colliderObject);

                pathRanges.Dispose();
                colliderVertices.Dispose();
                traceVertices.Dispose();
                edges.Dispose();
                collisionResult.Dispose();
                destroyedPixelCount.Dispose();
                destructionMap.Dispose();
                pixels.Dispose();
            }
        }
    }

    public class TextureHoleFromCollisionJobTests
    {
        private const int TextureSize = 64;
        private const float SpriteSize = 4f;

        [Test]
        public void Execute_KeepsPixelatedHoleAreaStableUnderNonUniformScale()
        {
            float unscaledArea = ExecuteAndMeasureErasedWorldArea(1f, 1f);
            float nonUniformlyScaledArea =
                ExecuteAndMeasureErasedWorldArea(4f, 1f);

            Assert.That(unscaledArea, Is.EqualTo(3f).Within(0.001f));
            Assert.That(
                nonUniformlyScaledArea,
                Is.EqualTo(unscaledArea).Within(0.001f));
        }

        private static float ExecuteAndMeasureErasedWorldArea(
            float scaleX,
            float scaleY)
        {
            var pixels = new NativeArray<Color32>(
                TextureSize * TextureSize,
                Allocator.Temp);
            var collisionResult = new NativeArray<TextureCollisionPoint>(
                1,
                Allocator.Temp);
            var destructionMap = new NativeArray<byte>(0, Allocator.Temp);
            var destroyedPixelCount = new NativeArray<int>(1, Allocator.Temp);

            try
            {
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(255, 255, 255, 255);

                collisionResult[0] = new TextureCollisionPoint
                {
                    Pixel = new int2(TextureSize / 2, TextureSize / 2),
                    PixelIndex = TextureSize / 2 * TextureSize + TextureSize / 2,
                    WorldPosition = float2.zero,
                    IsInside = 1
                };

                float4x4 localToWorld = float4x4.Scale(scaleX, scaleY, 1f);
                var job = new TextureHoleFromCollisionJob
                {
                    CollisionResult = collisionResult,
                    Radius = 1f,
                    WorldPixelSize = 0.5f,
                    WorldToLocal = math.inverse(localToWorld),
                    LocalToWorld = localToWorld,
                    SpriteBoundsMin = new float2(-SpriteSize / 2f),
                    SpriteBoundsSize = new float2(SpriteSize),
                    TextureRectMin = int2.zero,
                    TextureRectSize = new int2(TextureSize),
                    TextureWidth = TextureSize,
                    TextureHeight = TextureSize,
                    DestructionMap = destructionMap,
                    DestroyedPixelCount = destroyedPixelCount,
                    random = new Unity.Mathematics.Random(1),
                    Pixels = pixels
                };

                job.Execute();

                Assert.That(destroyedPixelCount[0], Is.GreaterThan(0));
                job.Execute();
                Assert.That(destroyedPixelCount[0], Is.Zero);

                int erasedPixelCount = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    if (pixels[i].a == 0)
                        erasedPixelCount++;
                }

                float worldPixelWidth =
                    SpriteSize / TextureSize * scaleX;
                float worldPixelHeight =
                    SpriteSize / TextureSize * scaleY;
                return erasedPixelCount * worldPixelWidth * worldPixelHeight;
            }
            finally
            {
                collisionResult.Dispose();
                destroyedPixelCount.Dispose();
                destructionMap.Dispose();
                pixels.Dispose();
            }
        }
    }
}
