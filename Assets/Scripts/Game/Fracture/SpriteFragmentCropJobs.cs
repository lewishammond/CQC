using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Fracture
{
    [BurstCompile]
    internal struct FragmentBoundsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Color32> Pixels;
        [ReadOnly] public NativeArray<int> Labels;
        [ReadOnly] public int Width;
        [ReadOnly] public int Height;

        [WriteOnly] public NativeArray<int4> Bounds;
        [WriteOnly] public NativeArray<int> OpaquePixelCounts;

        public void Execute(int pieceIndex)
        {
            int2 minimum = new int2(Width, Height);
            int2 maximum = new int2(-1, -1);
            int opaquePixelCount = 0;
            for (int i = 0; i < Pixels.Length; i++)
            {
                if (Labels[i] != pieceIndex || Pixels[i].a == 0)
                    continue;

                int2 pixel = new int2(i % Width, i / Width);
                minimum = math.min(minimum, pixel);
                maximum = math.max(maximum, pixel);
                opaquePixelCount++;
            }

            OpaquePixelCounts[pieceIndex] = opaquePixelCount;
            Bounds[pieceIndex] = opaquePixelCount > 0
                ? new int4(minimum, maximum + 1)
                : int4.zero;
        }
    }

    [BurstCompile]
    internal struct CropFragmentPixelsJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<Color32> SourcePixels;
        [ReadOnly] public NativeArray<int> Labels;
        [ReadOnly] public int PieceIndex;
        [ReadOnly] public int SourceWidth;
        [ReadOnly] public int2 CropOffset;
        [ReadOnly] public int CropWidth;

        [WriteOnly] public NativeArray<Color32> CroppedPixels;

        public void Execute(int croppedIndex)
        {
            int x = croppedIndex % CropWidth + CropOffset.x;
            int y = croppedIndex / CropWidth + CropOffset.y;
            int sourceIndex = y * SourceWidth + x;
            CroppedPixels[croppedIndex] = Labels[sourceIndex] == PieceIndex
                ? SourcePixels[sourceIndex]
                : default;
        }
    }
}
