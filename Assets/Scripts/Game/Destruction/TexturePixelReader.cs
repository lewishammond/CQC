using Unity.Collections;
using UnityEngine;

namespace CQC.Game.Destruction
{
    /// <summary>
    /// Copies texture pixels without the managed array allocation performed by
    /// Texture2D.GetPixels32().
    /// </summary>
    public static class TexturePixelReader
    {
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

            if (texture.isReadable && IsColor32Format(texture.format))
            {
                texture.GetPixelData<Color32>(0).CopyTo(destination);
                return true;
            }

            return CopyThroughReadableTexture(texture, destination, linear);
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
