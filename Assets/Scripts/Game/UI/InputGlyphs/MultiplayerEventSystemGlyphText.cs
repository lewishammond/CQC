using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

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
        [TextArea]
        [SerializeField] private string template = "Press [Input:UI/Select] to start";
        [SerializeField, SingleGlyphSet] private InputGlyphSet previewControllerType;

        private PlayerInput playerInput;

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            ControlGlyphs.ControlsChanged -= Refresh;
            UnsubscribeFromPlayerInput();
        }

        private void OnValidate() => Refresh();

        public void Refresh()
        {
            if (text == null)
                return;

            RefreshPlayerInputSubscription();

            if (!InputGlyphTextFormatter.TryGetAsset(template, playerInput, catalog,
                    previewControllerType, out var asset))
            {
                return;
            }

            text.spriteAsset = asset;
            text.text = InputGlyphTextFormatter.Replace(
                template, playerInput, catalog, previewControllerType);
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
