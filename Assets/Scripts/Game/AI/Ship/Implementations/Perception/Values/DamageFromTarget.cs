using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Damage the target has dealt us lately, as a share of our max health, fading over time (see
    /// <see cref="ShipThreatMemory"/>). 0 when it hasn't hurt us or the agent has no threat memory.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Threat/Damage From Target", "Recent damage this target dealt us, as a share of our max health (fades over time).",
         Unit = "x max health", Min = 0f, Max = 1f)]
    public sealed class DamageFromTarget : TargetValue<Object>
    {
        protected override float GetValue(IUtilityBrain brain, Object target)
        {
            ShipThreatMemory memory = brain.Agent.GetCachedComponent<ShipThreatMemory>();
            return memory != null ? memory.RecentDamageFrom(target) : 0f;
        }
    }
}
