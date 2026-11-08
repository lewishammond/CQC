using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Damage we've taken lately from anyone, as a share of our max health, fading over time (see
    /// <see cref="ShipThreatMemory"/>). 0 when nobody has hurt us or the agent has no threat memory.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Threat/Recent Damage Taken", "Recent damage from all attackers, as a share of our max health (fades over time).",
         Unit = "x max health", Min = 0f, Max = 1f)]
    public sealed class RecentDamageTaken : ShipValueProvider
    {
        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            ShipThreatMemory memory = brain.Agent.GetCachedComponent<ShipThreatMemory>();
            return memory != null ? memory.RecentDamageTotal() : 0f;
        }
    }
}
