using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// The target's health as a fraction: 1 = full, 0 = dead. Drives Ram Target, so until it is implemented it reads 1
    /// (full health) and Ram Target never wins.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Perception/Target Health", "The target's health as a fraction (1 = full, 0 = dead).",
         Unit = "%", Min = 0f, Max = 1f)]
    public sealed class TargetHealth : ShipTargetValue
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            return 1f;
        }
    }
}
