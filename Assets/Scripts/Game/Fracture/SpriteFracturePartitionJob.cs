using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Fracture
{
    public struct FractureFrontierNode
    {
        public int PixelIndex;
        public int PieceIndex;
        public int Priority;
    }

    /// <summary>
    /// Partitions opaque pixels into connected pieces. A narrow cross-section is
    /// selected before generic seed placement. Lobe and interior seeds keep
    /// fragments from always originating on the silhouette, while randomized
    /// traversal costs produce branched boundaries instead of straight cuts.
    /// </summary>
    [BurstCompile]
    public struct SpriteFracturePartitionJob : IJob
    {
        private const int BaseStepCost = 1024;

        [ReadOnly] public NativeArray<Color32> Pixels;
        [ReadOnly] public int Width;
        [ReadOnly] public int Height;
        [ReadOnly] public int RequestedPieceCount;
        [ReadOnly] public uint RandomSeed;
        [ReadOnly] public float Jaggedness;
        [ReadOnly] public int FracturePixelSize;
        [ReadOnly] public float2 WorldPixelScale;

        public NativeArray<int> Labels;
        public NativeArray<int> Costs;
        public NativeArray<int> Seeds;
        public NativeArray<int> ActualPieceCount;
        public NativeList<FractureFrontierNode> Heap;

        public void Execute()
        {
            int cellCount = Width * Height;
            if (!ActualPieceCount.IsCreated || ActualPieceCount.Length == 0)
                return;

            ActualPieceCount[0] = 0;
            if (!Pixels.IsCreated ||
                !Labels.IsCreated ||
                !Costs.IsCreated ||
                !Seeds.IsCreated ||
                !Heap.IsCreated ||
                Width <= 0 ||
                Height <= 0 ||
                Labels.Length < cellCount ||
                Costs.Length < cellCount)
            {
                return;
            }

            Heap.Clear();
            int opaqueCount = 0;
            int firstOpaque = -1;
            for (int i = 0; i < cellCount; i++)
            {
                Labels[i] = -1;
                Costs[i] = int.MaxValue;
                if (!IsOpaque(i))
                    continue;

                opaqueCount++;
                if (firstOpaque < 0)
                    firstOpaque = i;
            }

            int pieceCount = math.min(
                math.max(2, RequestedPieceCount),
                math.min(opaqueCount, Seeds.Length));
            if (pieceCount < 2)
                return;

            for (int i = 0; i < Seeds.Length; i++)
                Seeds[i] = -1;

            int seedCount = 0;
            if (IsStronglyAnisotropic())
            {
                seedCount = PlaceWorldGridSeeds(pieceCount);
            }
            else if (TryFindThinSection(out bool vertical, out int coordinate))
            {
                int firstSeed = FindLobeSeed(vertical, coordinate, true);
                int secondSeed = FindLobeSeed(vertical, coordinate, false);
                if (firstSeed >= 0 && secondSeed >= 0 && firstSeed != secondSeed)
                {
                    Seeds[seedCount++] = firstSeed;
                    Seeds[seedCount++] = secondSeed;
                }

                seedCount = PlaceOrganicSeeds(
                    pieceCount,
                    FindOrganicOrigin(),
                    seedCount);
            }
            else
            {
                seedCount = PlaceOrganicSeeds(
                    pieceCount,
                    FindOrganicOrigin(),
                    seedCount);
            }

            if (seedCount == 0)
                Seeds[seedCount++] = firstOpaque;

            while (seedCount < pieceCount)
            {
                int nextSeed = FindFarthestSeed(seedCount);
                if (nextSeed < 0)
                    break;

                Seeds[seedCount++] = nextSeed;
            }

            pieceCount = seedCount;
            ActualPieceCount[0] = pieceCount;
            for (int pieceIndex = 0; pieceIndex < pieceCount; pieceIndex++)
            {
                int pixelIndex = Seeds[pieceIndex];
                Labels[pixelIndex] = pieceIndex;
                Costs[pixelIndex] = 0;
                Push(new FractureFrontierNode
                {
                    PixelIndex = pixelIndex,
                    PieceIndex = pieceIndex,
                    Priority = 0
                });
            }

            GrowAssignedRegions();

            // Packed sprites can contain multiple disconnected opaque islands.
            // Attach each untouched island to its nearest existing piece while
            // preserving connected growth within that island.
            for (int i = 0; i < cellCount; i++)
            {
                if (!IsOpaque(i) || Labels[i] >= 0)
                    continue;

                int pieceIndex = FindNearestSeedLabel(i, pieceCount);
                Labels[i] = pieceIndex;
                Costs[i] = 0;
                Push(new FractureFrontierNode
                {
                    PixelIndex = i,
                    PieceIndex = pieceIndex,
                    Priority = 0
                });
                GrowAssignedRegions();
            }

            SnapLabelsToFractureGrid(pieceCount);
            pieceCount = CompactPieceLabels(pieceCount);
            ActualPieceCount[0] = pieceCount;
        }

        private void SnapLabelsToFractureGrid(int pieceCount)
        {
            int gridSize = math.max(1, FracturePixelSize);
            if (gridSize == 1 || CountOccupiedGridCells(gridSize) < 2)
                return;

            for (int blockY = 0; blockY < Height; blockY += gridSize)
            {
                int blockHeight = math.min(gridSize, Height - blockY);
                for (int blockX = 0; blockX < Width; blockX += gridSize)
                {
                    int blockWidth = math.min(gridSize, Width - blockX);
                    int bestLabel = -1;
                    int bestCount = 0;
                    uint bestTie = 0;
                    for (int label = 0; label < pieceCount; label++)
                    {
                        int labelCount = CountLabelInBlock(
                            blockX,
                            blockY,
                            blockWidth,
                            blockHeight,
                            label);
                        uint tie = Hash((uint)(
                            blockX * 73856093 ^
                            blockY * 19349663 ^
                            label * 83492791));
                        if (labelCount > bestCount ||
                            (labelCount == bestCount && labelCount > 0 &&
                                tie > bestTie))
                        {
                            bestLabel = label;
                            bestCount = labelCount;
                            bestTie = tie;
                        }
                    }

                    if (bestLabel < 0)
                        continue;

                    for (int y = blockY; y < blockY + blockHeight; y++)
                    {
                        for (int x = blockX; x < blockX + blockWidth; x++)
                        {
                            int index = y * Width + x;
                            if (IsOpaque(index))
                                Labels[index] = bestLabel;
                        }
                    }
                }
            }
        }

        private int CountOccupiedGridCells(int gridSize)
        {
            int count = 0;
            for (int blockY = 0; blockY < Height; blockY += gridSize)
            {
                for (int blockX = 0; blockX < Width; blockX += gridSize)
                {
                    bool occupied = false;
                    int endY = math.min(Height, blockY + gridSize);
                    int endX = math.min(Width, blockX + gridSize);
                    for (int y = blockY; y < endY && !occupied; y++)
                    {
                        for (int x = blockX; x < endX; x++)
                        {
                            if (!IsOpaque(y * Width + x))
                                continue;

                            occupied = true;
                            break;
                        }
                    }

                    if (occupied)
                        count++;
                }
            }

            return count;
        }

        private int CountLabelInBlock(
            int blockX,
            int blockY,
            int blockWidth,
            int blockHeight,
            int label)
        {
            int count = 0;
            for (int y = blockY; y < blockY + blockHeight; y++)
            {
                for (int x = blockX; x < blockX + blockWidth; x++)
                {
                    int index = y * Width + x;
                    if (IsOpaque(index) && Labels[index] == label)
                        count++;
                }
            }

            return count;
        }

        private int CompactPieceLabels(int pieceCount)
        {
            int compactLabel = 0;
            for (int label = 0; label < pieceCount; label++)
            {
                bool found = false;
                for (int i = 0; i < Labels.Length; i++)
                {
                    if (Labels[i] != label)
                        continue;

                    found = true;
                    break;
                }

                if (!found)
                    continue;

                if (label != compactLabel)
                {
                    for (int i = 0; i < Labels.Length; i++)
                    {
                        if (Labels[i] == label)
                            Labels[i] = compactLabel;
                    }
                }

                compactLabel++;
            }

            return compactLabel;
        }

        private int PlaceOrganicSeeds(
            int pieceCount,
            int2 originPixel,
            int seedCount)
        {
            float phase = HashToUnitFloat(Hash(0x6d2b79f5u)) * math.PI * 2f;
            int organicSeedStart = seedCount;
            int remainingSeedCount = pieceCount - organicSeedStart;
            int innerSeedCount = remainingSeedCount > 0
                ? math.max(1, (remainingSeedCount + 1) / 2)
                : 0;
            const float GoldenAngle = 2.39996323f;
            for (int pieceIndex = seedCount;
                 pieceIndex < pieceCount;
                 pieceIndex++)
            {
                float randomAmount = HashToUnitFloat(Hash(
                    (uint)(pieceIndex + 1) * 0x9e3779b9u));
                float angle = phase + pieceIndex * GoldenAngle +
                    (randomAmount - 0.5f) * 0.45f;
                bool innerSeed =
                    pieceIndex - organicSeedStart < innerSeedCount;
                float targetRadius = innerSeed
                    ? math.lerp(0.12f, 0.24f, randomAmount)
                    : math.lerp(0.38f, 0.7f, randomAmount);
                int seed = FindOrganicRaySeed(
                    new float2(math.cos(angle), math.sin(angle)),
                    targetRadius,
                    originPixel,
                    seedCount);
                if (seed < 0)
                    seed = FindFarthestSeed(seedCount);
                if (seed < 0)
                    break;

                Seeds[seedCount++] = seed;
            }

            return seedCount;
        }

        private int2 FindOrganicOrigin()
        {
            long sumX = 0;
            long sumY = 0;
            int count = 0;
            for (int i = 0; i < Width * Height; i++)
            {
                if (!IsOpaque(i))
                    continue;

                sumX += i % Width;
                sumY += i / Width;
                count++;
            }

            if (count == 0)
                return new int2(Width / 2, Height / 2);

            float jitterX = HashToUnitFloat(Hash(0xa511e9b3u)) - 0.5f;
            float jitterY = HashToUnitFloat(Hash(0x63d83595u)) - 0.5f;
            var candidate = new int2(
                (int)(sumX / count + jitterX * Width * 0.16f),
                (int)(sumY / count + jitterY * Height * 0.16f));
            return FindNearestOpaquePixel(candidate);
        }

        private int2 FindNearestOpaquePixel(int2 point)
        {
            int result = -1;
            float bestDistance = float.MaxValue;
            uint bestTie = 0;
            for (int i = 0; i < Width * Height; i++)
            {
                if (!IsOpaque(i))
                    continue;

                int2 pixel = new int2(i % Width, i / Width);
                float distance = math.lengthsq(pixel - point);
                uint tie = Hash((uint)i);
                if (distance < bestDistance ||
                    (distance == bestDistance && tie > bestTie))
                {
                    result = i;
                    bestDistance = distance;
                    bestTie = tie;
                }
            }

            return result >= 0
                ? new int2(result % Width, result / Width)
                : point;
        }

        private int FindOrganicRaySeed(
            float2 direction,
            float targetRadius,
            int2 originPixel,
            int seedCount)
        {
            int result = -1;
            float bestScore = float.MinValue;
            uint bestTie = 0;
            float2 inverseSize = 1f / new float2(
                math.max(1, Width - 1),
                math.max(1, Height - 1));

            for (int i = 0; i < Width * Height; i++)
            {
                if (!IsOpaque(i) || IsSeed(i, seedCount))
                    continue;

                float2 offset =
                    (new float2(i % Width, i / Width) - originPixel) *
                    inverseSize;
                float radius = math.length(offset);
                if (radius < 0.0001f)
                    continue;

                float alignment = math.dot(offset / radius, direction);
                float radialError = math.abs(radius - targetRadius);
                float separation = MinimumSeedDistance(
                    offset,
                    seedCount,
                    originPixel,
                    inverseSize);
                float separationPenalty = math.max(0f, 0.08f - separation) * 8f;
                float noise = HashToUnitFloat(Hash(
                    (uint)i ^ (uint)seedCount * 0x85ebca6bu));
                float score = alignment * 2.4f - radialError * 3.2f -
                    separationPenalty + noise * 0.18f;
                uint tie = Hash((uint)i);
                if (score > bestScore ||
                    (math.abs(score - bestScore) < 0.0001f && tie > bestTie))
                {
                    bestScore = score;
                    bestTie = tie;
                    result = i;
                }
            }

            return result;
        }

        private float MinimumSeedDistance(
            float2 candidateOffset,
            int seedCount,
            int2 originPixel,
            float2 inverseSize)
        {
            if (seedCount == 0)
                return float.MaxValue;

            float result = float.MaxValue;
            for (int i = 0; i < seedCount; i++)
            {
                int seed = Seeds[i];
                float2 seedOffset =
                    (new float2(seed % Width, seed / Width) - originPixel) *
                    inverseSize;
                result = math.min(
                    result,
                    math.distance(candidateOffset, seedOffset));
            }

            return result;
        }

        private bool TryFindThinSection(out bool vertical, out int coordinate)
        {
            int occupiedColumns = 0;
            int occupiedRows = 0;
            int opaqueCount = 0;

            for (int x = 0; x < Width; x++)
            {
                int count = CountColumn(x);
                if (count > 0)
                {
                    occupiedColumns++;
                    opaqueCount += count;
                }
            }

            for (int y = 0; y < Height; y++)
            {
                if (CountRow(y) > 0)
                    occupiedRows++;
            }

            int bestScore = int.MaxValue;
            vertical = true;
            coordinate = -1;

            int averageColumn = opaqueCount / math.max(1, occupiedColumns);
            for (int x = 1; x < Width - 1; x++)
            {
                int thickness = CountColumn(x);
                if (thickness == 0 ||
                    thickness * 4 > averageColumn * 3 ||
                    !HasOpaqueColumnSide(x, true) ||
                    !HasOpaqueColumnSide(x, false))
                {
                    continue;
                }

                int score = thickness * 1024 / math.max(1, Height);
                if (score < bestScore)
                {
                    bestScore = score;
                    vertical = true;
                    coordinate = x;
                }
            }

            int averageRow = opaqueCount / math.max(1, occupiedRows);
            for (int y = 1; y < Height - 1; y++)
            {
                int thickness = CountRow(y);
                if (thickness == 0 ||
                    thickness * 4 > averageRow * 3 ||
                    !HasOpaqueRowSide(y, true) ||
                    !HasOpaqueRowSide(y, false))
                {
                    continue;
                }

                int score = thickness * 1024 / math.max(1, Width);
                if (score < bestScore)
                {
                    bestScore = score;
                    vertical = false;
                    coordinate = y;
                }
            }

            return coordinate >= 0;
        }

        private int FindLobeSeed(bool vertical, int coordinate, bool lowerSide)
        {
            int maximumDistance = 0;
            bool hasInteriorCandidate = false;
            for (int i = 0; i < Width * Height; i++)
            {
                if (!IsOpaque(i))
                    continue;

                int axis = vertical ? i % Width : i / Width;
                if ((lowerSide && axis >= coordinate) ||
                    (!lowerSide && axis <= coordinate))
                {
                    continue;
                }

                maximumDistance = math.max(
                    maximumDistance,
                    math.abs(axis - coordinate));
                hasInteriorCandidate |= HasOpaqueNeighbourhood(i);
            }

            int result = -1;
            int targetDistance = math.max(
                1,
                (int)math.round(maximumDistance * 0.55f));
            int bestError = int.MaxValue;
            uint bestTie = 0;
            for (int i = 0; i < Width * Height; i++)
            {
                if (!IsOpaque(i))
                    continue;

                int axis = vertical ? i % Width : i / Width;
                if ((lowerSide && axis >= coordinate) ||
                    (!lowerSide && axis <= coordinate))
                {
                    continue;
                }

                int distance = math.abs(axis - coordinate);
                if (hasInteriorCandidate && !HasOpaqueNeighbourhood(i))
                    continue;

                int error = math.abs(distance - targetDistance);
                uint tie = Hash((uint)i);
                if (error < bestError ||
                    (error == bestError && tie > bestTie))
                {
                    bestError = error;
                    bestTie = tie;
                    result = i;
                }
            }

            return result;
        }

        private bool IsStronglyAnisotropic()
        {
            float2 scale = NormalizedWorldPixelScale();
            return math.cmax(scale) >= 2.5f;
        }

        private int PlaceWorldGridSeeds(int pieceCount)
        {
            float2 scale = NormalizedWorldPixelScale();
            float worldAspect = Width * scale.x /
                math.max(1f, Height * scale.y);
            int columns = math.clamp(
                (int)math.ceil(math.sqrt(pieceCount * worldAspect)),
                1,
                pieceCount);
            int rows = math.max(1, (pieceCount + columns - 1) / columns);
            if (pieceCount >= 9)
            {
                // A one- or two-cell axis forces every fragment to touch the
                // silhouette. Preserve a middle band on both axes so several
                // completely enclosed fragments can form on stretched sprites.
                int minimumColumns = math.min(3, Width);
                int minimumRows = math.min(3, Height);
                columns = math.max(columns, minimumColumns);
                rows = math.max(1, (pieceCount + columns - 1) / columns);
                if (rows < minimumRows)
                {
                    rows = minimumRows;
                    columns = math.max(
                        minimumColumns,
                        (pieceCount + rows - 1) / rows);
                }
            }

            int cellCount = columns * rows;
            int seedCount = 0;
            for (int pieceIndex = 0; pieceIndex < pieceCount; pieceIndex++)
            {
                int cellIndex = pieceCount == 1
                    ? 0
                    : (int)math.round(pieceIndex * (cellCount - 1f) /
                        (pieceCount - 1f));
                int column = cellIndex % columns;
                int row = cellIndex / columns;
                float jitterX = HashToUnitFloat(Hash(
                    (uint)(pieceIndex + 1) * 0x9e3779b9u)) - 0.5f;
                float jitterY = HashToUnitFloat(Hash(
                    (uint)(pieceIndex + 1) * 0x85ebca6bu)) - 0.5f;
                var target = new float2(
                    (column + 0.5f + jitterX * 0.35f) * Width / columns,
                    (row + 0.5f + jitterY * 0.35f) * Height / rows);
                int seed = FindNearestUnseededOpaquePixel(
                    target,
                    seedCount,
                    scale);
                if (seed < 0)
                    break;

                Seeds[seedCount++] = seed;
            }

            return seedCount;
        }

        private int FindNearestUnseededOpaquePixel(
            float2 target,
            int seedCount,
            float2 scale)
        {
            int result = -1;
            float bestDistance = float.MaxValue;
            uint bestTie = 0;
            for (int i = 0; i < Width * Height; i++)
            {
                if (!IsOpaque(i) || IsSeed(i, seedCount))
                    continue;

                float2 point = new float2(i % Width, i / Width);
                float distance = math.lengthsq((point - target) * scale);
                uint tie = Hash((uint)i);
                if (distance < bestDistance ||
                    (distance == bestDistance && tie > bestTie))
                {
                    result = i;
                    bestDistance = distance;
                    bestTie = tie;
                }
            }

            return result;
        }

        private float2 NormalizedWorldPixelScale()
        {
            float2 scale = math.abs(WorldPixelScale);
            if (scale.x < 0.0001f || scale.y < 0.0001f)
                return new float2(1f);

            scale /= math.cmin(scale);
            return math.min(scale, new float2(32f));
        }

        private bool HasOpaqueNeighbourhood(int pixelIndex)
        {
            int centerX = pixelIndex % Width;
            int centerY = pixelIndex / Width;
            for (int y = centerY - 1; y <= centerY + 1; y++)
            {
                for (int x = centerX - 1; x <= centerX + 1; x++)
                {
                    if (x < 0 || x >= Width || y < 0 || y >= Height ||
                        !IsOpaque(y * Width + x))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private int FindFarthestSeed(int seedCount)
        {
            int result = -1;
            int bestDistance = -1;
            uint bestTie = 0;

            for (int i = 0; i < Width * Height; i++)
            {
                if (!IsOpaque(i) || IsSeed(i, seedCount))
                    continue;

                int minimumDistance = int.MaxValue;
                for (int seedIndex = 0; seedIndex < seedCount; seedIndex++)
                {
                    minimumDistance = math.min(
                        minimumDistance,
                        ManhattanDistance(i, Seeds[seedIndex]));
                }

                uint tie = Hash((uint)i);
                if (minimumDistance > bestDistance ||
                    (minimumDistance == bestDistance && tie > bestTie))
                {
                    bestDistance = minimumDistance;
                    bestTie = tie;
                    result = i;
                }
            }

            return result;
        }

        private void GrowAssignedRegions()
        {
            while (Heap.Length > 0)
            {
                FractureFrontierNode node = Pop();
                if (Labels[node.PixelIndex] != node.PieceIndex ||
                    Costs[node.PixelIndex] != node.Priority)
                {
                    continue;
                }

                Costs[node.PixelIndex] = -node.Priority - 1;
                int x = node.PixelIndex % Width;
                int y = node.PixelIndex / Width;
                TryClaim(x - 1, y, node);
                TryClaim(x + 1, y, node);
                TryClaim(x, y - 1, node);
                TryClaim(x, y + 1, node);
            }
        }

        private void TryClaim(int x, int y, FractureFrontierNode parent)
        {
            if (x < 0 || x >= Width || y < 0 || y >= Height)
                return;

            int index = y * Width + x;
            if (!IsOpaque(index) || Costs[index] < 0)
                return;

            int randomCost = (int)(Hash(
                (uint)(index * 397 ^ parent.PixelIndex)) & 2047u);
            int coarseX = x >> 2;
            int coarseY = y >> 2;
            int coarseNoise = (int)(Hash(
                (uint)(coarseX * 73856093 ^ coarseY * 19349663 ^
                    parent.PieceIndex * 83492791)) & 2047u);
            int broadX = x >> 4;
            int broadY = y >> 4;
            int broadNoise = (int)(Hash(
                (uint)(broadX * 19349663 ^ broadY * 83492791 ^
                    parent.PieceIndex * 73856093)) & 2047u);
            float blendedNoise =
                (randomCost * 0.3f +
                    coarseNoise * 0.75f +
                    broadNoise * 0.55f) /
                (2047f * 1.6f);
            int edgeCost = BaseStepCost + (int)math.round(
                (blendedNoise - 0.5f) *
                BaseStepCost * 0.7f * math.saturate(Jaggedness));
            float2 worldScale = NormalizedWorldPixelScale();
            edgeCost = (int)math.round(edgeCost *
                (x != parent.PixelIndex % Width
                    ? worldScale.x
                    : worldScale.y));
            int priority = parent.Priority + edgeCost;
            if (priority >= Costs[index])
                return;

            Labels[index] = parent.PieceIndex;
            Costs[index] = priority;
            Push(new FractureFrontierNode
            {
                PixelIndex = index,
                PieceIndex = parent.PieceIndex,
                Priority = priority
            });
        }

        private int FindNearestSeedLabel(int pixelIndex, int pieceCount)
        {
            int result = 0;
            int bestDistance = int.MaxValue;
            for (int pieceIndex = 0; pieceIndex < pieceCount; pieceIndex++)
            {
                int distance = ManhattanDistance(pixelIndex, Seeds[pieceIndex]);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    result = pieceIndex;
                }
            }

            return result;
        }

        private int CountColumn(int x)
        {
            int count = 0;
            for (int y = 0; y < Height; y++)
            {
                if (IsOpaque(y * Width + x))
                    count++;
            }

            return count;
        }

        private int CountRow(int y)
        {
            int count = 0;
            int start = y * Width;
            for (int x = 0; x < Width; x++)
            {
                if (IsOpaque(start + x))
                    count++;
            }

            return count;
        }

        private bool HasOpaqueColumnSide(int coordinate, bool lowerSide)
        {
            int start = lowerSide ? 0 : coordinate + 1;
            int end = lowerSide ? coordinate : Width;
            for (int x = start; x < end; x++)
            {
                if (CountColumn(x) > 0)
                    return true;
            }

            return false;
        }

        private bool HasOpaqueRowSide(int coordinate, bool lowerSide)
        {
            int start = lowerSide ? 0 : coordinate + 1;
            int end = lowerSide ? coordinate : Height;
            for (int y = start; y < end; y++)
            {
                if (CountRow(y) > 0)
                    return true;
            }

            return false;
        }

        private bool IsSeed(int pixelIndex, int seedCount)
        {
            for (int i = 0; i < seedCount; i++)
            {
                if (Seeds[i] == pixelIndex)
                    return true;
            }

            return false;
        }

        private bool IsOpaque(int pixelIndex)
        {
            return (uint)pixelIndex < (uint)Pixels.Length &&
                Pixels[pixelIndex].a > 0;
        }

        private int ManhattanDistance(int first, int second)
        {
            int2 firstPoint = new int2(first % Width, first / Width);
            int2 secondPoint = new int2(second % Width, second / Width);
            float2 distance = math.abs(firstPoint - secondPoint) *
                NormalizedWorldPixelScale();
            return (int)math.round(math.csum(distance));
        }

        private uint Hash(uint value)
        {
            value ^= RandomSeed + 0x9e3779b9u;
            value ^= value >> 16;
            value *= 0x7feb352du;
            value ^= value >> 15;
            value *= 0x846ca68bu;
            value ^= value >> 16;
            return value;
        }

        private static float HashToUnitFloat(uint value)
        {
            return (value & 0x00ffffffu) / 16777216f;
        }

        private void Push(FractureFrontierNode node)
        {
            int index = Heap.Length;
            Heap.Add(node);
            while (index > 0)
            {
                int parent = (index - 1) / 2;
                if (Heap[parent].Priority <= node.Priority)
                    break;

                Heap[index] = Heap[parent];
                index = parent;
            }

            Heap[index] = node;
        }

        private FractureFrontierNode Pop()
        {
            FractureFrontierNode result = Heap[0];
            int lastIndex = Heap.Length - 1;
            FractureFrontierNode last = Heap[lastIndex];
            Heap.RemoveAt(lastIndex);
            if (lastIndex == 0)
                return result;

            int index = 0;
            while (true)
            {
                int left = index * 2 + 1;
                if (left >= Heap.Length)
                    break;

                int right = left + 1;
                int child = right < Heap.Length &&
                    Heap[right].Priority < Heap[left].Priority
                    ? right
                    : left;
                if (Heap[child].Priority >= last.Priority)
                    break;

                Heap[index] = Heap[child];
                index = child;
            }

            Heap[index] = last;
            return result;
        }
    }
}
