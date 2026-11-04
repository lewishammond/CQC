using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>How near the nearest-feeling unseen enemy feels from its bearing: 1 = near, 0 = far or no bearing.</summary>
    [Serializable, UtilityValueProvider("Ship/Perception/Bearing Strength",
         "How near the nearest-feeling unseen enemy feels (1 = near, 0 = far or none). Coarse, like an off-screen arrow's size.",
         Unit = "%", Min = 0f, Max = 1f)]
    public sealed class BearingStrength : IUtilityValueProvider
    {
        public float GetValue(IUtilityBrain brain)
        {
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            return perception != null && perception.TryGetStrongestBearing(false, out ShipBearing bearing) ? bearing.Strength : 0f;
        }
    }
}
