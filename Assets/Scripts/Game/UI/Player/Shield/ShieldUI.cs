using System;
using CQC.Game.Ship;
using CQC.Game.UI.Player.Hud;
using DG.Tweening;
using Game.Player;
using UnityEngine;

namespace CQC.Game.UI.Player.Shield
{
    /// <summary>
    /// Shows the player's shield charge as the top row of the HUD pip rail: Blue while online, Ocean while a broken shield
    /// recharges in the background. Soaked hits pop pips with sparks; when the shield comes back online a white flash sweeps
    /// the row and it settles.
    /// </summary>
    public class ShieldUI : MonoBehaviour, IPipRowPulse
    {
        // Row position in the rail, for the entrance stagger: shield, hull, charge.
        private const int k_RowIndex = 0;

        [SerializeField] private PlayerHudJuice juice;

        private PipRow m_Row;
        private ShipHealth m_Health;

        // Charge has no change event, so poll it; the row only animates when the lit count moves.
        private void LateUpdate()
        {
            if (m_Health == null)
                return;

            m_Row.Show(m_Health.Shield.Charge01, PipRowBoost.Apply(LitColour(), m_Boosted, m_BoostTint, juice));
        }

        public HudRow Row => HudRow.Shield;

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
            m_Row.PulseAll(juice.powerUpPulseStagger, tint, LitColour());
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
                throw new InvalidOperationException("Failed to assign player shield");

            m_Row ??= new PipRow((RectTransform)transform, juice, juice.shield, this);
            m_Health.ShieldRestored += OnShieldRestored;
            m_Health.HealthChanged += OnHealthChanged;
            PlayEntrance();
        }

        private void Unsubscribe()
        {
            if (m_Health == null)
                return;
            m_Health.ShieldRestored -= OnShieldRestored;
            m_Health.HealthChanged -= OnHealthChanged;
        }

        private void OnShieldRestored()
        {
            m_Row.Show(1f, juice.shield.lit, juicy: false);
            m_Row.FlashAll(juice.restoredStagger, juice.shield.lit);
            m_Row.Settle(juice.restoredSettle);
        }

        private void OnHealthChanged(HealthChanged change)
        {
            // Respawn resets health from empty to full in one step, and the shield with it.
            if (change.PrevHealth <= 0f && change.CurrentHealth > 0f)
                PlayEntrance();
        }

        private void PlayEntrance()
        {
            m_Row.Show(m_Health.Shield.Charge01, LitColour(), juicy: false);
            m_Row.PlayEntrance(k_RowIndex * juice.entranceRowStagger);
        }

        private Color LitColour() => m_Health.Shield.IsOnline ? juice.shield.lit : juice.shieldRebootingColor;
    }
}
