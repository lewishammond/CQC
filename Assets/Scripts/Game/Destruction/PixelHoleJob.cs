using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using Random = Unity.Mathematics.Random;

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
        [ReadOnly] public int2 DestructionMapSize;
        [ReadOnly] public Color32 BrowningColor;
        [ReadOnly] public float BrowningStrength;
        [ReadOnly] public float BrowningRadius;
        [ReadOnly] public float CraterDepth;
        [ReadOnly] public float CraterRadius;
        [ReadOnly] public Unity.Mathematics.Random random;

        /// <summary>
        /// How far the hole's rim wobbles in and out, as a fraction of its radius. 0 keeps a clean circle.
        /// </summary>
        [ReadOnly] public float EdgeRoughness;

        /// <summary>
        /// Stretches the hole along <see cref="ElongationAxis"/> and flattens it across, keeping its area,
        /// so a scrape reads as a gouge rather than a punched circle. 1 or less keeps it round.
        /// </summary>
        [ReadOnly] public float Elongation;

        /// <summary>World-space unit direction the hole stretches along (the struck surface's tangent).</summary>
        [ReadOnly] public float2 ElongationAxis;

        /// <summary>
        /// Skips any pixel whose removal would split the opaque sprite into separate pieces (4-connected),
        /// so damage can notch and thin the shape but never cut part of it off.
        /// </summary>
        [ReadOnly] public bool KeepConnected;

        public NativeArray<Color32> Pixels;
        // Height map aligned with Pixels (red channel); empty when the sprite is not height-lit.
        public NativeArray<Color32> Heights;
        public NativeArray<int> DestroyedPixelCount;

        public void Execute()
        {
            DestroyedPixelCount[0] = 0;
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

            float randRadiusSq = (Radius * Radius) * random.NextFloat(0.75f, 2f);
            float2 localPixelSize = SpriteBoundsSize / TextureRectSize;
            float roughness = math.max(0f, EdgeRoughness);
            HoleShape shape = HoleShape.Create(ref random, roughness, Elongation, ElongationAxis);

            // Transform the world-space hole's reach to a conservative local AABB.
            // Block inclusion is tested back in world space, so non-uniform scale,
            // rotation, and scaled parents do not distort the destruction radius.
            float reach = math.sqrt(randRadiusSq) * shape.MaxStretch * (1f + roughness);
            float2 localCenter =
                math.transform(
                    WorldToLocal,
                    new float3(hit.WorldPosition, 0f)).xy;
            float2 localX =
                math.mul(
                    WorldToLocal,
                    new float4(reach, 0f, 0f, 0f)).xy;
            float2 localY =
                math.mul(
                    WorldToLocal,
                    new float4(0f, reach, 0f, 0f)).xy;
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

            bool sinkCrater = Heights.Length > 0 && CraterDepth > 0f && CraterRadius > 0f;
            var craterPixels = sinkCrater
                ? new NativeList<int2>(64, Allocator.Temp)
                : default;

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

                    float distanceSq =
                        shape.ShapedDistanceSq(blockCenterWorld - hit.WorldPosition);
                    if (distanceSq > randRadiusSq)
                        continue;

                    ClearBlock(
                        blockX,
                        blockY,
                        blockWidth,
                        blockHeight,
                        math.sqrt(distanceSq) / Radius,
                        localPixelSize,
                        new float2(
                            worldUnitsPerPixelX,
                            worldUnitsPerPixelY),
                        craterPixels);
                }
            }

            if (sinkCrater)
            {
                SinkCraterRim(
                    craterPixels,
                    localPixelSize,
                    new float2(worldUnitsPerPixelX, worldUnitsPerPixelY));
                craterPixels.Dispose();
            }
        }

        // A hole's outline: a circle optionally stretched along one axis, with a rim that wobbles in and out by a
        // few random harmonics of the angle around the centre. Every ray from the centre crosses the rim once, so the
        // hole never leaves islands of material inside it.
        private struct HoleShape
        {
            private float4 frequencies;
            private float4 phases;
            private float4 amplitudes;
            private float roughness;
            private float2 axis;
            private float alongScale;
            private float acrossScale;

            public float MaxStretch => 1f / alongScale;

            public static HoleShape Create(ref Random random, float roughness, float elongation, float2 axis)
            {
                float stretch = math.sqrt(math.max(1f, elongation));
                // Broad lumps dominate; the higher harmonics add the jagged detail.
                float4 amplitudes = new float4(0.45f, 0.28f, 0.17f, 0.1f) * random.NextFloat4(0.5f, 1.5f);
                return new HoleShape
                {
                    // Whole-number frequencies so the rim joins up all the way round.
                    frequencies = math.floor(random.NextFloat4(new float4(2f, 5f, 9f, 14f), new float4(5f, 9f, 14f, 21f))),
                    phases = random.NextFloat4(0f, 2f * math.PI),
                    amplitudes = amplitudes / math.csum(amplitudes),
                    roughness = roughness,
                    axis = math.lengthsq(axis) > math.EPSILON ? math.normalize(axis) : new float2(1f, 0f),
                    alongScale = 1f / stretch,
                    acrossScale = stretch
                };
            }

            // Squared distance as if the hole were a plain circle: offsets past a bulge in the rim read as nearer.
            public float ShapedDistanceSq(float2 worldOffset)
            {
                float2 shaped = new float2(
                    math.dot(worldOffset, axis) * alongScale,
                    math.dot(worldOffset, new float2(-axis.y, axis.x)) * acrossScale);
                if (roughness <= 0f)
                    return math.lengthsq(shaped);

                float angle = math.atan2(shaped.y, shaped.x);
                float wobble = math.dot(amplitudes, math.sin(frequencies * angle + phases));
                float rim = math.max(0.15f, 1f + roughness * wobble);
                return math.lengthsq(shaped) / (rim * rim);
            }
        }

        private void ClearBlock(
            int blockX,
            int blockY,
            int blockWidth,
            int blockHeight,
            float normalizedDistance,
            float2 localPixelSize,
            float2 worldUnitsPerPixel,
            NativeList<int2> craterPixels)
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

                    byte destructibility = SampleDestructibility(texturePixel);
                    if (destructibility == 0)
                        continue;

                    if (normalizedDistance > destructibility / 255f)
                        continue;

                    Color32 color = Pixels[pixelIndex];
                    if (color.a == 0)
                        continue;

                    if (KeepConnected && WouldDisconnect(texturePixel))
                        continue;

                    color.a = 0;
                    Pixels[pixelIndex] = color;
                    DestroyedPixelCount[0]++;
                    if (pixelIndex < Heights.Length)
                        Heights[pixelIndex] = default;
                    if (craterPixels.IsCreated)
                        craterPixels.Add(texturePixel);

                    BrownPixelsAround(
                        texturePixel,
                        localPixelSize,
                        worldUnitsPerPixel);
                }
            }
        }

        private void BrownPixelsAround(
            int2 destroyedPixel,
            float2 localPixelSize,
            float2 worldUnitsPerPixel)
        {
            float radius = math.max(0f, BrowningRadius);
            float baseStrength = math.saturate(BrowningStrength);
            if (radius <= 0f || baseStrength <= 0f)
                return;

            int pixelRadiusX = (int)math.ceil(
                radius / math.max(worldUnitsPerPixel.x, math.EPSILON));
            int pixelRadiusY = (int)math.ceil(
                radius / math.max(worldUnitsPerPixel.y, math.EPSILON));
            float radiusSq = radius * radius;

            for (int offsetY = -pixelRadiusY;
                 offsetY <= pixelRadiusY;
                 offsetY++)
            {
                for (int offsetX = -pixelRadiusX;
                     offsetX <= pixelRadiusX;
                     offsetX++)
                {
                    if (offsetX == 0 && offsetY == 0)
                        continue;

                    float2 localOffset =
                        new float2(offsetX, offsetY) * localPixelSize;
                    float2 worldOffset = math.mul(
                        LocalToWorld,
                        new float4(localOffset, 0f, 0f)).xy;
                    float distanceSq = math.lengthsq(worldOffset);
                    if (distanceSq > radiusSq)
                        continue;

                    float falloff = math.saturate(
                        1f - math.sqrt(distanceSq) / radius);
                    BrownPixel(
                        destroyedPixel + new int2(offsetX, offsetY),
                        baseStrength * falloff);
                }
            }
        }

        // Sinks surviving pixels around this shot's hole once, by their distance to the nearest pixel it
        // destroyed, so a hole reads as a dented crater and repeated shots deepen it gradually.
        private void SinkCraterRim(
            NativeList<int2> destroyedPixels,
            float2 localPixelSize,
            float2 worldUnitsPerPixel)
        {
            if (destroyedPixels.Length == 0)
                return;

            float radius = CraterRadius;
            int2 pixelRadius = new int2(
                (int)math.ceil(radius / math.max(worldUnitsPerPixel.x, math.EPSILON)),
                (int)math.ceil(radius / math.max(worldUnitsPerPixel.y, math.EPSILON)));
            int2 minimum = destroyedPixels[0];
            int2 maximum = destroyedPixels[0];
            for (int i = 1; i < destroyedPixels.Length; i++)
            {
                minimum = math.min(minimum, destroyedPixels[i]);
                maximum = math.max(maximum, destroyedPixels[i]);
            }

            minimum = math.max(minimum - pixelRadius, TextureRectMin);
            maximum = math.min(maximum + pixelRadius, TextureRectMin + TextureRectSize - 1);
            float radiusSq = radius * radius;
            for (int y = minimum.y; y <= maximum.y; y++)
            {
                for (int x = minimum.x; x <= maximum.x; x++)
                {
                    int2 pixel = new int2(x, y);
                    float nearestSq = float.MaxValue;
                    for (int i = 0; i < destroyedPixels.Length; i++)
                    {
                        float2 localOffset = (float2)(pixel - destroyedPixels[i]) * localPixelSize;
                        float2 worldOffset = math.mul(
                            LocalToWorld,
                            new float4(localOffset, 0f, 0f)).xy;
                        nearestSq = math.min(nearestSq, math.lengthsq(worldOffset));
                    }

                    if (nearestSq <= radiusSq)
                        SinkPixel(pixel, CraterDepth * math.saturate(1f - math.sqrt(nearestSq) / radius));
                }
            }
        }

        // Lowers a surviving pixel's height so holes read as dented craters; never raises it.
        private void SinkPixel(int2 texturePixel, float depth)
        {
            if (depth <= 0f || !IsInsideRect(texturePixel))
                return;

            int pixelIndex =
                texturePixel.y * TextureWidth + texturePixel.x;
            if ((uint)pixelIndex >= (uint)Heights.Length ||
                Pixels[pixelIndex].a == 0)
            {
                return;
            }

            Color32 height = Heights[pixelIndex];
            int sunk = math.max(0, height.r - (int)math.round(depth * 255f));
            height.r = height.g = height.b = (byte)sunk;
            Heights[pixelIndex] = height;
        }

        // Removing a pixel keeps the sprite 4-connected when its opaque edge neighbours (E, N, W, S) are already
        // linked to each other around it, through opaque corner pixels. Applied one pixel at a time, this local test
        // keeps the whole sprite in one piece.
        private bool WouldDisconnect(int2 texturePixel)
        {
            // Ring order E, NE, N, NW, W, SW, S, SE: even entries share an edge with the pixel, odd ones a corner.
            bool e = IsOpaque(texturePixel + new int2(1, 0));
            bool ne = IsOpaque(texturePixel + new int2(1, 1));
            bool n = IsOpaque(texturePixel + new int2(0, 1));
            bool nw = IsOpaque(texturePixel + new int2(-1, 1));
            bool w = IsOpaque(texturePixel + new int2(-1, 0));
            bool sw = IsOpaque(texturePixel + new int2(-1, -1));
            bool s = IsOpaque(texturePixel + new int2(0, -1));
            bool se = IsOpaque(texturePixel + new int2(1, -1));

            int edges = (e ? 1 : 0) + (n ? 1 : 0) + (w ? 1 : 0) + (s ? 1 : 0);
            int links = (e && ne && n ? 1 : 0) + (n && nw && w ? 1 : 0) +
                (w && sw && s ? 1 : 0) + (s && se && e ? 1 : 0);

            // Four edges joined by four corners form a closed ring: one piece, not zero.
            int pieces = edges == links ? math.min(edges, 1) : edges - links;
            return pieces > 1;
        }

        private bool IsOpaque(int2 texturePixel)
        {
            return IsInsideRect(texturePixel) &&
                Pixels[texturePixel.y * TextureWidth + texturePixel.x].a != 0;
        }

        private bool IsInsideRect(int2 texturePixel)
        {
            return texturePixel.x >= TextureRectMin.x &&
                texturePixel.y >= TextureRectMin.y &&
                texturePixel.x < TextureRectMin.x + TextureRectSize.x &&
                texturePixel.y < TextureRectMin.y + TextureRectSize.y;
        }

        private void BrownPixel(int2 texturePixel, float strength)
        {
            if (strength <= 0f || !IsInsideRect(texturePixel))
                return;

            int pixelIndex =
                texturePixel.y * TextureWidth + texturePixel.x;
            if ((uint)pixelIndex >= (uint)Pixels.Length)
                return;

            Color32 color = Pixels[pixelIndex];
            if (color.a == 0)
                return;

            color.r = BlendChannel(color.r, BrowningColor.r, strength);
            color.g = BlendChannel(color.g, BrowningColor.g, strength);
            color.b = BlendChannel(color.b, BrowningColor.b, strength);
            Pixels[pixelIndex] = color;
        }

        private static byte BlendChannel(byte from, byte to, float strength)
        {
            return (byte)math.clamp(
                (int)math.round(math.lerp((float)from, to, strength)),
                0,
                255);
        }

        private byte SampleDestructibility(int2 texturePixel)
        {
            if (!DestructionMap.IsCreated ||
                DestructionMap.Length == 0 ||
                !math.all(DestructionMapSize > 0))
            {
                return byte.MaxValue;
            }

            int2 mapPixel = new int2(
                texturePixel.x * DestructionMapSize.x / TextureWidth,
                texturePixel.y * DestructionMapSize.y / TextureHeight);
            mapPixel = math.clamp(mapPixel, 0, DestructionMapSize - 1);

            return DestructionMap[
                mapPixel.y * DestructionMapSize.x + mapPixel.x];
        }
    }
}
