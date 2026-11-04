using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        private Sprite runtimeSprite;
        private Texture2D runtimeTexture;
        private Texture2D runtimeHeightTexture;

        private void ReplaceSprite(
            Sprite oldSprite,
            NativeArray<Color32> pixels)
        {
            bool hasHeights = workingHeights.IsCreated && workingHeights.Length == pixels.Length;

            // Later batches only rewrite the runtime textures the current sprite already uses.
            if (oldSprite == runtimeSprite &&
                runtimeTexture != null &&
                hasHeights == (runtimeHeightTexture != null))
            {
                runtimeTexture.SetPixelData(pixels, 0);
                runtimeTexture.Apply(false);
                if (hasHeights)
                {
                    runtimeHeightTexture.SetPixelData(workingHeights, 0);
                    runtimeHeightTexture.Apply(false);
                }
                return;
            }

            var texture = new Texture2D(
                oldSprite.texture.width,
                oldSprite.texture.height,
                // The pixels are Color32, so the copy is always RGBA32 whatever the source imported as.
                oldSprite.texture.isDataSRGB ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm,
                TextureCreationFlags.DontUploadUponCreate)
            {
                name = $"{oldSprite.texture.name} (Destructible)",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            texture.SetPixelData(pixels, 0);
            texture.Apply(false);

            Texture2D heightTexture = null;
            if (hasHeights)
            {
                heightTexture = HeightMapSource.CreateHeightTexture(
                    texture.width,
                    texture.height,
                    $"{oldSprite.texture.name} Height (Destructible)");
                heightTexture.SetPixelData(workingHeights, 0);
                heightTexture.Apply(false);
            }

            Sprite sprite = HeightMapSource.CreateSprite(
                texture,
                oldSprite.rect,
                oldSprite.pivot / oldSprite.rect.size,
                oldSprite.pixelsPerUnit,
                oldSprite.border,
                oldSprite,
                true,
                heightTexture);
            sprite.name = $"{oldSprite.name} (Destructible)";

            spriteRenderer.sprite = sprite;
            DestroyRuntimeAssets();
            runtimeTexture = texture;
            runtimeHeightTexture = heightTexture;
            runtimeSprite = sprite;
        }

        private void DestroyRuntimeAssets()
        {
            if (runtimeSprite != null)
                Destroy(runtimeSprite);

            if (runtimeTexture != null)
                Destroy(runtimeTexture);

            if (runtimeHeightTexture != null)
                Destroy(runtimeHeightTexture);

            runtimeSprite = null;
            runtimeTexture = null;
            runtimeHeightTexture = null;
        }
    }
}
