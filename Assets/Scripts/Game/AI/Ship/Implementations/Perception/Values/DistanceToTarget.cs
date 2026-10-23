using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Distance in metres from this ship to the target being scored, using the pilot's perceived view of the target
    /// (so a remembered or filtered target reads where the AI believes it is).
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Perception/Distance From Us", "Distance from us to the target.",
         Unit = "m", Min = 0f, Max = 40f)]
    public sealed class DistanceToTarget : ShipTargetValue
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            return Vector2.Distance(pilot.Self.Position, target.Position);
        }
    }
}
