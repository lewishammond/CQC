using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace CQC.Game.UI.InputGlyphs
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class MultiplayerEventSystemControllerGlyphImage : GlyphImageBase
    {
        [SerializeField] private MultiplayerEventSystem eventSystem;
        [SerializeField] private InputGlyphSet previewControllerType;
        [SerializeField] private ControllerIconCatalog controllerIcons;

        private PlayerInput playerInput;

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            RefreshPlayerInputSubscription();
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
            if (image == null || catalog == null)
                return;

            RefreshPlayerInputSubscription();

            bool isPreview = !Application.isPlaying && previewControllerType != InputGlyphSet.None;
            ControllerIconEntry icon = null;
            bool found = isPreview
                ? controllerIcons != null && controllerIcons.TryGetIcon(previewControllerType, out icon)
                : controllerIcons != null && controllerIcons.TryGetIcon(playerInput, out icon);

            if (!found || icon.GlyphSet == InputGlyphSet.KeyboardMouse)
            {
                image.enabled = false;
                return;
            }

            ShowRasterIcon(icon.GlyphSet, icon.GlyphPath);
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
