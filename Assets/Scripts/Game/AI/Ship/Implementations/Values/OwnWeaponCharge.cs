using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Our primary weapon's charge as a fraction: 1 = full, 0 = empty. Reads 0 when the ship has no guns.</summary>
    [Serializable, UtilityValueProvider("Ship/Weapons/Weapon Charge", "Our primary weapon's charge (1 = full, 0 = empty).",
         Unit = "%", Min = 0f, Max = 1f)]
    public sealed class OwnWeaponCharge : ShipValueProvider
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot) =>
            pilot.Armament != null ? pilot.Armament.PrimaryCharge01 : 0f;
    }
}
