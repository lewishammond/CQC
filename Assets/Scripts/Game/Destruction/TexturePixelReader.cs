using System.Collections.Generic;
using Unity.Collections;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Destruction
{
    /// <summary>
    /// Copies texture pixels without the managed array allocation performed by
    /// Texture2D.GetPixels32().
    /// <para>
    /// Textures without Read/Write go through the GPU, which stalls the main thread until the GPU catches up. In play
    /// mode each such texture is read once and kept: a level's rocks share a handful of art, destruction and height
    /// textures, so the first hit on every rock would otherwise stall. <see cref="Prewarm"/> does that read during
    /// loading instead.
    /// </para>
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class TexturePixelReader
    {
        private static readonly Dictionary<(Texture2D, bool), NativeArray<Color32>> s_ReadBack = new();

        /// <summary>Reads a texture that has no Read/Write now, so later copies don't stall the GPU.</summary>
        public static void Prewarm(Texture2D texture, bool linear = false)
        {
            if (texture == null || !Application.isPlaying || IsCpuReadable(texture))
                return;

            GetReadBack(texture, linear);
        }

        public static bool CopyTo(
            Texture2D texture,
            NativeArray<Color32> destination)
        {
            return CopyTo(texture, destination, false);
        }

        /// <summary>
        /// Linear copies keep data textures such as height maps byte-exact
        /// when they have to go through the GPU fallback.
        /// </summary>
        public static bool CopyTo(
            Texture2D texture,
            NativeArray<Color32> destination,
            bool linear)
        {
            if (texture == null ||
                !destination.IsCreated ||
                destination.Length < texture.width * texture.height)
            {
                return false;
            }

            if (IsCpuReadable(texture))
            {
                texture.GetPixelData<Color32>(0).CopyTo(destination);
                return true;
            }

            if (!Application.isPlaying)
                return CopyThroughReadableTexture(texture, destination, linear);

            NativeArray<Color32> pixels = GetReadBack(texture, linear);
            if (!pixels.IsCreated)
                return false;

            NativeArray<Color32>.Copy(pixels, destination, pixels.Length);
            return true;
        }

        private static bool IsCpuReadable(Texture2D texture) =>
            texture.isReadable && IsColor32Format(texture.format);

        private static NativeArray<Color32> GetReadBack(Texture2D texture, bool linear)
        {
            var key = (texture, linear);
            if (s_ReadBack.TryGetValue(key, out NativeArray<Color32> pixels))
                return pixels;

            pixels = new NativeArray<Color32>(texture.width * texture.height, Allocator.Persistent, NativeArrayOptions.UninitializedMemory);
            if (!CopyThroughReadableTexture(texture, pixels, linear))
            {
                pixels.Dispose();
                return default;
            }

            s_ReadBack.Add(key, pixels);
            return pixels;
        }

        [OnExitingPlayMode]
        private static void ReleaseReadBacks()
        {
            foreach (NativeArray<Color32> pixels in s_ReadBack.Values)
                pixels.Dispose();

            s_ReadBack.Clear();
        }

        private static bool IsColor32Format(TextureFormat format)
        {
            return format == TextureFormat.RGBA32 ||
                format == TextureFormat.ARGB32;
        }

        private static bool CopyThroughReadableTexture(
            Texture2D texture,
            NativeArray<Color32> destination,
            bool linear)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture temporary = RenderTexture.GetTemporary(
                texture.width,
                texture.height,
                0,
                RenderTextureFormat.ARGB32,
                linear
                    ? RenderTextureReadWrite.Linear
                    : RenderTextureReadWrite.Default);
            var readable = new Texture2D(
                texture.width,
                texture.height,
                TextureFormat.RGBA32,
                false,
                linear);

            try
            {
                Graphics.Blit(texture, temporary);
                RenderTexture.active = temporary;
                readable.ReadPixels(
                    new Rect(0f, 0f, texture.width, texture.height),
                    0,
                    0,
                    false);
                readable.Apply(false, false);
                readable.GetPixelData<Color32>(0).CopyTo(destination);
                return true;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(temporary);
                if (Application.isPlaying)
                    Object.Destroy(readable);
                else
                    Object.DestroyImmediate(readable);
            }
        }
    }
}
