using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Our own health as a fraction: 1 = full, 0 = dead. Reads 1 when the agent has no <see cref="ShipHealth"/>.</summary>
    [Serializable, UtilityValueProvider("Ship/Self/Own Health", "Our health as a fraction (1 = full, 0 = dead).",
         Unit = "%", Min = 0f, Max = 1f)]
    public sealed class OwnHealth : IUtilityValueProvider
    {
        public float GetValue(IUtilityBrain brain)
        {
            ShipHealth health = brain.Agent.GetCachedComponent<ShipHealth>();
            return health != null ? health.Normalized : 1f;
        }
    }
}
