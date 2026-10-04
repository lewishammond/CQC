using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.InputGlyphs
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class PlayerInputGlyphText : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private InputGlyphCatalog catalog;
        [TextArea]
        [SerializeField] private string template = "Press [Input:UI/Select] to start";
        [SerializeField, SingleGlyphSet] private InputGlyphSet previewControllerType;

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            Refresh();
        }

        private void OnDisable() => ControlGlyphs.ControlsChanged -= Refresh;
        private void OnValidate() => Refresh();

        public void Refresh()
        {
            if (text == null)
                return;

            if (!InputGlyphTextFormatter.TryGetAsset(template, playerInput, catalog,
                    previewControllerType, out var asset))
            {
                return;
            }

            text.spriteAsset = asset;
            text.text = InputGlyphTextFormatter.Replace(
                template, playerInput, catalog, previewControllerType);
        }
    }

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
            if (!match.Success || !TryResolve(match.Groups["action"].Value,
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
            if (catalog == null || !TryResolveAll(action, playerInput, actions, catalog,
                    preview, out var set, Paths))
            {
                return false;
            }

            return TryBuildList(catalog, set, Paths, out tag);
        }

        /// <summary>
        /// Builds the sprite tags for every path of the glyph set, joined as "A", "A or B" or "A, B or C".
        /// Paths without a glyph are skipped; returns false when none have one.
        /// </summary>
        public static bool TryBuildList(InputGlyphCatalog catalog, InputGlyphSet set,
            List<string> paths, out string result)
        {
            result = null;
            Tags.Clear();
            foreach (var entry in paths)
            {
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
                    Tags.Add(group.ToString());
            }

            if (Tags.Count == 0)
                return false;

            result = JoinList(Tags);
            return true;
        }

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
                    sb.Append(", ");
                sb.Append(items[i]);
            }

            return sb.Append(" or ").Append(items[items.Count - 1]).ToString();
        }

        private static bool TryResolveAll(string name, PlayerInput input,
            InputActionAsset actions, InputGlyphCatalog catalog, InputGlyphSet preview, out InputGlyphSet set,
            List<string> paths)
        {
            if (preview == InputGlyphSet.None)
            {
                return PlayerInputGlyphResolver.TryResolveAll(input, catalog, name,
                    out set, paths);
            }

            set = preview;
            paths.Clear();
            var action = actions?.FindAction(name);
            if (action == null)
                return false;

            PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, preview, paths);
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
