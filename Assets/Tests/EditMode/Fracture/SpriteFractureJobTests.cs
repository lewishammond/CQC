using NUnit.Framework;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Fracture.Tests
{
    public sealed class SpriteFracturePartitionJobTests
    {
        [Test]
        public void Execute_ThinNeckSplitWinsAndEveryOpaquePixelHasOneOwner()
        {
            const int width = 32;
            const int height = 16;
            Color32[] source = CreateThinNeckPixels(width, height);
            using var pixels = new NativeArray<Color32>(source, Allocator.TempJob);
            using var labels = new NativeArray<int>(
                source.Length,
                Allocator.TempJob,
                NativeArrayOptions.UninitializedMemory);
            using var seeds = new NativeArray<int>(3, Allocator.TempJob);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var heap = new NativeList<FractureFrontierNode>(
                source.Length,
                Allocator.TempJob);
            var job = new SpriteFracturePartitionJob
            {
                Pixels = pixels,
                Width = width,
                Height = height,
                RequestedPieceCount = 3,
                RandomSeed = 12345,
                Jaggedness = 1f,
                Labels = labels,
                Seeds = seeds,
                ActualPieceCount = count,
                Heap = heap
            };

            job.Schedule().Complete();

            Assert.That(count[0], Is.EqualTo(3));
            var representedLabels = new bool[3];
            for (int i = 0; i < source.Length; i++)
            {
                if (source[i].a == 0)
                {
                    Assert.That(labels[i], Is.EqualTo(-1));
                    continue;
                }

                Assert.That(labels[i], Is.InRange(0, 2));
                representedLabels[labels[i]] = true;
            }

            Assert.That(representedLabels, Is.All.True);
            int leftLabel = labels[height / 2 * width + 3];
            int rightLabel = labels[height / 2 * width + width - 4];
            Assert.That(rightLabel, Is.Not.EqualTo(leftLabel));
        }

        [Test]
        public void Execute_CrackSamplesRespectConfiguredWorldSpacing()
        {
            const int width = 12;
            const int height = 8;
            var labelsSource = new int[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    labelsSource[y * width + x] = x < width / 2 ? 0 : 1;
            }

            using var labels = new NativeArray<int>(
                labelsSource,
                Allocator.TempJob);
            using var positions = new NativeList<float2>(
                width * height,
                Allocator.TempJob);
            var job = new SpriteCrackSampleJob
            {
                Labels = labels,
                Width = width,
                Height = height,
                SpriteBoundsMin = new float2(-1f, -0.5f),
                SpriteBoundsSize = new float2(2f, 1f),
                LocalToWorld = float4x4.identity,
                MinimumWorldSpacing = 0.24f,
                WorldPositions = positions
            };

            job.Schedule().Complete();

            Assert.That(positions.Length, Is.GreaterThan(1));
            for (int i = 0; i < positions.Length; i++)
            {
                Assert.That(positions[i].x, Is.EqualTo(0f).Within(0.001f));
                for (int j = i + 1; j < positions.Length; j++)
                {
                    Assert.That(
                        math.distance(positions[i], positions[j]),
                        Is.GreaterThanOrEqualTo(0.24f - 0.001f));
                }
            }
        }

        private static Color32[] CreateThinNeckPixels(int width, int height)
        {
            var pixels = new Color32[width * height];
            for (int y = 2; y < height - 2; y++)
            {
                for (int x = 1; x < width - 1; x++)
                {
                    bool neck = x >= width / 2 - 2 && x <= width / 2 + 1;
                    if (!neck || (y >= height / 2 - 1 && y <= height / 2))
                        pixels[y * width + x] = Color.white;
                }
            }

            return pixels;
        }
    }
}
