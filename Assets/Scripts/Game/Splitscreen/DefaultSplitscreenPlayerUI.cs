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
    }
}
