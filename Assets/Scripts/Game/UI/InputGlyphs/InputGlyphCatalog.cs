using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.UI.InputGlyphs
{
    [CreateAssetMenu(menuName = "CQC/UI/Input Glyph Catalog", fileName = "InputGlyphCatalog")]
    public sealed class InputGlyphCatalog : ScriptableObject
    {
        [SerializeField] private List<GlyphEntry> entries = new();
        [SerializeField] private List<PlatformGlyphOverride> platformGlyphOverrides = new();

        /// <summary>
        /// Returns whether this glyph family is mandatory on the active runtime platform.
        /// Use this for console builds that must always show their platform's glyphs,
        /// independently of the player's active input device.
        /// </summary>
        public bool MustShow(InputGlyphSet glyphSet)
        {
            return TryGetRequiredGlyphSet(out InputGlyphSet requiredGlyphSet) && requiredGlyphSet == glyphSet;
        }

        public bool TryGetRequiredGlyphSet(out InputGlyphSet glyphSet)
        {
            foreach (PlatformGlyphOverride glyphOverride in platformGlyphOverrides)
            {
                if (glyphOverride.Platform == Application.platform)
                {
                    glyphSet = glyphOverride.GlyphSet;
                    return true;
                }
            }

            glyphSet = default;
            return false;
        }

        public bool TryGetSpriteTag(InputGlyphSet glyphSet, string controlPath, out string spriteTag)
        {
            foreach (GlyphEntry entry in entries)
            {
                if (entry.GlyphSet == glyphSet && string.Equals(entry.ControlPath, controlPath, StringComparison.OrdinalIgnoreCase))
                {
                    spriteTag = $"<sprite name=\"{entry.SpriteName}\">";
                    return true;
                }
            }

            spriteTag = null;
            return false;
        }
    }

    public enum InputGlyphSet
    {
        KeyboardMouse,
        Xbox,
        PlayStation,
        Switch,
        Switch2,
        SteamController,
        SteamDeck,
        GenericGamepad
    }

    [Serializable]
    public sealed class GlyphEntry
    {
        [field: SerializeField] public InputGlyphSet GlyphSet { get; private set; }
        [field: SerializeField] public string ControlPath { get; private set; }
        [field: SerializeField] public string SpriteName { get; private set; }
    }

    [Serializable]
    public sealed class PlatformGlyphOverride
    {
        [field: SerializeField] public RuntimePlatform Platform { get; private set; }
        [field: SerializeField] public InputGlyphSet GlyphSet { get; private set; }
    }
}
