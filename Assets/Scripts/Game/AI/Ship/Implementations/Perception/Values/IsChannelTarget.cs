using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// 1 when the target being scored is the one a pilot channel is already working on, else 0. Use it as a small bonus
    /// so a brain sticks with its target, or so Shoot fires at what Facing is aiming at.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Threat/Is Channel Target", "1 when this target is the chosen channel's current target, else 0.",
         Unit = "yes", Min = 0f, Max = 1f)]
    public sealed class IsChannelTarget : TargetValue<Object>
    {
        [Tooltip("The pilot channel whose target to compare with.")]
        public ShipChannel Channel = ShipChannel.Facing;

        protected override float GetValue(IUtilityBrain brain, Object target)
        {
            AIShipPilot pilot = brain.Agent.GetCachedComponent<AIShipPilot>();
            IPerceivedTarget current = pilot != null && pilot.Pilot != null ? pilot.Pilot.GetTarget(Channel) : null;
            return current != null && current.Source != null && current.Source == target ? 1f : 0f;
        }
    }
}
