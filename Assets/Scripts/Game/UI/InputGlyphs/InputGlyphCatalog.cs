using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CQC.Game.UI.InputGlyphs
{
    [CreateAssetMenu(
        menuName = "CQC/UI/Input Glyph Catalog",
        fileName = "InputGlyphCatalog"
    )]
    public sealed class InputGlyphCatalog : ScriptableObject
    {
        [SerializeField] private List<GlyphEntry> entries = new();

        public IReadOnlyList<GlyphEntry> Entries => entries;

        public bool TryGetGlyph(
            InputGlyphSet set,
            string path,
            out Sprite glyph
        )
        {
            set = NormalizeSet(set);

            foreach (var entry in entries)
            {
                if (entry.GlyphSet != set)
                    continue;

                if (!string.Equals(
                        entry.ControlPath,
                        path,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                glyph = entry.Glyph;
                return glyph != null;
            }

            glyph = null;
            return false;
        }

        public void ReplaceEntries(IEnumerable<GlyphEntry> glyphEntries)
        {
            entries = new List<GlyphEntry>(glyphEntries);
        }

        public bool TryGetSpriteTag(
            InputGlyphSet set,
            string path,
            out string tag
        )
        {
            set = NormalizeSet(set);

            foreach (var entry in entries)
            {
                if (entry.GlyphSet != set)
                    continue;

                if (!string.Equals(
                        entry.ControlPath,
                        path,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (string.IsNullOrEmpty(entry.TmpSpriteName))
                    continue;

                tag = $"<sprite name=\"{entry.TmpSpriteName}\">";
                return true;
            }

            tag = null;
            return false;
        }

        public bool TryGetTextGlyph(
            InputGlyphSet set,
            string path,
            out string tag,
            out TMP_SpriteAsset spriteAsset
        )
        {
            set = NormalizeSet(set);

            foreach (var entry in entries)
            {
                if (entry.GlyphSet != set)
                    continue;

                if (!string.Equals(
                        entry.ControlPath,
                        path,
                        StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (string.IsNullOrEmpty(entry.TmpSpriteName))
                    continue;

                if (entry.TmpSpriteAsset == null)
                    continue;

                tag = $"<sprite name=\"{entry.TmpSpriteName}\">";
                spriteAsset = entry.TmpSpriteAsset;

                return true;
            }

            tag = null;
            spriteAsset = null;

            return false;
        }

        private static InputGlyphSet NormalizeSet(InputGlyphSet set)
        {
            return set == InputGlyphSet.GenericGamepad
                ? InputGlyphSet.Xbox
                : set;
        }
    }

    [Flags]
    public enum InputGlyphSet
    {
        None = 0,

        KeyboardMouse = 1,
        Xbox = 2,
        PlayStation = 4,
        Switch = 8,
        Switch2 = 16,
        SteamController = 32,
        SteamDeck = 64,
        GenericGamepad = 128
    }

    public static class InputGlyphSets
    {
        private static readonly InputGlyphSet[] Values =
        {
            InputGlyphSet.KeyboardMouse,
            InputGlyphSet.Xbox,
            InputGlyphSet.PlayStation,
            InputGlyphSet.Switch,
            InputGlyphSet.Switch2,
            InputGlyphSet.SteamController,
            InputGlyphSet.SteamDeck,
            InputGlyphSet.GenericGamepad
        };

        public static IEnumerable<InputGlyphSet> Enumerate(InputGlyphSet sets)
        {
            foreach (var value in Values)
            {
                if ((sets & value) != 0)
                {
                    yield return value;
                }
            }
        }
    }

    [Serializable]
    public sealed class GlyphEntry
    {
        [field: SerializeField]
        public InputGlyphSet GlyphSet { get; private set; }

        [field: SerializeField]
        public string ControlPath { get; private set; }

        [field: SerializeField]
        public Sprite Glyph { get; private set; }

        [field: SerializeField]
        public TMP_SpriteAsset TmpSpriteAsset { get; private set; }

        [field: SerializeField]
        public string TmpSpriteName { get; private set; }

        public static GlyphEntry Create(
            InputGlyphSet set,
            string path,
            Sprite glyph,
            TMP_SpriteAsset tmpSpriteAsset,
            string name
        )
        {
            return new GlyphEntry
            {
                GlyphSet = set,
                ControlPath = path,
                Glyph = glyph,
                TmpSpriteAsset = tmpSpriteAsset,
                TmpSpriteName = name
            };
        }
    }
}