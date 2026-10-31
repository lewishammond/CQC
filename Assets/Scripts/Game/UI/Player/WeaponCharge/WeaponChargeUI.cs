using System;
using CQC.Game.Ship;
using CQC.Game.UI.Player.Hud;
using DG.Tweening;
using Game.Player;
using UnityEngine;

namespace CQC.Game.UI.Player.WeaponCharge
{
    /// <summary>
    /// Shows the player's primary weapon charge as the slim bottom row of the HUD pip rail. Firing drains it quietly; when
    /// it fills back up a white flash sweeps the row to say the weapon is ready.
    /// </summary>
    public class WeaponChargeUI : MonoBehaviour, IPipRowPulse
    {
        // Row position in the rail, for the entrance stagger: shield, hull, charge.
        private const int k_RowIndex = 2;
        private const float k_Full = 0.999f;

        [SerializeField] private PlayerHudJuice juice;

        private PipRow m_Row;
        private ShipShooting m_Shooting;
        private ShipHealth m_Health;
        private bool m_WasFull;

        // Charge has no change event, so poll it; the row only animates when it fills.
        private void LateUpdate()
        {
            if (m_Shooting == null)
                return;

            float charge = m_Shooting.PrimaryCharge01;
            m_Row.Show(charge, PipRowBoost.Apply(juice.charge.lit, m_Boosted, m_BoostTint, juice));

            bool full = charge >= k_Full;
            if (full && !m_WasFull)
                m_Row.FlashAll(juice.readyStagger, juice.charge.lit);
            m_WasFull = full;
        }

        public HudRow Row => HudRow.Charge;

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
            m_Row.PulseAll(juice.powerUpPulseStagger, tint, juice.charge.lit);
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
            if (!player.SpawnedShip.TryGetComponent(out m_Shooting))
                throw new InvalidOperationException("Failed to assign player weapons");

            m_Row ??= new PipRow((RectTransform)transform, juice, juice.charge, this);
            if (player.SpawnedShip.TryGetComponent(out m_Health))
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
            // Respawn resets health from empty to full in one step: tick the row back in with the others.
            if (change.PrevHealth <= 0f && change.CurrentHealth > 0f)
                PlayEntrance();
        }

        private void PlayEntrance()
        {
            float charge = m_Shooting.PrimaryCharge01;
            m_WasFull = charge >= k_Full;
            m_Row.Show(charge, juice.charge.lit, juicy: false);
            m_Row.PlayEntrance(k_RowIndex * juice.entranceRowStagger);
        }
    }
}
