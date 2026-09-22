using UnityEngine;
using UnityEngine.UI;

using System.Collections.Generic;
using TMPro;

namespace CQC.Game.UI.InputGlyphs
{
    public abstract class GlyphImageBase : MonoBehaviour
    {
        [SerializeField] protected Image image;
        [SerializeField] protected InputGlyphCatalog catalog;

        private readonly Dictionary<string, Sprite> rasterSprites = new();

        protected void Show(InputGlyphSet set, string path)
        {
            if (!catalog.TryGetGlyph(set, path, out Sprite glyph) &&
                !(set != InputGlyphSet.GenericGamepad && catalog.TryGetGlyph(InputGlyphSet.GenericGamepad, path, out glyph)))
            {
                image.enabled = false;
                return;
            }

            image.enabled = true;
            image.sprite = glyph;
            image.color = ControlGlyphs.GetColor(set);
        }

        protected void ShowRasterIcon(InputGlyphSet set, string path)
        {
            if (!catalog.TryGetTextGlyph(set, path, out string tag, out TMP_SpriteAsset spriteAsset))
            {
                image.enabled = false;
                return;
            }

            int firstQuote = tag.IndexOf('"') + 1;
            int lastQuote = tag.LastIndexOf('"');
            if (firstQuote <= 0 || lastQuote <= firstQuote)
            {
                image.enabled = false;
                return;
            }

            string spriteName = tag.Substring(firstQuote, lastQuote - firstQuote);
            int glyphIndex = spriteAsset.GetSpriteIndexFromName(spriteName);
            Texture2D texture = spriteAsset.spriteSheet as Texture2D;
            if (glyphIndex < 0 || texture == null)
            {
                image.enabled = false;
                return;
            }

            var glyph = spriteAsset.spriteGlyphTable[glyphIndex];
            string cacheKey = $"{spriteAsset.name}:{texture.width}x{texture.height}:{glyph.glyphRect.width}x{glyph.glyphRect.height}:{spriteName}";
            if (!rasterSprites.TryGetValue(cacheKey, out Sprite sprite))
            {
                sprite = Sprite.Create(
                    texture,
                    new Rect(glyph.glyphRect.x, glyph.glyphRect.y, glyph.glyphRect.width, glyph.glyphRect.height),
                    new Vector2(0.5f, 0.5f),
                    128f);
                rasterSprites.Add(cacheKey, sprite);
            }

            image.enabled = true;
            image.sprite = sprite;
            image.color = ControlGlyphs.GetColor(set);
        }
    }
}
