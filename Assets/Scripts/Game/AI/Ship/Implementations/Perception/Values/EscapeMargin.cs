using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// How much faster we can run than the target is moving right now: our top speed minus its speed. Positive means we
    /// can outrun it, zero is a stalemate, negative means it will catch us (fleeing is hopeless). Uses the pilot's
    /// perceived view of the target.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Perception/Escape Margin", "Our top speed minus the target's speed (negative = it can catch us).",
         Unit = "m/s", Min = -20f, Max = 20f)]
    public sealed class EscapeMargin : ShipTargetValue
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            return pilot.Kinematics.TopSpeed - target.Velocity.magnitude;
        }
    }
}
