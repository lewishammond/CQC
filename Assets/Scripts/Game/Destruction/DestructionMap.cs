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

            Color32[] sourcePixels = ReadPixels(texture);
            for (int i = 0; i < sourcePixels.Length; i++)
            {
                Color32 color = sourcePixels[i];

                // Convert RGB maps to luminance and use alpha as an additional mask.
                int luminance =
                    (color.r * 54 + color.g * 183 + color.b * 19) >> 8;
                pixels[i] = (byte)(luminance * color.a / 255);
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

        private static Color32[] ReadPixels(Texture2D texture)
        {
            if (texture.isReadable)
                return texture.GetPixels32();

            RenderTexture previous = RenderTexture.active;
            RenderTexture temporary = RenderTexture.GetTemporary(
                texture.width,
                texture.height,
                0,
                RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Linear);
            var readableCopy = new Texture2D(
                texture.width,
                texture.height,
                TextureFormat.RGBA32,
                false,
                true);

            try
            {
                Graphics.Blit(texture, temporary);
                RenderTexture.active = temporary;
                readableCopy.ReadPixels(
                    new Rect(0f, 0f, texture.width, texture.height),
                    0,
                    0,
                    false);
                readableCopy.Apply(false, false);
                return readableCopy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temporary);
                UnityEngine.Object.Destroy(readableCopy);
            }
        }
    }
}
