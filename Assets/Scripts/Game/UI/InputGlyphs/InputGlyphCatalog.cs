using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace CQC.Game.UI.InputGlyphs
{
    [CreateAssetMenu(
        menuName = "CQC/UI/Input Glyph Catalog", order = -900,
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
            var entry = FindEntry(NormalizeSet(set), path, false);
            glyph = entry?.Glyph;
            return glyph != null;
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
            var entry = FindEntry(NormalizeSet(set), path, true);
            tag = entry == null ? null : $"<sprite name=\"{entry.TmpSpriteName}\">";
            return entry != null;
        }

        public bool TryGetTextGlyph(
            InputGlyphSet set,
            string path,
            out string tag,
            out TMP_SpriteAsset spriteAsset
        )
        {
            var entry = FindEntry(NormalizeSet(set), path, true, true);
            tag = entry == null ? null : $"<sprite name=\"{entry.TmpSpriteName}\">";
            spriteAsset = entry?.TmpSpriteAsset;
            return entry != null;
        }

        // Axis bindings (e.g. <Gamepad>/dpad/y) have no catalog entry of their own; they use the
        // "vertical"/"horizontal" glyphs, which the catalog stores under "glyph:<set>_<name>" paths.
        private GlyphEntry FindEntry(InputGlyphSet set, string path, bool needSpriteName, bool needSpriteAsset = false)
        {
            return FindExact(set, path, needSpriteName, needSpriteAsset)
                   ?? (TryGetAxisAlias(set, path, out var alias)
                       ? FindExact(set, alias, needSpriteName, needSpriteAsset)
                       : null);
        }

        private GlyphEntry FindExact(InputGlyphSet set, string path, bool needSpriteName, bool needSpriteAsset)
        {
            foreach (var entry in entries)
            {
                if (entry.GlyphSet != set)
                    continue;

                if (!string.Equals(entry.ControlPath, path, StringComparison.OrdinalIgnoreCase))
                    continue;

                if (needSpriteName && string.IsNullOrEmpty(entry.TmpSpriteName))
                    continue;

                if (needSpriteAsset && entry.TmpSpriteAsset == null)
                    continue;

                return entry;
            }

            return null;
        }

        private static bool TryGetAxisAlias(InputGlyphSet set, string path, out string alias)
        {
            alias = null;
            if (string.IsNullOrEmpty(path))
                return false;

            string prefix = set switch
            {
                InputGlyphSet.Xbox => "xbox",
                InputGlyphSet.PlayStation => "playstation",
                InputGlyphSet.Switch or InputGlyphSet.Switch2 => "switch",
                InputGlyphSet.SteamController => "steam",
                InputGlyphSet.SteamDeck => "steamdeck",
                _ => null
            };
            if (prefix == null)
                return false;

            string name = path.ToLowerInvariant() switch
            {
                "<gamepad>/dpad/y" => "dpad_vertical",
                "<gamepad>/dpad/x" => "dpad_horizontal",
                "<gamepad>/leftstick/y" => "stick_l_vertical",
                "<gamepad>/leftstick/x" => "stick_l_horizontal",
                "<gamepad>/rightstick/y" => "stick_r_vertical",
                "<gamepad>/rightstick/x" => "stick_r_horizontal",
                _ => null
            };
            if (name == null)
                return false;

            alias = $"glyph:{prefix}_{name}";
            return true;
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