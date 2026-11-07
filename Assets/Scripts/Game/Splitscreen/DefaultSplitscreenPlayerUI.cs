using CQC.Game.Settings;
using CQC.Game.UI.ArenaBounds;
using CQC.Game.UI.Player.Health;
using CQC.Game.UI.Player.PowerUps;
using CQC.Game.UI.Player.Shield;
using CQC.Game.UI.Player.ShipIndicators;
using CQC.Game.UI.Player.WeaponCharge;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Splitscreen
{
    internal sealed class DefaultSplitscreenPlayerUI : SplitscreenPlayerUI
    {
        [SerializeField] private HealthUI healthUI;
        [SerializeField] private WeaponChargeUI weaponChargeUI;
        [SerializeField] private ShieldUI shieldUI;
        [SerializeField] private PowerUpHudUI powerUpHudUI;
        [SerializeField] private OutOfBoundsWarning outOfBoundsWarning;
        [SerializeField] private OffscreenShipIndicators shipIndicators;

        private CanvasGroup m_Group;
        private Vector3[] m_BaseScales;

        protected override void OnPlayerSet(IPlayer player)
        {
            base.OnPlayerSet(player);
            healthUI.AssignToPlayer(player);
            weaponChargeUI.AssignToPlayer(player);
            if (shieldUI != null)
                shieldUI.AssignToPlayer(player);
            if (powerUpHudUI != null)
                powerUpHudUI.AssignToPlayer(player);
            if (outOfBoundsWarning != null)
                outOfBoundsWarning.AssignToPlayer(player);
            if (shipIndicators != null)
                shipIndicators.AssignToPlayer(player);
        }

        private void OnEnable()
        {
            AccessibilitySettings.Changed += ApplyHudSettings;
            ApplyHudSettings();
        }

        private void OnDisable() => AccessibilitySettings.Changed -= ApplyHudSettings;

        // HUD scale and opacity (HUD tab). Each element scales about its own pivot, so corner-anchored parts stay in
        // their corners.
        private void ApplyHudSettings()
        {
            if (m_Group == null && !TryGetComponent(out m_Group))
                m_Group = gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = AccessibilitySettings.HudOpacity;

            if (m_BaseScales == null || m_BaseScales.Length != transform.childCount) {
                m_BaseScales = new Vector3[transform.childCount];
                for (int i = 0; i < m_BaseScales.Length; i++)
                    m_BaseScales[i] = transform.GetChild(i).localScale;
            }
            for (int i = 0; i < m_BaseScales.Length; i++)
                transform.GetChild(i).localScale = m_BaseScales[i] * AccessibilitySettings.HudScale;
        }
    }
}
