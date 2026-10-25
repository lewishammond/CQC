using CQC.Game.Destruction.Editor;
using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction.Tests
{
    public class SpriteDistanceFieldTests
    {
        [Test]
        public void Compute_SolidSquare_DepthGrowsTowardsCentreAndIsNegativeOutside()
        {
            const int size = 9;
            var solid = new bool[size * size];
            for (int y = 2; y <= 6; y++)
            {
                for (int x = 2; x <= 6; x++)
                    solid[y * size + x] = true;
            }

            float[] field = SpriteDistanceField.Compute(solid, size, size);

            Assert.That(field[2 * size + 4], Is.EqualTo(1f).Within(0.001f), "edge texel");
            Assert.That(field[4 * size + 4], Is.EqualTo(3f).Within(0.001f), "centre texel");
            Assert.That(field[0], Is.LessThan(0f), "outside texel");
            Assert.That(field[4 * size + 0], Is.EqualTo(-2f).Within(0.001f));
        }

        [Test]
        public void Compute_LShape_MatchesBruteForce()
        {
            const int width = 12;
            const int height = 10;
            var solid = new bool[width * height];
            for (int y = 1; y < 9; y++)
            {
                for (int x = 1; x < 11; x++)
                    solid[y * width + x] = x < 5 || y < 4;
            }

            float[] field = SpriteDistanceField.Compute(solid, width, height);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float expected = BruteForce(solid, width, height, x, y);
                    Assert.That(field[y * width + x], Is.EqualTo(expected).Within(0.001f), $"texel {x},{y}");
                }
            }
        }

        // Distance to the nearest texel of the other kind; texels beyond the mask count as empty.
        private static float BruteForce(bool[] solid, int width, int height, int px, int py)
        {
            bool inside = solid[py * width + px];
            float best = float.MaxValue;
            for (int y = -1; y <= height; y++)
            {
                for (int x = -1; x <= width; x++)
                {
                    bool other = x >= 0 && y >= 0 && x < width && y < height && solid[y * width + x];
                    if (other == inside)
                        continue;
                    best = Mathf.Min(best, Mathf.Sqrt((x - px) * (x - px) + (y - py) * (y - py)));
                }
            }

            return inside ? best : -best;
        }
    }

    public class EdgeDepthMapBakerTests
    {
        [Test]
        public void BuildDestructibility_EdgeIsFullyDestructibleAndCoreIsNot()
        {
            float[] depth = { -1f, 1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 10f };

            byte[] map = EdgeDepthMapBaker.BuildDestructibility(depth, edgeFalloff: 0.4f, indestructibleCore: 0.3f);

            Assert.That(map[0], Is.EqualTo(255), "outside");
            Assert.That(map[1], Is.EqualTo(255), "edge");
            Assert.That(map[3], Is.EqualTo(255), "depth01 0.3 is before the falloff starts");
            Assert.That(map[5], Is.InRange(1, 254), "inside the falloff");
            Assert.That(map[7], Is.EqualTo(0), "depth01 0.7 is the start of the core");
            Assert.That(map[10], Is.EqualTo(0), "deepest texel");
            for (int i = 2; i < map.Length; i++)
                Assert.That(map[i], Is.LessThanOrEqualTo(map[i - 1]), $"monotonic at {i}");
        }
    }

    public class KeepConnectedHoleTests
    {
        private const int Size = 16;

        [Test]
        public void Execute_ShotThroughThinBar_SplitsItWithoutKeepConnected()
        {
            Assert.That(ShootBar(keepConnected: false), Is.GreaterThan(1));
        }

        [Test]
        public void Execute_ShotThroughThinBar_StaysInOnePieceWithKeepConnected()
        {
            Assert.That(ShootBar(keepConnected: true), Is.EqualTo(1));
        }

        // Shoots the middle of a 3-texel-tall bar with a hole wider than the bar; returns the piece count left.
        private static int ShootBar(bool keepConnected)
        {
            var pixels = new NativeArray<Color32>(Size * Size, Allocator.Temp);
            var collisionResult = new NativeArray<TextureCollisionPoint>(1, Allocator.Temp);
            var destructionMap = new NativeArray<byte>(0, Allocator.Temp);
            var heights = new NativeArray<Color32>(0, Allocator.Temp);
            var destroyedPixelCount = new NativeArray<int>(1, Allocator.Temp);
            try
            {
                for (int y = 6; y <= 8; y++)
                {
                    for (int x = 0; x < Size; x++)
                        pixels[y * Size + x] = new Color32(255, 255, 255, 255);
                }

                collisionResult[0] = new TextureCollisionPoint
                {
                    Pixel = new int2(8, 7),
                    PixelIndex = 7 * Size + 8,
                    WorldPosition = new float2(0.03125f, -0.03125f),
                    IsInside = 1
                };

                var job = new TextureHoleFromCollisionJob
                {
                    CollisionResult = collisionResult,
                    Radius = 0.2f,
                    WorldPixelSize = 1f / Size,
                    WorldToLocal = float4x4.identity,
                    LocalToWorld = float4x4.identity,
                    SpriteBoundsMin = new float2(-0.5f),
                    SpriteBoundsSize = new float2(1f),
                    TextureRectMin = int2.zero,
                    TextureRectSize = new int2(Size),
                    TextureWidth = Size,
                    TextureHeight = Size,
                    DestructionMap = destructionMap,
                    DestroyedPixelCount = destroyedPixelCount,
                    random = new Unity.Mathematics.Random(1),
                    Pixels = pixels,
                    Heights = heights,
                    KeepConnected = keepConnected
                };
                job.Execute();

                Assert.That(destroyedPixelCount[0], Is.GreaterThan(0));
                return CountPieces(pixels);
            }
            finally
            {
                pixels.Dispose();
                collisionResult.Dispose();
                destructionMap.Dispose();
                heights.Dispose();
                destroyedPixelCount.Dispose();
            }
        }

        private static int CountPieces(NativeArray<Color32> pixels)
        {
            var visited = new bool[pixels.Length];
            var stack = new System.Collections.Generic.Stack<int>();
            int pieces = 0;
            for (int start = 0; start < pixels.Length; start++)
            {
                if (visited[start] || pixels[start].a == 0)
                    continue;

                pieces++;
                visited[start] = true;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    int index = stack.Pop();
                    int x = index % Size;
                    int y = index / Size;
                    Visit(x + 1, y);
                    Visit(x - 1, y);
                    Visit(x, y + 1);
                    Visit(x, y - 1);
                }
            }

            return pieces;

            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= Size || y >= Size)
                    return;
                int index = y * Size + x;
                if (visited[index] || pixels[index].a == 0)
                    return;
                visited[index] = true;
                stack.Push(index);
            }
        }
    }
}
