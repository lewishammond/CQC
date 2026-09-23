using System.Text.RegularExpressions;
using CQC.Game.UI.InputGlyphs;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.PlayerJoin
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class PlayerJoinInputGlyphText : MonoBehaviour
    {
        private static readonly Regex Token = new(@"\[Input:(?<action>[^\]]+)\]",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        [SerializeField] private TMP_Text text;
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private InputGlyphCatalog catalog;
        [TextArea]
        [SerializeField] private string template = "Press [Input:UI/Select] to start";
        [SerializeField] private InputGlyphSet previewControllerType;

        private PlayerJoinUI playerJoinUI;

        private void Awake() => playerJoinUI = GetComponentInParent<PlayerJoinUI>();
        private void OnEnable()
        {
            if (playerJoinUI == null)
                playerJoinUI = GetComponentInParent<PlayerJoinUI>();

            ControlGlyphs.ControlsChanged += Refresh;
            if (playerJoinUI != null)
                playerJoinUI.PlayerChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            ControlGlyphs.ControlsChanged -= Refresh;
            if (playerJoinUI != null)
                playerJoinUI.PlayerChanged -= Refresh;
        }
        private void OnValidate() => Refresh();

        public void Refresh()
        {
            if (text == null || actions == null || catalog == null)
                return;

            text.text = Token.Replace(template, match =>
            {
                string actionName = match.Groups["action"].Value;
                if (!TryResolve(actionName, out GlyphRequest request)
                    || !catalog.TryGetSpriteTag(request.Set, request.Path, out string tag))
                    return match.Value;
                return ControlGlyphs.FormatTag(request.Set, tag);
            });

            if (Token.IsMatch(template)
                && TryResolve(Token.Match(template).Groups["action"].Value, out GlyphRequest request)
                && catalog.TryGetTextGlyph(request.Set, request.Path, out _, out TMP_SpriteAsset asset))
                text.spriteAsset = asset;
        }

        private bool TryResolve(string actionName, out GlyphRequest request)
        {
            request = default;
            if (!Application.isPlaying && previewControllerType != InputGlyphSet.None)
            {
                InputAction action = actions.FindAction(actionName);
                if (action == null)
                {
                    request = default;
                    return false;
                }

                string path = PlayerInputGlyphResolver.GetControlPathForGlyphSet(
                    action, previewControllerType);
                request = new GlyphRequest(previewControllerType, path);
                return !string.IsNullOrEmpty(path);
            }

            return playerJoinUI != null && playerJoinUI.HasValidPlayer
                && PlayerInputGlyphResolver.TryResolve(playerJoinUI.Player.InputUser,
                    actions, catalog, actionName, out request);
        }
    }
}
