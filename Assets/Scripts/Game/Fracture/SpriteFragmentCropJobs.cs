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
        [ReadOnly] public int SourceHeight;
        [ReadOnly] public int2 CropOffset;
        [ReadOnly] public int CropWidth;
        [ReadOnly] public float ExposedEdgeDarkening;
        [ReadOnly] public int ExposedEdgeWidthPixels;
        // Height map aligned with SourcePixels; empty when the sprite is not height-lit.
        [ReadOnly] public NativeArray<Color32> SourceHeights;

        [WriteOnly] public NativeArray<Color32> CroppedPixels;
        // Same length as CroppedPixels when SourceHeights is set, otherwise empty.
        [WriteOnly] public NativeArray<Color32> CroppedHeights;

        public void Execute(int croppedIndex)
        {
            int x = croppedIndex % CropWidth + CropOffset.x;
            int y = croppedIndex / CropWidth + CropOffset.y;
            int sourceIndex = y * SourceWidth + x;
            bool hasHeights = CroppedHeights.Length > 0;
            if (Labels[sourceIndex] != PieceIndex)
            {
                CroppedPixels[croppedIndex] = default;
                if (hasHeights)
                    CroppedHeights[croppedIndex] = default;
                return;
            }

            Color32 color = SourcePixels[sourceIndex];
            if (ExposedEdgeDarkening <= 0f || !TouchesCutEdge(x, y))
            {
                CroppedPixels[croppedIndex] = color;
                if (hasHeights)
                    CroppedHeights[croppedIndex] = SourceHeights[sourceIndex];
                return;
            }

            // Cut edges darken and, on height-lit sprites, sink by the same amount.
            float brightness = 1f - math.saturate(ExposedEdgeDarkening);
            CroppedPixels[croppedIndex] = Scale(color, brightness);
            if (hasHeights)
                CroppedHeights[croppedIndex] = Scale(SourceHeights[sourceIndex], brightness);
        }

        private static Color32 Scale(Color32 color, float factor)
        {
            color.r = (byte)math.round(color.r * factor);
            color.g = (byte)math.round(color.g * factor);
            color.b = (byte)math.round(color.b * factor);
            return color;
        }

        private bool TouchesCutEdge(int centerX, int centerY)
        {
            int radius = math.max(1, ExposedEdgeWidthPixels);
            for (int offsetY = -radius; offsetY <= radius; offsetY++)
            {
                for (int offsetX = -radius; offsetX <= radius; offsetX++)
                {
                    if (math.abs(offsetX) + math.abs(offsetY) > radius)
                        continue;

                    int x = centerX + offsetX;
                    int y = centerY + offsetY;
                    if (x < 0 || x >= SourceWidth ||
                        y < 0 || y >= SourceHeight)
                    {
                        continue;
                    }

                    int index = y * SourceWidth + x;
                    if (SourcePixels[index].a > 0 &&
                        Labels[index] >= 0 &&
                        Labels[index] != PieceIndex)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
