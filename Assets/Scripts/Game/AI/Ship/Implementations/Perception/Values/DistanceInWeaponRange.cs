using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Distance to the target as a share of our primary weapon's real range (muzzle speed × shot lifetime): below 1 =
    /// shots can reach it, 2 = twice as far as they fly. Reads <see cref="Unarmed"/> with no weapon. Lets one curve work
    /// for every weapon.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Perception/Distance In Weapon Range", "Distance to the target ÷ our primary weapon's range (below 1 = in range).",
         Unit = "× range", Min = 0f, Max = 2f)]
    public sealed class DistanceInWeaponRange : ShipTargetValue
    {
        private const float Unarmed = 10f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            IShipArmament armament = pilot.Armament;
            float range = armament != null ? armament.PrimaryRange : 0f;
            return range > 0f ? Vector2.Distance(pilot.Self.Position, target.Position) / range : Unarmed;
        }
    }
}
