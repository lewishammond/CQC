using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.UI.InputGlyphs
{
    /// <summary>
    /// <see cref="PlayerInputGlyphText"/> that finds its <see cref="PlayerInput"/> through a
    /// <see cref="MultiplayerEventSystem"/>'s player root instead of a direct reference.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MultiplayerEventSystemGlyphText : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private MultiplayerEventSystem eventSystem;
        [SerializeField] private InputGlyphCatalog catalog;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString templateText = new();
        [SerializeField, SingleGlyphSet] private InputGlyphSet previewControllerType;

        private PlayerInput playerInput;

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
            UnsubscribeFromPlayerInput();
        }

        private void OnValidate() => Refresh();

        public void Refresh()
        {
            if (text == null)
                return;

            RefreshPlayerInputSubscription();

            if (!InputGlyphTextFormatter.TryGetAsset(templateText.Resolve(), playerInput, catalog,
                    previewControllerType, out var asset))
            {
                return;
            }

            text.spriteAsset = asset;
            text.text = InputGlyphTextFormatter.Replace(
                templateText.Resolve(), playerInput, catalog, previewControllerType);
        }

        private void RefreshPlayerInputSubscription()
        {
            PlayerInput resolved = eventSystem?.playerRoot == null
                ? null
                : eventSystem.playerRoot.GetComponentInParent<PlayerInput>()
                  ?? eventSystem.playerRoot.GetComponent<PlayerInput>()
                  ?? eventSystem.playerRoot.GetComponentInChildren<PlayerInput>(true);

            if (resolved == playerInput)
                return;

            UnsubscribeFromPlayerInput();
            playerInput = resolved;
            if (playerInput != null)
                playerInput.onControlsChanged += OnControlsChanged;
        }

        private void UnsubscribeFromPlayerInput()
        {
            if (playerInput != null)
                playerInput.onControlsChanged -= OnControlsChanged;
            playerInput = null;
        }

        private void OnControlsChanged(PlayerInput _) => Refresh();
    }
}
