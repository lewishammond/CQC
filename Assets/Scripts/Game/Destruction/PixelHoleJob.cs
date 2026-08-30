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
        [ReadOnly] public NativeArray<TextureCollisionPoint> CollisionResult;

        /// <summary>Hole radius in world units.</summary>
        [ReadOnly] public float Radius;

        /// <summary>Approximate size of each erased square in world units.</summary>
        [ReadOnly] public float WorldPixelSize;

        [ReadOnly] public float4x4 WorldToLocal;
        [ReadOnly] public float4x4 LocalToWorld;
        [ReadOnly] public float2 SpriteBoundsMin;
        [ReadOnly] public float2 SpriteBoundsSize;
        [ReadOnly] public int2 TextureRectMin;
        [ReadOnly] public int2 TextureRectSize;
        [ReadOnly] public int TextureWidth;
        [ReadOnly] public int TextureHeight;
        [ReadOnly] public bool FlipX;
        [ReadOnly] public bool FlipY;
        [ReadOnly] public NativeArray<byte> DestructionMap;
        [ReadOnly] public float DestructionMapRatio;

        public NativeArray<Color32> Pixels;

        public void Execute()
        {
            TextureCollisionPoint hit = CollisionResult[0];

            if (!hit.IsInsideSprite ||
                hit.PixelIndex < 0 ||
                Radius <= 0f ||
                WorldPixelSize <= 0f ||
                !math.all(SpriteBoundsSize > 0f) ||
                !math.all(TextureRectSize > 0) ||
                TextureWidth <= 0 ||
                TextureHeight <= 0)
            {
                return;
            }

            float radiusSq = Radius * Radius;
            float2 localPixelSize = SpriteBoundsSize / TextureRectSize;

            // Transform the world-space circle to a conservative local AABB.
            // Block inclusion is tested back in world space, so non-uniform scale,
            // rotation, and scaled parents do not distort the destruction radius.
            float2 localCenter =
                math.transform(
                    WorldToLocal,
                    new float3(hit.WorldPosition, 0f)).xy;
            float2 localX =
                math.mul(
                    WorldToLocal,
                    new float4(Radius, 0f, 0f, 0f)).xy;
            float2 localY =
                math.mul(
                    WorldToLocal,
                    new float4(0f, Radius, 0f, 0f)).xy;
            float2 localRadius = math.abs(localX) + math.abs(localY);

            float2 normalizedMin =
                (localCenter - localRadius - SpriteBoundsMin) /
                SpriteBoundsSize;
            float2 normalizedMax =
                (localCenter + localRadius - SpriteBoundsMin) /
                SpriteBoundsSize;

            int2 spritePixelMin =
                (int2)math.floor(normalizedMin * TextureRectSize);
            int2 spritePixelMax =
                (int2)math.ceil(normalizedMax * TextureRectSize);

            spritePixelMin = math.clamp(spritePixelMin, 0, TextureRectSize - 1);
            spritePixelMax = math.clamp(spritePixelMax, 0, TextureRectSize - 1);

            float worldUnitsPerPixelX = math.length(
                math.mul(
                    LocalToWorld,
                    new float4(localPixelSize.x, 0f, 0f, 0f)).xy);
            float worldUnitsPerPixelY = math.length(
                math.mul(
                    LocalToWorld,
                    new float4(0f, localPixelSize.y, 0f, 0f)).xy);

            if (worldUnitsPerPixelX <= math.EPSILON ||
                worldUnitsPerPixelY <= math.EPSILON)
            {
                return;
            }

            int2 blockSize = new int2(
                math.max(1, (int)math.round(WorldPixelSize / worldUnitsPerPixelX)),
                math.max(1, (int)math.round(WorldPixelSize / worldUnitsPerPixelY)));
            blockSize = math.min(blockSize, TextureRectSize);

            int minBlockX = (spritePixelMin.x / blockSize.x) * blockSize.x;
            int minBlockY = (spritePixelMin.y / blockSize.y) * blockSize.y;

            for (int blockY = minBlockY;
                 blockY <= spritePixelMax.y;
                 blockY += blockSize.y)
            {
                int blockHeight = math.min(
                    blockSize.y,
                    TextureRectSize.y - blockY);

                for (int blockX = minBlockX;
                     blockX <= spritePixelMax.x;
                     blockX += blockSize.x)
                {
                    int blockWidth = math.min(
                        blockSize.x,
                        TextureRectSize.x - blockX);
                    float2 blockCenterLocal =
                        SpriteBoundsMin +
                        new float2(
                            blockX + blockWidth * 0.5f,
                            blockY + blockHeight * 0.5f) *
                        localPixelSize;
                    float2 blockCenterWorld =
                        math.transform(
                            LocalToWorld,
                            new float3(blockCenterLocal, 0f)).xy;

                    if (math.lengthsq(blockCenterWorld - hit.WorldPosition) > radiusSq)
                        continue;

                    ClearBlock(blockX, blockY, blockWidth, blockHeight);
                }
            }
        }

        private void ClearBlock(
            int blockX,
            int blockY,
            int blockWidth,
            int blockHeight)
        {
            for (int y = blockY; y < blockY + blockHeight; y++)
            {
                int textureY = FlipY
                    ? TextureRectSize.y - 1 - y
                    : y;

                for (int x = blockX; x < blockX + blockWidth; x++)
                {
                    int textureX = FlipX
                        ? TextureRectSize.x - 1 - x
                        : x;
                    int2 texturePixel =
                        TextureRectMin +
                        new int2(textureX, textureY);

                    if (texturePixel.x < 0 ||
                        texturePixel.x >= TextureWidth ||
                        texturePixel.y < 0 ||
                        texturePixel.y >= TextureHeight)
                    {
                        continue;
                    }

                    int pixelIndex =
                        texturePixel.y * TextureWidth + texturePixel.x;
                    Color32 color = Pixels[pixelIndex];
                    color.a = 0;
                    Pixels[pixelIndex] = color;
                }
            }
        }
    }
}
