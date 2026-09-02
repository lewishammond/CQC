using System;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    internal sealed class DestructionMap : IDisposable
    {
        private NativeArray<byte> pixels;

        public NativeArray<byte> Pixels => pixels;
        public int2 Size { get; private set; }

        public DestructionMap(Texture2D texture)
        {
            if (texture == null)
            {
                CreateFullyDestructibleFallback();
                return;
            }

            Size = new int2(texture.width, texture.height);
            pixels = new NativeArray<byte>(
                math.max(1, texture.width * texture.height),
                Allocator.Persistent,
                NativeArrayOptions.UninitializedMemory);

            var sourcePixels = new NativeArray<Color32>(
                texture.width * texture.height,
                Allocator.Temp,
                NativeArrayOptions.UninitializedMemory);
            try
            {
                if (!TexturePixelReader.CopyTo(texture, sourcePixels))
                    return;

                for (int i = 0; i < sourcePixels.Length; i++)
                {
                    Color32 color = sourcePixels[i];

                    // Convert RGB maps to luminance and use alpha as an additional mask.
                    int luminance =
                        (color.r * 54 + color.g * 183 + color.b * 19) >> 8;
                    pixels[i] = (byte)(luminance * color.a / 255);
                }
            }
            finally
            {
                sourcePixels.Dispose();
            }
        }

        public void Dispose()
        {
            if (pixels.IsCreated)
                pixels.Dispose();

            pixels = default;
            Size = default;
        }

        private void CreateFullyDestructibleFallback()
        {
            pixels = new NativeArray<byte>(1, Allocator.Persistent);
            pixels[0] = byte.MaxValue;
            Size = new int2(1, 1);
        }

    }
}
