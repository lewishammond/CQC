using System;
using TMPro;
using UnityEngine;

namespace CQC.Game.Player.Names
{
    /// <summary>
    /// Lists every uppercase letter (A-Z plus accented / foreign letters) supported by ALL or ANY of a list of fonts (see <see cref="Mode"/>),
    /// so names can be validated against it. Symbols and digits are never included.
    /// Populate it with the custom inspector's "Scan Font" button or <see cref="EditorScanFont"/>.
    /// </summary>
    public enum FontMatchMode
    {
        /// <summary>A character is valid if every font supports it.</summary>
        All,
        /// <summary>A character is valid if at least one font supports it.</summary>
        Any,
    }

    [CreateAssetMenu(
        fileName = "FontValidCharacters",
        menuName = "CQC/Player/Names/Font Valid Characters",
        order = 1)]
    public class FontValidCharactersSet : ScriptableObject
    {
        [SerializeField] private TMP_FontAsset[] fonts = Array.Empty<TMP_FontAsset>();
        [SerializeField] private FontMatchMode mode = FontMatchMode.All;

        [SerializeField, HideInInspector] private string characters = string.Empty;

        public System.Collections.Generic.IReadOnlyList<TMP_FontAsset> Fonts => fonts;

        public FontMatchMode Mode => mode;

        /// <summary>All valid (uppercase) characters, sorted by code point.</summary>
        public string Characters => characters;

        public int Count => characters.Length;

        public char this[int index] => characters[index];

        /// <summary>True if <paramref name="c"/> (case-insensitive) is a valid name letter for the font.</summary>
        public bool IsValid(char c)
        {
            return characters.IndexOf(char.ToUpperInvariant(c)) >= 0;
        }

        /// <summary>True if the name is non-empty and every character is valid.</summary>
        public bool IsValidName(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;

            foreach (char c in name)
            {
                if (!IsValid(c))
                    return false;
            }

            return true;
        }

        /// <summary>Removes invalid characters, upper-cases the rest, and truncates to <paramref name="maxLength"/>.</summary>
        public string Sanitize(string value, int maxLength = int.MaxValue)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            var buffer = new char[Math.Min(value.Length, maxLength)];
            int count = 0;

            foreach (char c in value)
            {
                if (count == buffer.Length)
                    break;

                char upper = char.ToUpperInvariant(c);

                if (characters.IndexOf(upper) >= 0)
                    buffer[count++] = upper;
            }

            return new string(buffer, 0, count);
        }

        public char GetRandomCharacter()
        {
            return characters.Length == 0
                ? '\0'
                : characters[UnityEngine.Random.Range(0, characters.Length)];
        }

#if UNITY_EDITOR
        // Latin (incl. accented), Latin Extended, Latin Extended Additional, Greek, Cyrillic.
        private static readonly (int start, int end)[] ScanRanges =
        {
            (0x0041, 0x005A),
            (0x00C0, 0x024F),
            (0x0370, 0x03FF),
            (0x0400, 0x04FF),
            (0x1E00, 0x1EFF),
        };

        /// <summary>Rebuilds <see cref="Characters"/> from the assigned fonts, combined by <see cref="Mode"/>. Returns the number of characters found.</summary>
        public int EditorScanFont()
        {
            var counts = new System.Collections.Generic.Dictionary<char, int>();
            int fontCount = 0;

            foreach (var f in fonts)
            {
                if (f == null)
                    continue;

                fontCount++;

                foreach (char c in GetSupportedCharacters(f))
                    counts[c] = counts.TryGetValue(c, out int n) ? n + 1 : 1;
            }

            var builder = new System.Text.StringBuilder();

            foreach (var (start, end) in ScanRanges)
            {
                for (int code = start; code <= end; code++)
                {
                    char c = (char)code;

                    if (!counts.TryGetValue(c, out int supported))
                        continue;

                    if (mode == FontMatchMode.All ? supported == fontCount : supported > 0)
                        builder.Append(c);
                }
            }

            characters = builder.ToString();
            return characters.Length;
        }

        /// <summary>
        /// Uppercase letters the font's own glyph table contains. Reads the source font file directly
        /// so OS / fallback fonts are never consulted.
        /// </summary>
        private static System.Collections.Generic.List<char> GetSupportedCharacters(TMP_FontAsset f)
        {
            var result = new System.Collections.Generic.List<char>();
            var source = f.sourceFontFile;
            bool loaded = source != null
                && UnityEngine.TextCore.LowLevel.FontEngine.LoadFontFace(source)
                    == UnityEngine.TextCore.LowLevel.FontEngineError.Success;

            foreach (var (start, end) in ScanRanges)
            {
                for (int code = start; code <= end; code++)
                {
                    char c = (char)code;

                    // Letters only, uppercase form only: no digits, symbols, or lowercase duplicates.
                    if (!char.IsLetter(c) || !char.IsUpper(c))
                        continue;

                    bool supported = loaded
                        ? UnityEngine.TextCore.LowLevel.FontEngine.TryGetGlyphIndex(c, out _)
                        : f.HasCharacter(c, false, false); // static asset with no source file: baked glyphs only

                    if (supported)
                        result.Add(c);
                }
            }

            return result;
        }
#endif
    }
}
