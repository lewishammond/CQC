using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// How far the target's nose is off pointing straight at this ship: 0 degrees = heading right at us, 90 = side-on,
    /// 180 = heading directly away. Uses the pilot's perceived view of the target.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Perception/Heading To Us", "Angle between the target's heading and the direction to us (0 = towards us, 180 = away).",
         Unit = "°", Min = 0f, Max = 180f)]
    public sealed class HeadingToUs : ShipTargetValue
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            Vector2 toUs = pilot.Self.Position - target.Position;
            return toUs.sqrMagnitude < Mathf.Epsilon ? 0f : Vector2.Angle(target.Forward, toUs);
        }
    }
}
