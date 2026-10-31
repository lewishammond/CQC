using System;
using CQC.Game.Ship;
using CQC.Game.UI.Player.Hud;
using DG.Tweening;
using Game.Player;
using UnityEngine;

namespace CQC.Game.UI.Player.Health
{
    /// <summary>
    /// Shows the player's hull as the middle row of the HUD pip rail. Lost pips pop with sparks, regenerated pips flash in,
    /// and below the critical threshold the pips step between Red and Wine, faster as the hull runs out.
    /// </summary>
    public class HealthUI : MonoBehaviour, IPipRowPulse
    {
        // Row position in the rail, for the entrance stagger: shield, hull, charge.
        private const int k_RowIndex = 1;

        [SerializeField] private PlayerHudJuice juice;

        private PipRow m_Row;
        private ShipHealth m_Health;

        private void LateUpdate()
        {
            if (m_Health == null)
                return;

            m_Row.Show(m_Health.Normalized, PipRowBoost.Apply(LitColour(m_Health.Normalized), m_Boosted, m_BoostTint, juice));
        }

        public HudRow Row => HudRow.Hull;

        private bool m_Boosted;
        private Color m_BoostTint;

        public void SetBoost(bool on, Color tint)
        {
            m_Boosted = on;
            m_BoostTint = tint;
        }

        public void Pulse(Color tint)
        {
            if (m_Row == null)
                return;
            m_Row.PulseAll(juice.powerUpPulseStagger, tint, LitColour(m_Health.Normalized));
            m_Row.Settle(juice.powerUpPulseSettle);
        }

        private void OnDestroy()
        {
            DOTween.Kill(this);
            Unsubscribe();
        }

        public void AssignToPlayer(IPlayer player)
        {
            if (player == null)
                throw new InvalidOperationException("Failed to assign player");

            Unsubscribe();
            if (!player.SpawnedShip.TryGetComponent(out m_Health))
                throw new InvalidOperationException("Failed to assign player health");

            m_Row ??= new PipRow((RectTransform)transform, juice, juice.hull, this);
            m_Health.HealthChanged += OnHealthChanged;
            PlayEntrance();
        }

        private void Unsubscribe()
        {
            if (m_Health != null)
                m_Health.HealthChanged -= OnHealthChanged;
        }

        private void OnHealthChanged(HealthChanged change)
        {
            // Respawn resets health from empty to full in one step: tick the row back in rather than flashing every pip.
            if (change.PrevHealth <= 0f && change.CurrentHealth > 0f)
                PlayEntrance();
        }

        private void PlayEntrance()
        {
            m_Row.Show(m_Health.Normalized, LitColour(m_Health.Normalized), juicy: false);
            m_Row.PlayEntrance(k_RowIndex * juice.entranceRowStagger);
        }

        private Color LitColour(float health)
        {
            if (health > juice.criticalThreshold || health <= 0f)
                return juice.hull.lit;

            float criticality = Mathf.InverseLerp(juice.criticalThreshold, 0f, health);
            float rate = Mathf.Lerp(juice.criticalMinRate, juice.criticalMaxRate, criticality);
            bool pulseOn = Mathf.FloorToInt(Time.unscaledTime * rate * 2f) % 2 == 1;
            return pulseOn ? juice.criticalPulseColor : juice.hull.lit;
        }
    }
}
