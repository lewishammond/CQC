namespace CQC.Game.Destruction
{
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    [BurstCompile]
    public struct TextureHoleFromCollisionJob : IJob
    {
        [ReadOnly]
        public NativeArray<TextureCollisionPoint> CollisionResult;

        /// <summary>Hole radius in pixels.</summary>
        [ReadOnly]
        public float Radius;

        [ReadOnly]
        public int TextureWidth;

        [ReadOnly]
        public int TextureHeight;

        public NativeArray<Color32> Pixels;

        public void Execute()
        {
            TextureCollisionPoint hit = CollisionResult[0];

            if (!hit.IsInsideSprite ||
                hit.PixelIndex < 0 ||
                Radius <= 0f ||
                TextureWidth <= 0 ||
                TextureHeight <= 0)
            {
                return;
            }

            int2 centerPixel = hit.Pixel;
            float radiusSq = Radius * Radius;

            int minX = math.max(
                0,
                (int)math.floor(centerPixel.x - Radius));

            int maxX = math.min(
                TextureWidth - 1,
                (int)math.ceil(centerPixel.x + Radius));

            int minY = math.max(
                0,
                (int)math.floor(centerPixel.y - Radius));

            int maxY = math.min(
                TextureHeight - 1,
                (int)math.ceil(centerPixel.y + Radius));

            float2 center =
                new float2(
                    centerPixel.x + 0.5f,
                    centerPixel.y + 0.5f);

            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float2 pixelCenter =
                        new float2(
                            x + 0.5f,
                            y + 0.5f);

                    float distanceSq =
                        math.lengthsq(pixelCenter - center);

                    if (distanceSq > radiusSq)
                        continue;

                    int pixelIndex =
                        y * TextureWidth + x;

                    Color32 color = Pixels[pixelIndex];
                    color.a = 0;
                    Pixels[pixelIndex] = color;
                }
            }
        }
    }
}
}