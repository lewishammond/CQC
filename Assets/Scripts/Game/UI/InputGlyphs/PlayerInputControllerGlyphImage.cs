using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.InputGlyphs
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class PlayerInputControllerGlyphImage : GlyphImageBase
    {
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private InputGlyphSet previewControllerType;
        [SerializeField] private ControllerIconCatalog controllerIcons;

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            if (playerInput != null)
                playerInput.onControlsChanged += OnControlsChanged;
            Refresh();
        }

        private void OnDisable()
        {
            ControlGlyphs.ControlsChanged -= Refresh;
            if (playerInput != null)
                playerInput.onControlsChanged -= OnControlsChanged;
        }

        private void OnValidate() => Refresh();

        public void Refresh()
        {
            if (image == null || catalog == null)
                return;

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

        private void OnControlsChanged(PlayerInput _) => Refresh();

    }
}
