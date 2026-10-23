using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// How fast the target is moving in absolute terms, regardless of our own motion. Uses the pilot's perceived view of
    /// the target, so a remembered target reads at its last seen speed.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Perception/Target Speed", "Speed of the target (not relative to us).",
         Unit = "m/s", Min = 0f, Max = 20f)]
    public sealed class TargetSpeed : ShipTargetValue
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            return target.Velocity.magnitude;
        }
    }
}
