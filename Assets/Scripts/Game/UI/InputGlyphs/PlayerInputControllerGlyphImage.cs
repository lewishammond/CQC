using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.InputGlyphs
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class PlayerInputControllerGlyphImage : GlyphImageBase
    {
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private InputGlyphSet previewControllerType;
        [SerializeField] private ControllerIconCatalog controllerIcons;

        private readonly Dictionary<string, Sprite> rasterSprites = new();

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            if (playerInput != null)
                playerInput.onControlsChanged += OnControlsChanged;
            Refresh();
        }

        private void OnDisable()
        {
            ControlGlyphs.ControlsChanged -= Refresh;
            if (playerInput != null)
                playerInput.onControlsChanged -= OnControlsChanged;
        }

        private void OnValidate() => Refresh();

        public void Refresh()
        {
            if (image == null || catalog == null)
                return;

            bool isPreview = !Application.isPlaying && previewControllerType != InputGlyphSet.None;
            ControllerIconEntry icon = null;
            bool found = isPreview
                ? controllerIcons != null && controllerIcons.TryGetIcon(previewControllerType, out icon)
                : controllerIcons != null && controllerIcons.TryGetIcon(playerInput, out icon);

            if (!found || icon.GlyphSet == InputGlyphSet.KeyboardMouse)
            {
                image.enabled = false;
                return;
            }

            ShowRasterIcon(icon.GlyphSet, icon.GlyphPath);
        }

        private void OnControlsChanged(PlayerInput _) => Refresh();

        private void ShowRasterIcon(InputGlyphSet set, string path)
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
