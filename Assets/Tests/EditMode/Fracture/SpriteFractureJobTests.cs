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
            using var costs = new NativeArray<int>(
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
                Costs = costs,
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

        [Test]
        public void Execute_HighJaggednessAvoidsStraightTwoPieceCut()
        {
            const int size = 64;
            Color32[] source = new Color32[size * size];
            for (int i = 0; i < source.Length; i++)
                source[i] = Color.white;

            using var pixels = new NativeArray<Color32>(source, Allocator.TempJob);
            using var labels = new NativeArray<int>(source.Length, Allocator.TempJob);
            using var costs = new NativeArray<int>(source.Length, Allocator.TempJob);
            using var seeds = new NativeArray<int>(2, Allocator.TempJob);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var heap = new NativeList<FractureFrontierNode>(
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
                Costs = costs,
                Seeds = seeds,
                ActualPieceCount = count,
                Heap = heap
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
        public void Execute_OrganicLayoutUsesMixedDistanceSeeds()
        {
            const int size = 56;
            const int pieceCount = 7;
            Color32[] source = new Color32[size * size];
            for (int i = 0; i < source.Length; i++)
                source[i] = Color.white;

            using var pixels = new NativeArray<Color32>(source, Allocator.TempJob);
            using var labels = new NativeArray<int>(source.Length, Allocator.TempJob);
            using var costs = new NativeArray<int>(source.Length, Allocator.TempJob);
            using var seeds = new NativeArray<int>(pieceCount, Allocator.TempJob);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var heap = new NativeList<FractureFrontierNode>(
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
                Costs = costs,
                Seeds = seeds,
                ActualPieceCount = count,
                Heap = heap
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
        public void Execute_WideBodyProducesChunkyPiecesInsteadOfNeedles()
        {
            const int width = 96;
            const int height = 40;
            const int pieceCount = 10;
            Color32[] source = new Color32[width * height];
            for (int i = 0; i < source.Length; i++)
                source[i] = Color.white;

            using var pixels = new NativeArray<Color32>(
                source,
                Allocator.TempJob);
            using var labels = new NativeArray<int>(
                source.Length,
                Allocator.TempJob);
            using var costs = new NativeArray<int>(
                source.Length,
                Allocator.TempJob);
            using var seeds = new NativeArray<int>(
                pieceCount,
                Allocator.TempJob);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var heap = new NativeList<FractureFrontierNode>(
                source.Length,
                Allocator.TempJob);
            var job = new SpriteFracturePartitionJob
            {
                Pixels = pixels,
                Width = width,
                Height = height,
                RequestedPieceCount = pieceCount,
                RandomSeed = 424242,
                Jaggedness = 1f,
                Labels = labels,
                Costs = costs,
                Seeds = seeds,
                ActualPieceCount = count,
                Heap = heap
            };

            job.Schedule().Complete();

            Assert.That(count[0], Is.EqualTo(pieceCount));
            for (int label = 0; label < pieceCount; label++)
            {
                int minimumX = width;
                int minimumY = height;
                int maximumX = -1;
                int maximumY = -1;
                int area = 0;
                for (int index = 0; index < labels.Length; index++)
                {
                    if (labels[index] != label)
                        continue;

                    int x = index % width;
                    int y = index / width;
                    minimumX = math.min(minimumX, x);
                    minimumY = math.min(minimumY, y);
                    maximumX = math.max(maximumX, x);
                    maximumY = math.max(maximumY, y);
                    area++;
                }

                int pieceWidth = maximumX - minimumX + 1;
                int pieceHeight = maximumY - minimumY + 1;
                float aspectRatio = math.max(pieceWidth, pieceHeight) /
                    (float)math.max(1, math.min(pieceWidth, pieceHeight));
                float fillRatio = area / (float)(pieceWidth * pieceHeight);
                Assert.That(
                    math.min(pieceWidth, pieceHeight),
                    Is.GreaterThanOrEqualTo(4),
                    $"Piece {label} became too thin.");
                Assert.That(
                    aspectRatio,
                    Is.LessThan(6f),
                    $"Piece {label} became needle-like.");
                Assert.That(
                    fillRatio,
                    Is.GreaterThan(0.2f),
                    $"Piece {label} became a sparse shard.");
            }
        }

        [Test]
        public void Execute_NonUniformWorldScaleProducesWorldSpaceChunks()
        {
            const int size = 64;
            const int pieceCount = 32;
            const float horizontalScale = 13.5f;
            Color32[] source = new Color32[size * size];
            for (int i = 0; i < source.Length; i++)
                source[i] = Color.white;

            using var pixels = new NativeArray<Color32>(source, Allocator.TempJob);
            using var labels = new NativeArray<int>(source.Length, Allocator.TempJob);
            using var costs = new NativeArray<int>(source.Length, Allocator.TempJob);
            using var seeds = new NativeArray<int>(pieceCount, Allocator.TempJob);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var heap = new NativeList<FractureFrontierNode>(
                source.Length,
                Allocator.TempJob);
            var job = new SpriteFracturePartitionJob
            {
                Pixels = pixels,
                Width = size,
                Height = size,
                RequestedPieceCount = pieceCount,
                RandomSeed = 8675309,
                Jaggedness = 1f,
                WorldPixelScale = new float2(horizontalScale, 1f),
                Labels = labels,
                Costs = costs,
                Seeds = seeds,
                ActualPieceCount = count,
                Heap = heap
            };

            job.Schedule().Complete();

            Assert.That(count[0], Is.EqualTo(pieceCount));
            float totalWorldAspect = 0f;
            int innerFragmentCount = 0;
            for (int label = 0; label < pieceCount; label++)
            {
                int minimumX = size;
                int minimumY = size;
                int maximumX = -1;
                int maximumY = -1;
                for (int index = 0; index < labels.Length; index++)
                {
                    if (labels[index] != label)
                        continue;

                    int x = index % size;
                    int y = index / size;
                    minimumX = math.min(minimumX, x);
                    minimumY = math.min(minimumY, y);
                    maximumX = math.max(maximumX, x);
                    maximumY = math.max(maximumY, y);
                }

                float worldWidth = (maximumX - minimumX + 1) *
                    horizontalScale;
                float worldHeight = maximumY - minimumY + 1;
                float worldAspect = math.max(worldWidth, worldHeight) /
                    math.max(1f, math.min(worldWidth, worldHeight));
                totalWorldAspect += worldAspect;
                if (minimumX > 0 && minimumY > 0 &&
                    maximumX < size - 1 && maximumY < size - 1)
                {
                    innerFragmentCount++;
                }

                Assert.That(
                    worldAspect,
                    Is.LessThan(6f),
                    $"Piece {label} became a world-space shard.");
            }

            Assert.That(
                totalWorldAspect / pieceCount,
                Is.LessThan(3.25f),
                "The average fragment should remain chunky after scaling.");
            Assert.That(
                innerFragmentCount,
                Is.GreaterThanOrEqualTo(2),
                "Several fragments should be enclosed away from the silhouette.");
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
            using var costs = new NativeArray<int>(source.Length, Allocator.TempJob);
            using var seeds = new NativeArray<int>(7, Allocator.TempJob);
            using var count = new NativeArray<int>(1, Allocator.TempJob);
            using var heap = new NativeList<FractureFrontierNode>(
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
                Costs = costs,
                Seeds = seeds,
                ActualPieceCount = count,
                Heap = heap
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
