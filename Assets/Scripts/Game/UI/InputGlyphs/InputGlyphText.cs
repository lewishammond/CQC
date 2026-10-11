using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.UI.InputGlyphs
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class PlayerInputGlyphText : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private InputGlyphCatalog catalog;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString templateText = new();
        [SerializeField, SingleGlyphSet] private InputGlyphSet previewControllerType;

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            LocaleEvents.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            ControlGlyphs.ControlsChanged -= Refresh;
            LocaleEvents.Changed -= Refresh;
        }
        private void OnValidate() => Refresh();

        public void Refresh()
        {
            if (text == null)
                return;

            if (!InputGlyphTextFormatter.TryGetAsset(templateText.Resolve(), playerInput, catalog,
                    previewControllerType, out var asset))
            {
                return;
            }

            text.spriteAsset = asset;
            text.text = InputGlyphTextFormatter.Replace(
                templateText.Resolve(), playerInput, catalog, previewControllerType);
        }
    }

    [NoAutoStaticsCleanup] // Token is immutable; Paths/Tags/Ranked are scratch lists cleared before each use.
    public static class InputGlyphTextFormatter
    {
        private static readonly Regex Token = new(
            @"\[Input:(?<action>[^\]]+)\]",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public static string Replace(string value, PlayerInput playerInput,
            InputGlyphCatalog catalog, InputGlyphSet preview = InputGlyphSet.None)
        {
            return Replace(value, playerInput, playerInput?.actions, catalog, preview);
        }

        /// <summary>Replaces the tokens using <paramref name="actions"/>' bindings for a known glyph set (no player).</summary>
        public static string Replace(string value, InputActionAsset actions,
            InputGlyphCatalog catalog, InputGlyphSet set)
        {
            return Replace(value, null, actions, catalog, set);
        }

        public static bool TryGetAsset(string value, PlayerInput playerInput,
            InputGlyphCatalog catalog, InputGlyphSet preview,
            out TMP_SpriteAsset asset)
        {
            return TryGetAsset(value, playerInput, playerInput?.actions, catalog, preview, out asset);
        }

        public static bool TryGetAsset(string value, InputActionAsset actions,
            InputGlyphCatalog catalog, InputGlyphSet set, out TMP_SpriteAsset asset)
        {
            return TryGetAsset(value, null, actions, catalog, set, out asset);
        }

        private static string Replace(string value, PlayerInput playerInput,
            InputActionAsset actions, InputGlyphCatalog catalog, InputGlyphSet preview)
        {
            if (string.IsNullOrEmpty(value) || catalog == null)
                return value;

            return Token.Replace(value, match =>
                TryGetTag(match.Groups["action"].Value, playerInput, actions, catalog,
                    preview, out var tag) ? tag : match.Value);
        }

        private static bool TryGetAsset(string value, PlayerInput playerInput,
            InputActionAsset actions, InputGlyphCatalog catalog, InputGlyphSet preview,
            out TMP_SpriteAsset asset)
        {
            asset = null;
            if (string.IsNullOrEmpty(value) || catalog == null)
                return false;

            var match = Token.Match(value);
            var action = match.Groups["action"].Value;
            SplitParts(ref action);
            if (!match.Success || !TryResolve(action,
                    playerInput, actions, catalog, preview, out var request))
            {
                return false;
            }

            return catalog.TryGetTextGlyph(request.Set, request.Path, out _, out asset);
        }

        private static readonly List<string> Paths = new();
        private static readonly List<string> Tags = new();

        private static bool TryGetTag(string action, PlayerInput playerInput,
            InputActionAsset actions, InputGlyphCatalog catalog, InputGlyphSet preview, out string tag)
        {
            tag = null;
            var parts = SplitParts(ref action);
            if (catalog == null || !TryResolveAll(action, playerInput, actions, catalog,
                    preview, out var set, Paths, parts))
            {
                return false;
            }

            return TryBuildList(catalog, set, Paths, out tag);
        }

        /// <summary>
        /// Splits an optional composite-part filter off a token's action, e.g. "UI/Navigate:up,down" shows only the
        /// up and down parts of UI/Navigate. Returns null when there is no filter.
        /// </summary>
        private static string[] SplitParts(ref string action)
        {
            var colon = action.IndexOf(':');
            if (colon < 0)
                return null;

            var parts = action.Substring(colon + 1).Split(',');
            for (var i = 0; i < parts.Length; i++)
                parts[i] = parts[i].Trim();
            action = action.Substring(0, colon);
            return parts.Length > 0 ? parts : null;
        }

        /// <summary>
        /// Builds the sprite tags for the primary path of the glyph set (see <see cref="PlayerInputGlyphResolver.PrimaryRank"/>): sticks win over
        /// the d-pad and letter keys win over arrow keys. Falls back to the next path when one has no glyph.
        /// </summary>
        public static bool TryBuildList(InputGlyphCatalog catalog, InputGlyphSet set,
            List<string> paths, out string result)
        {
            result = null;
            Tags.Clear();
            Ranked.Clear();
            Ranked.AddRange(paths);
            PlayerInputGlyphResolver.SortByPrimary(Ranked);
            foreach (var entry in Ranked)
            {
                // Opposite directions of one control (d-pad up|down) use its combined glyph when the set has one.
                if (TryGetCombinedTag(catalog, set, entry, out var combined))
                {
                    Tags.Add(ControlGlyphs.FormatTag(set, combined));
                    break;
                }

                // A composite's parts (e.g. W|S) are shown side by side as one item.
                var group = new StringBuilder();
                var start = 0;
                while (start <= entry.Length)
                {
                    var end = entry.IndexOf(PlayerInputGlyphResolver.GroupSeparator, start);
                    if (end < 0)
                        end = entry.Length;

                    var path = entry.Substring(start, end - start);
                    start = end + 1;
                    if (!catalog.TryGetSpriteTag(set, path, out var tag)
                        && (set == InputGlyphSet.GenericGamepad
                            || !catalog.TryGetSpriteTag(InputGlyphSet.GenericGamepad,
                                path, out tag)))
                    {
                        continue;
                    }

                    group.Append(ControlGlyphs.FormatTag(set, tag));
                }

                if (group.Length > 0)
                {
                    Tags.Add(group.ToString());
                    break;
                }
            }

            if (Tags.Count == 0)
                return false;

            result = JoinList(Tags);
            return true;
        }

        /// <summary>
        /// Looks up the single glyph showing both directions of a pair such as "&lt;Gamepad&gt;/dpad/up|&lt;Gamepad&gt;/dpad/down":
        /// gamepad pairs use the catalog's axis alias (&lt;Gamepad&gt;/dpad/y), arrow keys use glyph:keyboard_arrows_vertical.
        /// </summary>
        private static bool TryGetCombinedTag(InputGlyphCatalog catalog, InputGlyphSet set, string entry, out string tag)
        {
            tag = null;
            var split = entry.IndexOf(PlayerInputGlyphResolver.GroupSeparator);
            if (split < 0 || entry.IndexOf(PlayerInputGlyphResolver.GroupSeparator, split + 1) >= 0)
                return false;

            var first = entry.Substring(0, split);
            var second = entry.Substring(split + 1);
            if (first.StartsWith("<Keyboard>", System.StringComparison.OrdinalIgnoreCase))
            {
                var a = LastSegment(first);
                var b = LastSegment(second);
                if (!a.EndsWith("Arrow", System.StringComparison.OrdinalIgnoreCase)
                    || !b.EndsWith("Arrow", System.StringComparison.OrdinalIgnoreCase))
                    return false;

                var keys = Axis(a.Substring(0, a.Length - 5), b.Substring(0, b.Length - 5));
                return keys != null && catalog.TryGetSpriteTag(set, "glyph:keyboard_arrows_" + (keys == "y" ? "vertical" : "horizontal"), out tag);
            }

            var control = Parent(first);
            var axis = Axis(LastSegment(first), LastSegment(second));
            return control != null && axis != null
                && string.Equals(control, Parent(second), System.StringComparison.OrdinalIgnoreCase)
                && catalog.TryGetSpriteTag(set, control + "/" + axis, out tag);
        }

        private static string Axis(string a, string b)
        {
            bool Is(string x, string y) => string.Equals(a, x, System.StringComparison.OrdinalIgnoreCase)
                                           && string.Equals(b, y, System.StringComparison.OrdinalIgnoreCase)
                                           || string.Equals(a, y, System.StringComparison.OrdinalIgnoreCase)
                                           && string.Equals(b, x, System.StringComparison.OrdinalIgnoreCase);
            if (Is("up", "down"))
                return "y";
            if (Is("left", "right"))
                return "x";
            return null;
        }

        private static string LastSegment(string path)
        {
            var slash = path.LastIndexOf('/');
            return slash < 0 ? path : path.Substring(slash + 1);
        }

        private static string Parent(string path)
        {
            var slash = path.LastIndexOf('/');
            return slash < 0 ? null : path.Substring(0, slash);
        }

        private static readonly List<string> Ranked = new();

        /// <summary>"A", "A or B", "A, B or C".</summary>
        public static string JoinList(IReadOnlyList<string> items)
        {
            if (items.Count == 0)
                return string.Empty;
            if (items.Count == 1)
                return items[0];

            var sb = new StringBuilder();
            for (var i = 0; i < items.Count - 1; i++)
            {
                if (i > 0)
                    sb.Append(TextTables.Ui("Common.ListSeparator"));
                sb.Append(items[i]);
            }

            return sb.Append(TextTables.Ui("Common.ListOr")).Append(items[items.Count - 1]).ToString();
        }

        private static bool TryResolveAll(string name, PlayerInput input,
            InputActionAsset actions, InputGlyphCatalog catalog, InputGlyphSet preview, out InputGlyphSet set,
            List<string> paths, IReadOnlyList<string> parts)
        {
            if (preview == InputGlyphSet.None)
            {
                return PlayerInputGlyphResolver.TryResolveAll(input, catalog, name,
                    out set, paths, parts);
            }

            set = preview;
            paths.Clear();
            var action = actions?.FindAction(name);
            if (action == null)
                return false;

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, preview, paths, null, parts);
            return paths.Count > 0;
        }

        private static bool TryResolve(string name, PlayerInput input,
            InputActionAsset actions, InputGlyphCatalog catalog, InputGlyphSet preview, out GlyphRequest request)
        {
            if (preview == InputGlyphSet.None)
            {
                return PlayerInputGlyphResolver.TryResolve(input, catalog, name,
                    out request);
            }

            request = default;
            var action = actions?.FindAction(name);
            if (action == null)
                return false;

            var path = PlayerInputGlyphResolver.GetControlPathForGlyphSet(action, preview);
            request = new GlyphRequest(preview, path);
            return !string.IsNullOrEmpty(path);
        }

    }
}
