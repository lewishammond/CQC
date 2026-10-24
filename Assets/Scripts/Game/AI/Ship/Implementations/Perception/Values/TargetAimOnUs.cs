using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// How far the target's gun is off a real firing solution on us, in degrees: 0 = it would hit us if it fired now,
    /// 180 = we are out of its reach. Uses its actual weapon (muzzle, speed, lifetime), not just its nose.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Threat/Target Aim On Us", "Degrees between the target's gun and a shot that would hit us (0 = dead on, 180 = can't reach us).",
         Unit = "°", Min = 0f, Max = 180f)]
    public sealed class TargetAimOnUs : ShipTargetValue
    {
        private const float OutOfReach = 180f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            IShipArmament theirs = ShipThreatMemory.Find<IShipArmament>(brain.Agent.GetCachedComponent<ShipThreatMemory>(), brain.Target);
            if (theirs == null)
                return OutOfReach;

            ShipSnapshot self = pilot.Self;
            if (!TargetPrediction.FiringSolution(in target, in self, theirs, out Vector2 fireDirection, out _))
                return OutOfReach;

            return Vector2.Angle(theirs.PrimaryFireDirection, fireDirection);
        }
    }
}
