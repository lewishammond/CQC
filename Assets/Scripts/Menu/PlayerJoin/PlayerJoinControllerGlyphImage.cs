using CQC.Game.UI.InputGlyphs;
using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class PlayerJoinControllerGlyphImage : GlyphImageBase
    {
        [SerializeField] private PlayerJoinUI playerJoinUI;
        [SerializeField, SingleGlyphSet] private InputGlyphSet previewControllerType;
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

            if (!found)
            {
                image.enabled = false;
                return;
            }

            // The DualSense silhouette is authored as a vector Sprite. Rendering it directly
            // avoids the TMP atlas crop path that can select an unrelated/blank atlas region.
            if (icon.GlyphSet == InputGlyphSet.PlayStation)
                Show(icon.GlyphSet, icon.GlyphPath);
            else
                ShowRasterIcon(icon.GlyphSet, icon.GlyphPath);
        }
    }
}
