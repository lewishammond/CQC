using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    /// <summary>
    /// Counts four-connected opaque regions inside one sprite texture rect.
    /// Corner-touching pixels are deliberately treated as disconnected because
    /// they do not form a material-width bridge or a usable collider connection.
    /// </summary>
    [BurstCompile]
    public struct OpaquePixelRegionCountJob : IJob
    {
        private const byte AlphaThreshold = 1;

        [ReadOnly] public NativeArray<Color32> Pixels;
        [ReadOnly] public int TextureWidth;
        [ReadOnly] public int TextureHeight;
        [ReadOnly] public int2 TextureRectMin;
        [ReadOnly] public int2 TextureRectSize;

        public NativeArray<byte> Visited;
        public NativeArray<int> Queue;
        public NativeArray<int> RegionCount;

        public void Execute()
        {
            if (RegionCount.IsCreated && RegionCount.Length > 0)
                RegionCount[0] = 0;

            int cellCount = TextureRectSize.x * TextureRectSize.y;
            if (!Pixels.IsCreated ||
                !Visited.IsCreated ||
                !Queue.IsCreated ||
                !RegionCount.IsCreated ||
                RegionCount.Length == 0 ||
                TextureWidth <= 0 ||
                TextureHeight <= 0 ||
                !math.all(TextureRectSize > 0) ||
                Visited.Length < cellCount ||
                Queue.Length < cellCount)
            {
                return;
            }

            for (int i = 0; i < cellCount; i++)
                Visited[i] = 0;

            int regions = 0;
            for (int index = 0; index < cellCount; index++)
            {
                if (Visited[index] != 0 || !IsOpaque(index))
                    continue;

                regions++;
                FloodRegion(index);
            }

            RegionCount[0] = regions;
        }

        private void FloodRegion(int startIndex)
        {
            int readIndex = 0;
            int writeIndex = 0;
            Queue[writeIndex++] = startIndex;
            Visited[startIndex] = 1;

            while (readIndex < writeIndex)
            {
                int index = Queue[readIndex++];
                int x = index % TextureRectSize.x;
                int y = index / TextureRectSize.x;

                TryVisit(x - 1, y, ref writeIndex);
                TryVisit(x + 1, y, ref writeIndex);
                TryVisit(x, y - 1, ref writeIndex);
                TryVisit(x, y + 1, ref writeIndex);
            }
        }

        private void TryVisit(int x, int y, ref int writeIndex)
        {
            if (x < 0 ||
                x >= TextureRectSize.x ||
                y < 0 ||
                y >= TextureRectSize.y)
            {
                return;
            }

            int index = y * TextureRectSize.x + x;
            if (Visited[index] != 0 || !IsOpaque(index))
                return;

            Visited[index] = 1;
            Queue[writeIndex++] = index;
        }

        private bool IsOpaque(int spriteIndex)
        {
            int spriteX = spriteIndex % TextureRectSize.x;
            int spriteY = spriteIndex / TextureRectSize.x;
            int textureX = TextureRectMin.x + spriteX;
            int textureY = TextureRectMin.y + spriteY;

            if (textureX < 0 ||
                textureX >= TextureWidth ||
                textureY < 0 ||
                textureY >= TextureHeight)
            {
                return false;
            }

            int textureIndex = textureY * TextureWidth + textureX;
            return (uint)textureIndex < (uint)Pixels.Length &&
                Pixels[textureIndex].a >= AlphaThreshold;
        }
    }
}
