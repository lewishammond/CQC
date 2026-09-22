using CQC.Game.UI.InputGlyphs;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class PlayerJoinControllerGlyphImage : GlyphImageBase
    {
        [SerializeField] private PlayerJoinUI playerJoinUI;
        [SerializeField] private InputGlyphSet previewControllerType;
        [SerializeField] private ControllerIconCatalog controllerIcons;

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
            if (image == null || catalog == null || controllerIcons == null)
                return;

            bool isPreview = !Application.isPlaying && previewControllerType != InputGlyphSet.None;
            ControllerIconEntry icon = null;
            bool found = isPreview
                ? controllerIcons.TryGetIcon(previewControllerType, out icon)
                : playerJoinUI != null
                  && playerJoinUI.HasValidPlayer
                  && controllerIcons.TryGetIcon(playerJoinUI.Player.InputUser, out icon);

            if (!found || icon.GlyphSet == InputGlyphSet.KeyboardMouse)
            {
                image.enabled = false;
                return;
            }

            ShowRasterIcon(icon.GlyphSet, icon.GlyphPath);
        }
    }
}
