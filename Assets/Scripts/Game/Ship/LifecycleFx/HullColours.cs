using CQC.Game.Destruction;
using Unity.Collections;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// A handful of colours picked from a ship's hull sprite, so its debris and sparks match the ship like hit debris
    /// does. Sampled once when the effects wake, from the undamaged hull.
    /// </summary>
    internal sealed class HullColours
    {
        private const int SampleCount = 48;
        private const int Attempts = SampleCount * 8;
        private const byte MinAlpha = 128;

        private readonly Color[] m_Colours;
        private readonly int m_Count;

        public bool IsEmpty => m_Count == 0;

        public HullColours(SpriteRenderer hull)
        {
            m_Colours = new Color[SampleCount];
            Sprite sprite = hull != null ? hull.sprite : null;
            if (sprite == null || sprite.texture == null)
                return;

            Texture2D texture = sprite.texture;
            using var pixels = new NativeArray<Color32>(texture.width * texture.height, Allocator.Temp,
                NativeArrayOptions.UninitializedMemory);
            if (!TexturePixelReader.CopyTo(texture, pixels))
                return;

            Rect rect = sprite.textureRect;
            Color tint = hull.color;
            for (int i = 0; i < Attempts && m_Count < SampleCount; i++)
            {
                int x = (int)(rect.x + Random.value * rect.width);
                int y = (int)(rect.y + Random.value * rect.height);
                Color32 pixel = pixels[Mathf.Clamp(y, 0, texture.height - 1) * texture.width + Mathf.Clamp(x, 0, texture.width - 1)];
                if (pixel.a < MinAlpha)
                    continue;

                Color colour = (Color)pixel * tint;
                colour.a = 1f;
                m_Colours[m_Count++] = colour;
            }
        }

        /// <summary>A random hull colour; <paramref name="fallback"/> when the hull couldn't be sampled.</summary>
        public Color Pick(Color fallback) => m_Count > 0 ? m_Colours[Random.Range(0, m_Count)] : fallback;
    }
}
