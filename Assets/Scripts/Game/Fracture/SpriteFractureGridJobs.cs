using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace CQC.Game.Fracture
{
    [BurstCompile]
    internal struct BuildFractureGridJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Color32> SourcePixels;
        [ReadOnly] public int SourceWidth;
        [ReadOnly] public int SourceHeight;
        [ReadOnly] public int GridWidth;
        [ReadOnly] public int PixelSize;

        [WriteOnly] public NativeArray<Color32> GridPixels;

        public void Execute(int gridIndex)
        {
            int gridX = gridIndex % GridWidth;
            int gridY = gridIndex / GridWidth;
            int startX = gridX * PixelSize;
            int startY = gridY * PixelSize;
            int endX = Unity.Mathematics.math.min(
                SourceWidth,
                startX + PixelSize);
            int endY = Unity.Mathematics.math.min(
                SourceHeight,
                startY + PixelSize);

            for (int y = startY; y < endY; y++)
            {
                int row = y * SourceWidth;
                for (int x = startX; x < endX; x++)
                {
                    Color32 pixel = SourcePixels[row + x];
                    if (pixel.a == 0)
                        continue;

                    GridPixels[gridIndex] = pixel;
                    return;
                }
            }

            GridPixels[gridIndex] = default;
        }
    }

    [BurstCompile]
    internal struct ExpandFractureLabelsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Color32> SourcePixels;
        [ReadOnly] public NativeArray<int> GridLabels;
        [ReadOnly] public int SourceWidth;
        [ReadOnly] public int GridWidth;
        [ReadOnly] public int PixelSize;

        [WriteOnly] public NativeArray<int> Labels;

        public void Execute(int sourceIndex)
        {
            if (SourcePixels[sourceIndex].a == 0)
            {
                Labels[sourceIndex] = -1;
                return;
            }

            int sourceX = sourceIndex % SourceWidth;
            int sourceY = sourceIndex / SourceWidth;
            int gridIndex = sourceY / PixelSize * GridWidth +
                sourceX / PixelSize;
            Labels[sourceIndex] = GridLabels[gridIndex];
        }
    }
}
