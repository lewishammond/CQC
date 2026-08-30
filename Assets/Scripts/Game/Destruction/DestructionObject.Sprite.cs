using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        private Sprite runtimeSprite;
        private Texture2D runtimeTexture;

        private void ReplaceSprite(
            Sprite oldSprite,
            NativeArray<Color32> pixels)
        {
            var texture = new Texture2D(
                oldSprite.texture.width,
                oldSprite.texture.height,
                oldSprite.texture.graphicsFormat,
                TextureCreationFlags.DontUploadUponCreate)
            {
                name = $"{oldSprite.texture.name} (Destructible)",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };

            texture.SetPixels32(pixels.ToArray());
            texture.Apply(false);

            Sprite sprite = Sprite.Create(
                texture,
                oldSprite.rect,
                oldSprite.pivot / oldSprite.rect.size,
                oldSprite.pixelsPerUnit,
                0,
                SpriteMeshType.FullRect,
                oldSprite.border);
            sprite.name = $"{oldSprite.name} (Destructible)";

            spriteRenderer.sprite = sprite;
            DestroyRuntimeAssets();
            runtimeTexture = texture;
            runtimeSprite = sprite;
        }

        private void DestroyRuntimeAssets()
        {
            if (runtimeSprite != null)
                Destroy(runtimeSprite);

            if (runtimeTexture != null)
                Destroy(runtimeTexture);

            runtimeSprite = null;
            runtimeTexture = null;
        }
    }
}
