using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

// ReSharper disable UnassignedField.Global

namespace CQC.Game.Destruction
{
    /// <summary>
    ///     The texture-space result of a collision point lookup.
    /// </summary>
    public struct TextureCollisionPoint
    {
        /// <summary>Pixel coordinates in the full source texture.</summary>
        public int2 Pixel;

        /// <summary>Pixel's row-major index in the full source texture.</summary>
        public int PixelIndex;

        /// <summary>Colour at the closest hit pixel.</summary>
        public Color32 Color;

        /// <summary>World-space position of the centre of the closest pixel.</summary>
        public float2 WorldPosition;

        /// <summary>
        ///     World-space distance from the query point to the closest pixel.
        ///     PositiveInfinity when no pixel was found.
        /// </summary>
        public float Distance;

        /// <summary>
        ///     Squared world-space distance from the query point to the closest pixel.
        ///     PositiveInfinity when no pixel was found.
        /// </summary>
        public float DistanceSq;

        /// <summary>One when a valid pixel was found within the radius.</summary>
        public byte IsInside;

        public readonly bool IsInsideSprite => IsInside != 0;
    }

    /// <summary>
    ///     Finds the closest rendered sprite pixel within a world-space radius.
    ///     All Unity object state must be captured before this job is scheduled.
    /// </summary>
    [BurstCompile]
    public struct TextureCollisionPointJob : IJob
    {
        [ReadOnly] public float2 WorldPoint;

        /// <summary>Search radius in world units.</summary>
        [ReadOnly] public float Radius;

        /// <summary>
        ///     Minimum alpha required for a pixel to count as part of the sprite.
        ///     Use 1 to reject completely transparent pixels.
        /// </summary>
        [ReadOnly] public byte AlphaThreshold;

        [ReadOnly] public float4x4 WorldToLocal;
        [ReadOnly] public float4x4 LocalToWorld;

        [ReadOnly] public float2 SpriteBoundsMin;
        [ReadOnly] public float2 SpriteBoundsSize;

        [ReadOnly] public int2 TextureRectMin;
        [ReadOnly] public int2 TextureRectSize;

        [ReadOnly] public int TextureWidth;

        [ReadOnly] public bool FlipX;
        [ReadOnly] public bool FlipY;

        [ReadOnly] public NativeArray<Color32> Pixels;

        [WriteOnly] public NativeArray<TextureCollisionPoint> Output;

        public void Execute()
        {
            if (Radius < 0f ||
                !math.all(SpriteBoundsSize > 0f) ||
                !math.all(TextureRectSize > 0) ||
                TextureWidth <= 0)
            {
                Output[0] = NoHit();
                return;
            }

            var radiusSq = Radius * Radius;

            // Query point in sprite-local space.
            var localPoint =
                math.transform(
                    WorldToLocal,
                    new float3(WorldPoint, 0f)).xy;

            var localPixelSize =
                SpriteBoundsSize / TextureRectSize;

            // Transform the world-space radius into a conservative
            // local-space search AABB.
            var localX =
                math.mul(
                    WorldToLocal,
                    new float4(Radius, 0f, 0f, 0f)).xy;

            var localY =
                math.mul(
                    WorldToLocal,
                    new float4(0f, Radius, 0f, 0f)).xy;

            var localRadius =
                math.abs(localX) + math.abs(localY);

            var localMin = localPoint - localRadius;
            var localMax = localPoint + localRadius;

            var normalizedMin =
                (localMin - SpriteBoundsMin) /
                SpriteBoundsSize;

            var normalizedMax =
                (localMax - SpriteBoundsMin) /
                SpriteBoundsSize;

            var pixelMin =
                (int2)math.floor(
                    normalizedMin * TextureRectSize);

            var pixelMax =
                (int2)math.ceil(
                    normalizedMax * TextureRectSize);

            pixelMin = math.clamp(
                pixelMin,
                0,
                TextureRectSize - 1);

            pixelMax = math.clamp(
                pixelMax,
                0,
                TextureRectSize - 1);

            var closestDistanceSq = float.PositiveInfinity;

            int2 closestTexturePixel = default;
            var closestPixelIndex = -1;
            Color32 closestColor = default;
            float2 closestWorldPosition = default;

            for (var y = pixelMin.y; y <= pixelMax.y; y++)
            for (var x = pixelMin.x; x <= pixelMax.x; x++)
            {
                var spritePixel = new int2(x, y);

                // Centre of this rendered pixel in sprite-local space.
                var pixelLocal =
                    SpriteBoundsMin +
                    ((float2)spritePixel + 0.5f) *
                    localPixelSize;

                // Convert to world space so distance is measured
                // in the same units as Radius.
                var pixelWorld =
                    math.transform(
                        LocalToWorld,
                        new float3(pixelLocal, 0f)).xy;

                var distanceSq =
                    math.lengthsq(
                        pixelWorld - WorldPoint);

                // Outside radius or already worse than our current hit.
                if (distanceSq > radiusSq ||
                    distanceSq >= closestDistanceSq)
                    continue;

                var textureX = FlipX
                    ? TextureRectSize.x - 1 - x
                    : x;

                var textureY = FlipY
                    ? TextureRectSize.y - 1 - y
                    : y;

                var texturePixel =
                    TextureRectMin +
                    new int2(textureX, textureY);

                var pixelIndex =
                    texturePixel.y * TextureWidth +
                    texturePixel.x;

                if ((uint)pixelIndex >= (uint)Pixels.Length)
                    continue;

                var color = Pixels[pixelIndex];

                // Ignore transparent / insufficient-alpha pixels.
                if (color.a < AlphaThreshold)
                    continue;

                closestDistanceSq = distanceSq;
                closestTexturePixel = texturePixel;
                closestPixelIndex = pixelIndex;
                closestColor = color;
                closestWorldPosition = pixelWorld;
            }

            if (closestPixelIndex < 0)
            {
                Output[0] = NoHit();
                return;
            }

            Output[0] = new TextureCollisionPoint
            {
                Pixel = closestTexturePixel,
                PixelIndex = closestPixelIndex,
                Color = closestColor,
                WorldPosition = closestWorldPosition,
                DistanceSq = closestDistanceSq,
                Distance = math.sqrt(closestDistanceSq),
                IsInside = 1
            };
        }

        private static TextureCollisionPoint NoHit()
        {
            return new TextureCollisionPoint
            {
                PixelIndex = -1,
                WorldPosition = default,
                Distance = float.PositiveInfinity,
                DistanceSq = float.PositiveInfinity,
                IsInside = 0
            };
        }
    }
}