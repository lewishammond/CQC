using System;
using CQC.Game.Ship;
using Game.Player;
using UnityEngine;

namespace CQC.Game.UI.Player.WeaponCharge
{
    /// <summary>Shows the player's primary weapon charge on a <see cref="FillImage"/> bar.</summary>
    public class WeaponChargeUI : MonoBehaviour
    {
        [SerializeField] private FillImage fill;

        private ShipShooting m_Shooting;
        private float m_ShownCharge01 = -1f;

        // Charge has no change event, so poll it; the fill is only touched when the value moves.
        private void LateUpdate()
        {
            if (m_Shooting == null)
                return;

            UpdateToCharge01(m_Shooting.PrimaryCharge01);
        }

        public void AssignToPlayer(IPlayer player)
        {
            if (player == null)
                throw new InvalidOperationException("Failed to assign player");

            if (!player.SpawnedShip.TryGetComponent(out m_Shooting))
                throw new InvalidOperationException("Failed to assign player weapons");

            UpdateToCharge01(m_Shooting.PrimaryCharge01);
        }

        private void UpdateToCharge01(float charge)
        {
            if (fill == null || Mathf.Approximately(charge, m_ShownCharge01))
                return;

            m_ShownCharge01 = charge;
            fill.FillAmount = charge;
        }
    }
}
