using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>How hard the Move behaviour wants to get where it's going: 0 = drifting lazily, 1 = flat out. 0 with no move.</summary>
    [Serializable, UtilityValueProvider("Ship/Move/Move Urgency", "How hard the current movement wants to go (0 = lazy, 1 = flat out).",
         Min = 0f, Max = 1f)]
    public sealed class MoveUrgency : ShipValueProvider
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            MoveIntent move = pilot.Intent.Move;
            return move.IsSet ? move.Urgency : 0f;
        }
    }
}
