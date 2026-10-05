using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction.Tests
{
    public class TextureHoleHeightMapTests
    {
        private const int TextureSize = 64;
        private const float SpriteSize = 4f;
        private const float WorldPerPixel = SpriteSize / TextureSize;
        private const byte FullHeight = 200;

        private struct HoleRun
        {
            public Color32[] Pixels;
            public Color32[] Heights;
            public int DestroyedPixelCount;
        }

        private static HoleRun Run(
            Color32[] heights,
            float craterDepth,
            float craterRadius,
            float2 hitWorld,
            int2 rectMin,
            int2 rectSize,
            bool schedule = false)
        {
            var pixels = new NativeArray<Color32>(TextureSize * TextureSize, Allocator.TempJob);
            var nativeHeights = heights != null
                ? new NativeArray<Color32>(heights, Allocator.TempJob)
                : new NativeArray<Color32>(0, Allocator.TempJob);
            var collisionResult = new NativeArray<TextureCollisionPoint>(1, Allocator.TempJob);
            var destructionMap = new NativeArray<byte>(0, Allocator.TempJob);
            var destroyedPixelCount = new NativeArray<int>(1, Allocator.TempJob);

            try
            {
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = new Color32(255, 255, 255, 255);

                float2 boundsSize = (float2)rectSize * WorldPerPixel;
                int2 hitPixel = rectMin + (int2)math.floor((hitWorld + boundsSize / 2f) / WorldPerPixel);
                collisionResult[0] = new TextureCollisionPoint
                {
                    Pixel = hitPixel,
                    PixelIndex = hitPixel.y * TextureSize + hitPixel.x,
                    WorldPosition = hitWorld,
                    IsInside = 1
                };

                var job = new TextureHoleFromCollisionJob
                {
                    CollisionResult = collisionResult,
                    Radius = 0.5f,
                    WorldPixelSize = WorldPerPixel,
                    WorldToLocal = float4x4.identity,
                    LocalToWorld = float4x4.identity,
                    SpriteBoundsMin = -boundsSize / 2f,
                    SpriteBoundsSize = boundsSize,
                    TextureRectMin = rectMin,
                    TextureRectSize = rectSize,
                    TextureWidth = TextureSize,
                    TextureHeight = TextureSize,
                    DestructionMap = destructionMap,
                    CraterDepth = craterDepth,
                    CraterRadius = craterRadius,
                    DestroyedPixelCount = destroyedPixelCount,
                    random = new Unity.Mathematics.Random(7),
                    Pixels = pixels,
                    Heights = nativeHeights
                };

                if (schedule)
                    job.Schedule().Complete();
                else
                    job.Execute();

                return new HoleRun
                {
                    Pixels = pixels.ToArray(),
                    Heights = nativeHeights.ToArray(),
                    DestroyedPixelCount = destroyedPixelCount[0]
                };
            }
            finally
            {
                pixels.Dispose();
                nativeHeights.Dispose();
                collisionResult.Dispose();
                destructionMap.Dispose();
                destroyedPixelCount.Dispose();
            }
        }

        private static HoleRun RunCentred(Color32[] heights, float craterDepth, float craterRadius, bool schedule = false)
        {
            return Run(heights, craterDepth, craterRadius, float2.zero, int2.zero, new int2(TextureSize), schedule);
        }

        private static Color32[] UniformHeights(byte value)
        {
            var heights = new Color32[TextureSize * TextureSize];
            for (int i = 0; i < heights.Length; i++)
                heights[i] = new Color32(value, value, value, 255);
            return heights;
        }

        // World distance from a pixel to the nearest destroyed pixel, or MaxValue when none were destroyed.
        private static float NearestDestroyedDistance(Color32[] pixels, int index)
        {
            int2 pixel = new int2(index % TextureSize, index / TextureSize);
            float nearestSq = float.MaxValue;
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].a != 0)
                    continue;
                float2 offset = (float2)(new int2(i % TextureSize, i / TextureSize) - pixel) * WorldPerPixel;
                nearestSq = math.min(nearestSq, math.lengthsq(offset));
            }

            return nearestSq == float.MaxValue ? float.MaxValue : math.sqrt(nearestSq);
        }

        [Test]
        public void Execute_ClearsHeightOfEveryDestroyedPixel()
        {
            HoleRun run = RunCentred(UniformHeights(FullHeight), 0.25f, 0.25f);

            Assert.That(run.DestroyedPixelCount, Is.GreaterThan(0));
            int destroyed = 0;
            for (int i = 0; i < run.Pixels.Length; i++)
            {
                if (run.Pixels[i].a != 0)
                    continue;
                destroyed++;
                Assert.That(run.Heights[i].r, Is.Zero, $"Destroyed pixel {i} kept its height.");
            }

            Assert.That(destroyed, Is.EqualTo(run.DestroyedPixelCount));
        }

        [Test]
        public void Execute_SinksSurvivingRimByDistanceToTheHole()
        {
            const float depth = 0.5f;
            const float radius = 0.5f;
            HoleRun run = RunCentred(UniformHeights(FullHeight), depth, radius);

            int sunk = 0;
            for (int i = 0; i < run.Pixels.Length; i++)
            {
                if (run.Pixels[i].a == 0)
                    continue;

                float distance = NearestDestroyedDistance(run.Pixels, i);
                int expected = distance > radius
                    ? FullHeight
                    : math.max(0, FullHeight - (int)math.round(depth * math.saturate(1f - distance / radius) * 255f));
                Assert.That((int)run.Heights[i].r, Is.EqualTo(expected).Within(1), $"Pixel {i} at {distance} world units.");
                if (run.Heights[i].r < FullHeight)
                    sunk++;
            }

            Assert.That(sunk, Is.GreaterThan(0));
        }

        [Test]
        public void Execute_SinksOncePerShotSoTheRimDoesNotBottomOut()
        {
            HoleRun run = RunCentred(UniformHeights(FullHeight), 0.2f, 0.5f);

            // Each survivor touching the hole sits next to many destroyed pixels. Sinking once per shot keeps
            // it near FullHeight - 0.2 * 255 instead of stacking one sink per destroyed neighbour.
            for (int i = 0; i < run.Pixels.Length; i++)
            {
                if (run.Pixels[i].a == 0)
                    continue;
                Assert.That((int)run.Heights[i].r, Is.GreaterThanOrEqualTo(FullHeight - 52));
            }
        }

        [Test]
        public void Execute_LeavesHeightsBeyondTheCraterRadiusUntouched()
        {
            const float radius = 0.25f;
            HoleRun run = RunCentred(UniformHeights(FullHeight), 1f, radius);

            int far = 0;
            for (int i = 0; i < run.Pixels.Length; i++)
            {
                if (run.Pixels[i].a == 0 || NearestDestroyedDistance(run.Pixels, i) <= radius)
                    continue;
                far++;
                Assert.That(run.Heights[i], Is.EqualTo(new Color32(FullHeight, FullHeight, FullHeight, 255)));
            }

            Assert.That(far, Is.GreaterThan(0));
        }

        [Test]
        public void Execute_NeverRaisesAHeight()
        {
            var heights = new Color32[TextureSize * TextureSize];
            var random = new Unity.Mathematics.Random(11);
            for (int i = 0; i < heights.Length; i++)
            {
                byte value = (byte)random.NextInt(0, 256);
                heights[i] = new Color32(value, value, value, 255);
            }

            HoleRun run = RunCentred((Color32[])heights.Clone(), 0.6f, 0.5f);

            for (int i = 0; i < heights.Length; i++)
                Assert.That(run.Heights[i].r, Is.LessThanOrEqualTo(heights[i].r), $"Pixel {i} rose.");
        }

        [Test]
        public void Execute_ClampsDeepCratersAtZeroWithoutWrapping()
        {
            HoleRun run = RunCentred(UniformHeights(10), 1f, 0.5f);

            int floored = 0;
            for (int i = 0; i < run.Pixels.Length; i++)
            {
                Assert.That(run.Heights[i].r, Is.LessThanOrEqualTo(10), $"Pixel {i} wrapped around.");
                if (run.Pixels[i].a != 0 && run.Heights[i].r == 0)
                    floored++;
            }

            Assert.That(floored, Is.GreaterThan(0));
        }

        [Test]
        public void Execute_ZeroCraterDepthOnlyClearsDestroyedHeights()
        {
            HoleRun run = RunCentred(UniformHeights(FullHeight), 0f, 0.5f);

            for (int i = 0; i < run.Pixels.Length; i++)
            {
                byte expected = run.Pixels[i].a == 0 ? (byte)0 : FullHeight;
                Assert.That(run.Heights[i].r, Is.EqualTo(expected));
            }
        }

        [Test]
        public void Execute_HeightsDoNotChangeTheDestroyedAlbedo()
        {
            HoleRun withHeights = RunCentred(UniformHeights(FullHeight), 0.5f, 0.5f);
            HoleRun withoutHeights = RunCentred(null, 0.5f, 0.5f);

            Assert.That(withoutHeights.Heights, Is.Empty);
            Assert.That(withHeights.DestroyedPixelCount, Is.EqualTo(withoutHeights.DestroyedPixelCount));
            Assert.That(withHeights.Pixels, Is.EqualTo(withoutHeights.Pixels));
        }

        [Test]
        public void Execute_CraterStaysInsideTheSpriteTextureRect()
        {
            int2 rectMin = new int2(16, 16);
            int2 rectSize = new int2(32, 32);
            // Hit just inside the rect's left edge so the crater radius reaches past it.
            float2 hit = new float2(-rectSize.x * WorldPerPixel / 2f + WorldPerPixel * 1.5f, 0f);
            HoleRun run = Run(UniformHeights(FullHeight), 1f, 0.5f, hit, rectMin, rectSize);

            Assert.That(run.DestroyedPixelCount, Is.GreaterThan(0));
            int sunkInside = 0;
            for (int i = 0; i < run.Heights.Length; i++)
            {
                int x = i % TextureSize;
                int y = i / TextureSize;
                bool inside = x >= rectMin.x && y >= rectMin.y &&
                    x < rectMin.x + rectSize.x && y < rectMin.y + rectSize.y;
                if (!inside)
                {
                    Assert.That(run.Heights[i].r, Is.EqualTo(FullHeight), $"Pixel ({x}, {y}) is outside the sprite rect.");
                    Assert.That(run.Pixels[i].a, Is.EqualTo(255));
                }
                else if (run.Pixels[i].a != 0 && run.Heights[i].r < FullHeight)
                {
                    sunkInside++;
                }
            }

            Assert.That(sunkInside, Is.GreaterThan(0));
        }

        [Test]
        public void Schedule_WithAndWithoutHeightsMatchesExecute()
        {
            HoleRun executed = RunCentred(UniformHeights(FullHeight), 0.5f, 0.5f);
            HoleRun scheduled = RunCentred(UniformHeights(FullHeight), 0.5f, 0.5f, true);
            HoleRun scheduledWithoutHeights = RunCentred(null, 0.5f, 0.5f, true);

            Assert.That(scheduled.Pixels, Is.EqualTo(executed.Pixels));
            Assert.That(scheduled.Heights, Is.EqualTo(executed.Heights));
            Assert.That(scheduledWithoutHeights.Pixels, Is.EqualTo(executed.Pixels));
        }
    }
}
