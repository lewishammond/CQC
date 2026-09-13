using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Localization;

namespace CQC.Game.UI.InputGlyphs
{
    [DisallowMultipleComponent]
    public sealed class LocalizedInputGlyphText : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private InputGlyphCatalog glyphCatalog;
        [SerializeField] private LocalizedString localizedString;
        [SerializeField] private InputToken[] inputTokens;

        private string resolvedLocalizedText;

        private void Reset()
        {
            text = GetComponent<TMP_Text>();
            playerInput = GetComponentInParent<PlayerInput>();
        }

        private void OnEnable()
        {
            if (localizedString != null)
            {
                localizedString.StringChanged += OnLocalizedStringChanged;
                localizedString.RefreshString();
            }

            if (playerInput != null)
            {
                playerInput.onControlsChanged += OnControlsChanged;
            }

            InputSystem.onActionChange += OnActionChange;
        }

        private void OnDisable()
        {
            if (localizedString != null)
            {
                localizedString.StringChanged -= OnLocalizedStringChanged;
            }

            if (playerInput != null)
            {
                playerInput.onControlsChanged -= OnControlsChanged;
            }
            InputSystem.onActionChange -= OnActionChange;
        }

        public void Refresh()
        {
            if (text == null || string.IsNullOrEmpty(resolvedLocalizedText))
            {
                return;
            }

            string result = resolvedLocalizedText;
            foreach (InputToken inputToken in inputTokens)
            {
                if (!PlayerInputGlyphResolver.TryGetSpriteTag(playerInput, glyphCatalog, inputToken.Action, out string spriteTag))
                {
                    spriteTag = inputToken.FallbackText;
                }

                result = result.Replace(inputToken.Token, spriteTag, StringComparison.Ordinal);
            }

            text.text = result;
        }

        /// <summary>
        /// Returns true when the active platform requires this glyph family, regardless of this
        /// player's current input device.
        /// </summary>
        public bool MustShow(InputGlyphSet glyphSet)
        {
            return glyphCatalog != null && glyphCatalog.MustShow(glyphSet);
        }

        private void OnLocalizedStringChanged(string value)
        {
            resolvedLocalizedText = value;
            Refresh();
        }

        private void OnControlsChanged(PlayerInput changedPlayerInput)
        {
            if (changedPlayerInput == playerInput)
            {
                Refresh();
            }
        }

        private void OnActionChange(object changedObject, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged &&
                changedObject is InputAction changedAction &&
                playerInput != null &&
                changedAction.actionMap?.asset == playerInput.actions)
            {
                Refresh();
            }
        }
    }

    [Serializable]
    public sealed class InputToken
    {
        [field: SerializeField] public string Token { get; private set; }
        [field: SerializeField] public InputActionReference Action { get; private set; }
        [field: SerializeField] public string FallbackText { get; private set; } = "?";
    }
}
