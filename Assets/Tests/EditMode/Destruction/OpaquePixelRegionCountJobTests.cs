using NUnit.Framework;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction.Tests
{
    public sealed class OpaquePixelRegionCountJobTests
    {
        [Test]
        public void Execute_EnclosedTransparentHole_RemainsOneRegion()
        {
            const int size = 9;
            Color32[] pixels = CreateSolidPixels(size, size);
            for (int y = 3; y <= 5; y++)
            {
                for (int x = 3; x <= 5; x++)
                    pixels[y * size + x].a = 0;
            }

            Assert.That(CountRegions(pixels, size, size), Is.EqualTo(1));
        }

        [Test]
        public void Execute_TransparentCutThroughSprite_CreatesTwoRegions()
        {
            const int width = 11;
            const int height = 7;
            Color32[] pixels = CreateSolidPixels(width, height);
            for (int y = 0; y < height; y++)
                pixels[y * width + width / 2].a = 0;

            Assert.That(CountRegions(pixels, width, height), Is.EqualTo(2));
        }

        [Test]
        public void Execute_DiagonalCornerContact_IsSevered()
        {
            var pixels = new Color32[4];
            pixels[0] = Color.white;
            pixels[3] = Color.white;

            Assert.That(CountRegions(pixels, 2, 2), Is.EqualTo(2));
        }

        private static int CountRegions(
            Color32[] source,
            int width,
            int height)
        {
            using var pixels = new NativeArray<Color32>(source, Allocator.Temp);
            using var visited = new NativeArray<byte>(source.Length, Allocator.Temp);
            using var queue = new NativeArray<int>(source.Length, Allocator.Temp);
            using var count = new NativeArray<int>(1, Allocator.Temp);
            var job = new OpaquePixelRegionCountJob
            {
                Pixels = pixels,
                TextureWidth = width,
                TextureHeight = height,
                TextureRectMin = int2.zero,
                TextureRectSize = new int2(width, height),
                Visited = visited,
                Queue = queue,
                RegionCount = count
            };
            job.Execute();
            return count[0];
        }

        private static Color32[] CreateSolidPixels(int width, int height)
        {
            var pixels = new Color32[width * height];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = Color.white;

            return pixels;
        }
    }
}
