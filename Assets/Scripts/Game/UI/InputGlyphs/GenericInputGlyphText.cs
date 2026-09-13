using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.UI.InputGlyphs
{
    /// <summary>
    /// Renders a localized prompt with a fixed, platform-filtered glyph sequence. Unlike
    /// <see cref="LocalizedInputGlyphText"/>, it deliberately has no PlayerInput dependency.
    /// Use it for prompts such as "Press [input:Join] to join" on a player-join screen.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GenericInputGlyphText : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private InputGlyphCatalog glyphCatalog;
        [SerializeField] private LocalizedString localizedString;
        [SerializeField] private GenericInputToken[] inputTokens;

        private string resolvedLocalizedText;

        private void Reset()
        {
            text = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            if (localizedString != null)
            {
                localizedString.StringChanged += OnLocalizedStringChanged;
                localizedString.RefreshString();
            }
        }

        private void OnDisable()
        {
            if (localizedString != null)
            {
                localizedString.StringChanged -= OnLocalizedStringChanged;
            }
        }

        public void Refresh()
        {
            if (text == null || string.IsNullOrEmpty(resolvedLocalizedText))
            {
                return;
            }

            string result = resolvedLocalizedText;
            foreach (GenericInputToken inputToken in inputTokens)
            {
                result = result.Replace(inputToken.Token, inputToken.GetText(glyphCatalog), StringComparison.Ordinal);
            }

            text.text = result;
        }

        private void OnLocalizedStringChanged(string value)
        {
            resolvedLocalizedText = value;
            Refresh();
        }
    }

    [Serializable]
    public sealed class GenericInputToken
    {
        [field: SerializeField] public string Token { get; private set; }
        [field: SerializeField] public string Separator { get; private set; } = "/";
        [field: SerializeField] public string FallbackText { get; private set; } = string.Empty;
        [SerializeField] private GenericGlyph[] glyphs;

        public string GetText(InputGlyphCatalog catalog)
        {
            if (catalog == null)
            {
                return FallbackText;
            }

            StringBuilder result = new();
            bool hasRequiredGlyphSet = catalog.TryGetRequiredGlyphSet(out InputGlyphSet requiredGlyphSet);
            foreach (GenericGlyph glyph in glyphs)
            {
                if (hasRequiredGlyphSet && glyph.GlyphSet != requiredGlyphSet)
                {
                    continue;
                }

                if (!catalog.TryGetSpriteTag(glyph.GlyphSet, glyph.ControlPath, out string spriteTag))
                {
                    continue;
                }

                if (result.Length > 0)
                {
                    result.Append(Separator);
                }

                result.Append(spriteTag);
            }

            return result.Length > 0 ? result.ToString() : FallbackText;
        }
    }

    [Serializable]
    public sealed class GenericGlyph
    {
        [field: SerializeField] public InputGlyphSet GlyphSet { get; private set; }
        [field: SerializeField] public string ControlPath { get; private set; }
    }
}
