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
            using var frontierBucketHeads = new NativeArray<int>(
                SpriteFracturePartitionJob.FrontierBucketCapacity,
                Allocator.TempJob);
            using var frontierNext = new NativeArray<int>(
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
                FrontierBucketHeads = frontierBucketHeads,
                FrontierNext = frontierNext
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

        [Test]
        public void Execute_ImpactPointProducesRadialSeedLayout()
        {
            const int size = 48;
            const int pieceCount = 6;
            Color32[] source = new Color32[size * size];
            for (int i = 0; i < source.Length; i++)
                source[i] = Color.white;

            int2 impact = new int2(size / 2, size / 2);
            int[] seeds = ExecuteAndReadSeeds(
                source,
                size,
                size,
                pieceCount,
                impact);

            var angles = new float[pieceCount];
            float minimumRadius = float.MaxValue;
            float maximumRadius = 0f;
            for (int i = 0; i < seeds.Length; i++)
            {
                int2 seed = new int2(seeds[i] % size, seeds[i] / size);
                float2 offset = seed - impact;
                float radius = math.length(offset);
                minimumRadius = math.min(minimumRadius, radius);
                maximumRadius = math.max(maximumRadius, radius);
                angles[i] = math.atan2(offset.y, offset.x);
                if (angles[i] < 0f)
                    angles[i] += math.PI * 2f;
            }

            System.Array.Sort(angles);
            float maximumGap = 0f;
            for (int i = 0; i < angles.Length; i++)
            {
                float next = i + 1 < angles.Length
                    ? angles[i + 1]
                    : angles[0] + math.PI * 2f;
                maximumGap = math.max(maximumGap, next - angles[i]);
            }

            Assert.That(minimumRadius, Is.LessThan(size * 0.28f));
            Assert.That(maximumRadius, Is.GreaterThan(size * 0.38f));
            Assert.That(
                maximumRadius - minimumRadius,
                Is.GreaterThan(size * 0.18f));
            Assert.That(maximumGap, Is.LessThan(math.PI));
        }

        [Test]
        public void Execute_DifferentImpactPointsChangeFractureLayout()
        {
            const int size = 40;
            Color32[] source = new Color32[size * size];
            for (int i = 0; i < source.Length; i++)
                source[i] = Color.white;

            int[] leftSeeds = ExecuteAndReadSeeds(
                source,
                size,
                size,
                5,
                new int2(3, size / 2));
            int[] rightSeeds = ExecuteAndReadSeeds(
                source,
                size,
                size,
                5,
                new int2(size - 4, size / 2));

            Assert.That(rightSeeds, Is.Not.EqualTo(leftSeeds));
        }

        [Test]
        public void Execute_HighJaggednessAvoidsStraightTwoPieceCut()
        {
            const int size = 64;
            Color32[] source = new Color32[size * size];
            for (int i = 0; i < source.Length; i++)
                source[i] = Color.white;

            using var pixels = new NativeArray<Color32>(source, Allocator.TempJob);
            using var labels = new NativeArray<int>(source.Length, Allocator.TempJob);
            using var seeds = new NativeArray<int>(2, Allocator.TempJob);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var frontierBucketHeads = new NativeArray<int>(
                SpriteFracturePartitionJob.FrontierBucketCapacity,
                Allocator.TempJob);
            using var frontierNext = new NativeArray<int>(
                source.Length,
                Allocator.TempJob);
            var job = new SpriteFracturePartitionJob
            {
                Pixels = pixels,
                Width = size,
                Height = size,
                RequestedPieceCount = 2,
                RandomSeed = 8675309,
                Jaggedness = 1f,
                Labels = labels,
                Seeds = seeds,
                ActualPieceCount = count,
                FrontierBucketHeads = frontierBucketHeads,
                FrontierNext = frontierNext
            };

            job.Schedule().Complete();

            var boundary = new int[size];
            for (int y = 0; y < size; y++)
            {
                boundary[y] = -1;
                for (int x = 1; x < size; x++)
                {
                    if (labels[y * size + x] == labels[y * size + x - 1])
                        continue;

                    boundary[y] = x;
                    break;
                }
            }

            int directionChanges = 0;
            int previousDelta = 0;
            bool hasPreviousDelta = false;
            for (int y = 1; y < size; y++)
            {
                if (boundary[y] < 0 || boundary[y - 1] < 0)
                    continue;

                int delta = boundary[y] - boundary[y - 1];
                if (hasPreviousDelta && delta != previousDelta)
                    directionChanges++;
                previousDelta = delta;
                hasPreviousDelta = true;
            }

            Assert.That(directionChanges, Is.GreaterThan(8));
        }

        [Test]
        public void Execute_NoImpactUsesMixedDistanceSeeds()
        {
            const int size = 56;
            const int pieceCount = 7;
            Color32[] source = new Color32[size * size];
            for (int i = 0; i < source.Length; i++)
                source[i] = Color.white;

            using var pixels = new NativeArray<Color32>(source, Allocator.TempJob);
            using var labels = new NativeArray<int>(source.Length, Allocator.TempJob);
            using var seeds = new NativeArray<int>(pieceCount, Allocator.TempJob);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var frontierBucketHeads = new NativeArray<int>(
                SpriteFracturePartitionJob.FrontierBucketCapacity,
                Allocator.TempJob);
            using var frontierNext = new NativeArray<int>(
                source.Length,
                Allocator.TempJob);
            var job = new SpriteFracturePartitionJob
            {
                Pixels = pixels,
                Width = size,
                Height = size,
                RequestedPieceCount = pieceCount,
                RandomSeed = 314159,
                Jaggedness = 1f,
                Labels = labels,
                Seeds = seeds,
                ActualPieceCount = count,
                FrontierBucketHeads = frontierBucketHeads,
                FrontierNext = frontierNext
            };

            job.Schedule().Complete();

            float2 center = new float2(size - 1) * 0.5f;
            float minimumRadius = float.MaxValue;
            float maximumRadius = 0f;
            for (int i = 0; i < seeds.Length; i++)
            {
                float2 seed = new float2(seeds[i] % size, seeds[i] / size);
                float radius = math.distance(seed, center);
                minimumRadius = math.min(minimumRadius, radius);
                maximumRadius = math.max(maximumRadius, radius);
            }

            Assert.That(count[0], Is.EqualTo(pieceCount));
            Assert.That(minimumRadius, Is.LessThan(size * 0.3f));
            Assert.That(maximumRadius, Is.GreaterThan(size * 0.38f));
        }

        [Test]
        public void Execute_FracturePixelSizeSnapsLabelsToPixelArtGrid()
        {
            const int size = 48;
            const int fracturePixelSize = 4;
            Color32[] source = new Color32[size * size];
            for (int i = 0; i < source.Length; i++)
                source[i] = Color.white;

            using var pixels = new NativeArray<Color32>(source, Allocator.TempJob);
            using var labels = new NativeArray<int>(source.Length, Allocator.TempJob);
            using var seeds = new NativeArray<int>(7, Allocator.TempJob);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var frontierBucketHeads = new NativeArray<int>(
                SpriteFracturePartitionJob.FrontierBucketCapacity,
                Allocator.TempJob);
            using var frontierNext = new NativeArray<int>(
                source.Length,
                Allocator.TempJob);
            var job = new SpriteFracturePartitionJob
            {
                Pixels = pixels,
                Width = size,
                Height = size,
                RequestedPieceCount = 7,
                RandomSeed = 271828,
                Jaggedness = 1f,
                FracturePixelSize = fracturePixelSize,
                Labels = labels,
                Seeds = seeds,
                ActualPieceCount = count,
                FrontierBucketHeads = frontierBucketHeads,
                FrontierNext = frontierNext
            };

            job.Schedule().Complete();

            Assert.That(count[0], Is.GreaterThanOrEqualTo(2));
            for (int blockY = 0; blockY < size; blockY += fracturePixelSize)
            {
                for (int blockX = 0; blockX < size; blockX += fracturePixelSize)
                {
                    int expectedLabel = labels[blockY * size + blockX];
                    for (int y = blockY; y < blockY + fracturePixelSize; y++)
                    {
                        for (int x = blockX; x < blockX + fracturePixelSize; x++)
                        {
                            Assert.That(
                                labels[y * size + x],
                                Is.EqualTo(expectedLabel),
                                $"Block ({blockX}, {blockY}) was split.");
                        }
                    }
                }
            }
        }

        private static int[] ExecuteAndReadSeeds(
            Color32[] source,
            int width,
            int height,
            int pieceCount,
            int2 impact)
        {
            using var pixels = new NativeArray<Color32>(source, Allocator.TempJob);
            using var labels = new NativeArray<int>(
                source.Length,
                Allocator.TempJob,
                NativeArrayOptions.UninitializedMemory);
            using var seeds = new NativeArray<int>(pieceCount, Allocator.TempJob);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var frontierBucketHeads = new NativeArray<int>(
                SpriteFracturePartitionJob.FrontierBucketCapacity,
                Allocator.TempJob);
            using var frontierNext = new NativeArray<int>(
                source.Length,
                Allocator.TempJob);
            var job = new SpriteFracturePartitionJob
            {
                Pixels = pixels,
                Width = width,
                Height = height,
                RequestedPieceCount = pieceCount,
                RandomSeed = 12345,
                Jaggedness = 1f,
                HasImpact = 1,
                ImpactPixel = impact,
                Labels = labels,
                Seeds = seeds,
                ActualPieceCount = count,
                FrontierBucketHeads = frontierBucketHeads,
                FrontierNext = frontierNext
            };

            job.Schedule().Complete();
            Assert.That(count[0], Is.EqualTo(pieceCount));
            return seeds.ToArray();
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
