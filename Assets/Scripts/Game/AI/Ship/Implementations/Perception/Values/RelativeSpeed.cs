using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// How fast the target is moving relative to this ship, whatever the direction: 0 when they travel together, large
    /// when they pass or collide at speed. Uses the pilot's perceived view of the target.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Perception/Relative Speed", "Speed of the target relative to this ship.",
         Unit = "m/s", Min = 0f, Max = 30f)]
    public sealed class RelativeSpeed : ShipTargetValue
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            return (target.Velocity - pilot.Self.Velocity).magnitude;
        }
    }
}
