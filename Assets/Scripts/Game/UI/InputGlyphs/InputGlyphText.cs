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
        [SerializeField] private InputGlyphSet previewControllerType;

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
            if (string.IsNullOrEmpty(value) || catalog == null)
                return value;

            return Token.Replace(value, match =>
                TryGetTag(match.Groups["action"].Value, playerInput, catalog,
                    preview, out var tag) ? tag : match.Value);
        }

        public static bool TryGetAsset(string value, PlayerInput playerInput,
            InputGlyphCatalog catalog, InputGlyphSet preview,
            out TMP_SpriteAsset asset)
        {
            asset = null;
            if (string.IsNullOrEmpty(value) || catalog == null)
                return false;

            var match = Token.Match(value);
            if (!match.Success || !TryResolve(match.Groups["action"].Value,
                    playerInput, catalog, preview, out var request))
            {
                return false;
            }

            return catalog.TryGetTextGlyph(request.Set, request.Path, out _, out asset);
        }

        private static bool TryGetTag(string action, PlayerInput playerInput,
            InputGlyphCatalog catalog, InputGlyphSet preview, out string tag)
        {
            tag = null;
            if (catalog == null || !TryResolve(action, playerInput, catalog,
                    preview, out var request))
            {
                return false;
            }

            if (!catalog.TryGetSpriteTag(request.Set, request.Path, out tag)
                && (request.Set == InputGlyphSet.GenericGamepad
                    || !catalog.TryGetSpriteTag(InputGlyphSet.GenericGamepad,
                        request.Path, out tag)))
            {
                return false;
            }

            tag = ControlGlyphs.FormatTag(request.Set, tag);
            return true;
        }

        private static bool TryResolve(string name, PlayerInput input,
            InputGlyphCatalog catalog, InputGlyphSet preview, out GlyphRequest request)
        {
            if (preview == InputGlyphSet.None)
            {
                return PlayerInputGlyphResolver.TryResolve(input, catalog, name,
                    out request);
            }

            request = default;
            var action = input?.actions?.FindAction(name);
            if (action == null)
                return false;

            var path = PlayerInputGlyphResolver.GetControlPathForGlyphSet(action, preview);
            request = new GlyphRequest(preview, path);
            return !string.IsNullOrEmpty(path);
        }

    }
}
