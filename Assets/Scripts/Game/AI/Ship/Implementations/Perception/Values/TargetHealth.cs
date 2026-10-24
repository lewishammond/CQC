using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// The target's health as a fraction: 1 = full, 0 = dead. Reads 1 for a target with no <see cref="ShipHealth"/>
    /// (e.g. a test object), so Ram Target never picks on it.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Perception/Target Health", "The target's health as a fraction (1 = full, 0 = dead).",
         Unit = "%", Min = 0f, Max = 1f)]
    public sealed class TargetHealth : ShipTargetValue
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            ShipHealth health = ShipThreatMemory.Find<ShipHealth>(brain.Agent.GetCachedComponent<ShipThreatMemory>(), brain.Target);
            return health != null ? health.Normalized : 1f;
        }
    }
}
