using Unity.Collections;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CQC.Game.Destruction
{
    /// <summary>
    /// Finds and carries the PixelLight2D height map for runtime sprites. The
    /// height map travels as a sprite secondary texture named _HeightMap, so
    /// runtime sprites keep sharing the source material.
    /// </summary>
    public static class HeightMapSource
    {
        public const string HeightMapName = "_HeightMap";

        [NoAutoStaticsCleanup] private static readonly int s_HeightMapId = Shader.PropertyToID(HeightMapName);
        // Reusable scratch buffer; safe to survive a domain-reload-free play mode entry.
        [NoAutoStaticsCleanup] private static SecondarySpriteTexture[] s_SecondaryScratch;

        /// <summary>
        /// Height map aligned with the renderer's sprite texture: the sprite's
        /// _HeightMap secondary texture first, else the material's _HeightMap.
        /// </summary>
        public static bool TryGetHeightTexture(SpriteRenderer renderer, out Texture2D heightTexture)
        {
            heightTexture = null;
            if (renderer == null || renderer.sprite == null)
                return false;

            Sprite sprite = renderer.sprite;
            int count = ReadSecondaryTextures(sprite);
            for (int i = 0; i < count; i++)
            {
                if (s_SecondaryScratch[i].name == HeightMapName)
                {
                    heightTexture = s_SecondaryScratch[i].texture;
                    break;
                }
            }

            if (heightTexture == null)
            {
                Material material = renderer.sharedMaterial;
                if (material != null && material.HasTexture(s_HeightMapId))
                    heightTexture = material.GetTexture(s_HeightMapId) as Texture2D;
            }

            if (heightTexture == null)
                return false;

            Texture2D albedo = sprite.texture;
            if (heightTexture.width != albedo.width || heightTexture.height != albedo.height)
            {
                Debug.LogWarning(
                    $"Height map '{heightTexture.name}' is {heightTexture.width}x{heightTexture.height} but " +
                    $"'{albedo.name}' is {albedo.width}x{albedo.height}; runtime height updates are skipped.",
                    renderer);
                heightTexture = null;
                return false;
            }

            return true;
        }

        /// <summary>Reads the height texture's pixels without needing Read/Write.</summary>
        public static bool CopyHeights(Texture2D heightTexture, NativeArray<Color32> destination)
        {
            return TexturePixelReader.CopyTo(heightTexture, destination, true);
        }

        /// <summary>A linear, point-filtered texture for runtime height data.</summary>
        public static Texture2D CreateHeightTexture(int width, int height, string name)
        {
            return new Texture2D(
                width,
                height,
                GraphicsFormat.R8G8B8A8_UNorm,
                TextureCreationFlags.DontUploadUponCreate)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
        }

        /// <summary>
        /// Sprite.Create that keeps the source sprite's secondary textures and
        /// swaps in <paramref name="heightTexture"/> as _HeightMap when given.
        /// Secondary textures other than _HeightMap are only kept when the
        /// new sprite uses the source texture's layout.
        /// </summary>
        public static Sprite CreateSprite(
            Texture2D texture,
            Rect rect,
            Vector2 pivot,
            float pixelsPerUnit,
            Vector4 border,
            Sprite source,
            bool keepSourceLayout,
            Texture2D heightTexture)
        {
            int count = keepSourceLayout && source != null ? ReadSecondaryTextures(source) : 0;
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                if (s_SecondaryScratch[i].name != HeightMapName)
                    s_SecondaryScratch[kept++] = s_SecondaryScratch[i];
            }

            int total = kept + (heightTexture != null ? 1 : 0);
            SecondarySpriteTexture[] secondaries = null;
            if (total > 0)
            {
                secondaries = new SecondarySpriteTexture[total];
                for (int i = 0; i < kept; i++)
                    secondaries[i] = s_SecondaryScratch[i];
                if (heightTexture != null)
                {
                    secondaries[kept] = new SecondarySpriteTexture
                    {
                        name = HeightMapName,
                        texture = heightTexture
                    };
                }
            }

            return Sprite.Create(
                texture,
                rect,
                pivot,
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect,
                border,
                false,
                secondaries);
        }

        private static int ReadSecondaryTextures(Sprite sprite)
        {
            int count = sprite.GetSecondaryTextureCount();
            if (count == 0)
                return 0;
            if (s_SecondaryScratch == null || s_SecondaryScratch.Length < count)
                s_SecondaryScratch = new SecondarySpriteTexture[count];
            return sprite.GetSecondaryTextures(s_SecondaryScratch);
        }
    }
}
