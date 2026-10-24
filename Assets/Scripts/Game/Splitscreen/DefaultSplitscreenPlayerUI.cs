using CQC.Game.UI.Player.Health;
using CQC.Game.UI.Player.WeaponCharge;
using Game.Player;
using UnityEngine;

namespace CQC.Game.Splitscreen
{
    internal sealed class DefaultSplitscreenPlayerUI : SplitscreenPlayerUI
    {
        [SerializeField] private HealthUI healthUI;
        [SerializeField] private WeaponChargeUI weaponChargeUI;

        protected override void OnPlayerSet(IPlayer player)
        {
            base.OnPlayerSet(player);
            healthUI.AssignToPlayer(player);
            weaponChargeUI.AssignToPlayer(player);
        }
    }
}
