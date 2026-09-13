using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.InputGlyphs
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class GenericInputGlyphText : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private InputGlyphCatalog catalog;
        [TextArea] [SerializeField] private string template = "Press [input] to join";
        [SerializeField] private InputActionReference action;
        [SerializeField] private InputGlyphSet glyphSets = InputGlyphSet.KeyboardMouse | InputGlyphSet.Xbox | InputGlyphSet.PlayStation | InputGlyphSet.Switch;
        [SerializeField] private string separator = " / ";

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            ControlGlyphs.ControlsChanged -= Refresh;
        }

        private void Reset()
        {
            Refresh();
        }

        private void OnValidate()
        {
            Refresh();
        }

        public void Refresh()
        {
            if (text == null || catalog == null || action?.action == null)
            {
                return;
            }

            InputGlyphSet sets = ControlGlyphs.TryGetOverride(out InputGlyphSet forced) ? forced : glyphSets;
            StringBuilder tags = new();
            TMP_SpriteAsset spriteAsset = null;
            foreach (InputGlyphSet glyphSet in InputGlyphSets.Enumerate(sets))
            {
                string path = PlayerInputGlyphResolver.GetControlPathForGlyphSet(action.action, glyphSet);
                if (!catalog.TryGetTextGlyph(glyphSet, path, out string tag, out TMP_SpriteAsset glyphSpriteAsset))
                {
                    continue;
                }

                spriteAsset ??= glyphSpriteAsset;

                if (tags.Length > 0)
                {
                    tags.Append(separator);
                }

                tags.Append(ControlGlyphs.FormatTag(glyphSet, tag));
            }

            if (spriteAsset == null)
            {
                return;
            }

            text.spriteAsset = spriteAsset;
            text.text = template.Replace("[input]", tags.ToString(), StringComparison.Ordinal);
        }
    }
}
