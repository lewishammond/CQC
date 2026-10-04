using CQC.Game.Menu.GameModeSelect;
using Game.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>
    /// Colours a player's join panel with <see cref="IPlayer.PlayerColor"/>: the animated backing, plus any graphics
    /// listed (ring, frame, player number). Follows the panel's player as it joins, changes or is re-coloured.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Join UI Player Theme")]
    public sealed class JoinUIPlayerTheme : MonoBehaviour
    {
        [SerializeField, Tooltip("Animated backing re-coloured with the player's colour. Optional.")]
        private MenuBackgroundTint backgroundTint;
        [SerializeField, Tooltip("Set to the player's colour, keeping each graphic's own alpha.")]
        private Graphic[] tinted = new Graphic[0];

        private PlayerJoinUI m_PlayerJoinUI;
        private IPlayer m_Player;

        private void OnEnable()
        {
            m_PlayerJoinUI = GetComponentInParent<PlayerJoinUI>();
            if (m_PlayerJoinUI != null)
                m_PlayerJoinUI.PlayerChanged += OnPlayerChanged;
            OnPlayerChanged();
        }

        private void OnDisable()
        {
            if (m_PlayerJoinUI != null)
                m_PlayerJoinUI.PlayerChanged -= OnPlayerChanged;
            if (m_Player != null)
                m_Player.PlayerInfoUpdated -= Apply;
            m_Player = null;
        }

        private void OnPlayerChanged()
        {
            if (m_Player != null)
                m_Player.PlayerInfoUpdated -= Apply;
            m_Player = m_PlayerJoinUI != null ? m_PlayerJoinUI.Player : null;
            if (m_Player != null)
                m_Player.PlayerInfoUpdated += Apply;
            Apply();
        }

        private void Apply()
        {
            // Before a player is assigned, show the first slot's colour rather than nothing.
            var color = m_Player != null ? m_Player.PlayerColor : PlayerColors.ForId(1);
            if (backgroundTint != null) {
                backgroundTint.SetTheme(color, false);
                backgroundTint.SetVariation(m_Player != null ? m_Player.PlayerIndex : 0);
            }
            foreach (var graphic in tinted) {
                if (graphic == null)
                    continue;
                var c = color;
                c.a = graphic.color.a;
                graphic.color = c;
                if (graphic is ShapesCircle ring)
                    ring.Pulse = new Color(color.r, color.g, color.b, ring.Pulse.a);
            }
        }

    }
}
