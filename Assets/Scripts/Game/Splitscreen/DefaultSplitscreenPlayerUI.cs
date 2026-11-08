using CQC.Game.Settings;
using CQC.Game.UI.ArenaBounds;
using CQC.Game.UI.Player.Health;
using CQC.Game.UI.Player.PowerUps;
using CQC.Game.UI.Player.Shield;
using CQC.Game.UI.Player.ShipIndicators;
using CQC.Game.UI.Player.WeaponCharge;
using Game.Player;
using System.Collections.Generic;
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
        private List<RectTransform> m_Scaled;
        private List<Vector3> m_BaseScales;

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

        // HUD scale and opacity (HUD tab). Only point-anchored elements (corner/centre containers) are scaled, each about
        // its own pivot, so corner parts stay in their corners. Stretched containers (SafeArea) are descended into, never
        // scaled, because scaling them about their centre pushes everything off screen.
        private void ApplyHudSettings()
        {
            if (m_Group == null && !TryGetComponent(out m_Group))
                m_Group = gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = AccessibilitySettings.HudOpacity;

            if (m_Scaled == null) {
                m_Scaled = new List<RectTransform>();
                m_BaseScales = new List<Vector3>();
                CollectScalable(transform);
            }
            for (int i = 0; i < m_Scaled.Count; i++) {
                if (m_Scaled[i] != null)
                    m_Scaled[i].localScale = m_BaseScales[i] * AccessibilitySettings.HudScale;
            }
        }

        private void CollectScalable(Transform parent)
        {
            for (int i = 0; i < parent.childCount; i++) {
                var child = parent.GetChild(i);
                if (child is not RectTransform rect)
                    continue;
                if (outOfBoundsWarning != null && child == outOfBoundsWarning.transform)
                    continue;
                if (shipIndicators != null && (child == shipIndicators.transform || shipIndicators.transform.IsChildOf(child)))
                    continue;
                if (rect.anchorMin != rect.anchorMax) {
                    CollectScalable(rect);
                    continue;
                }
                m_Scaled.Add(rect);
                m_BaseScales.Add(rect.localScale);
            }
        }
    }
}
