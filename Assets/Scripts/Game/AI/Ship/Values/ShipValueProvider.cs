using System;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// A graph Value about the AI ship itself (speed, facing, how long it has chased), read through the pilot so it sees
    /// what the pilot sees. Scores 0 when the agent has no running <see cref="AIShipPilot"/>. Mark subclasses
    /// <c>[Serializable]</c> and <see cref="UtilityValueProviderAttribute"/> like any Value.
    /// </summary>
    [Serializable]
    public abstract class ShipValueProvider : IUtilityValueProvider
    {
        public float GetValue(IUtilityBrain brain)
        {
            AIShipPilot pilot = brain.Agent.GetCachedComponent<AIShipPilot>();
            return pilot != null && pilot.Pilot != null ? GetValue(brain, pilot.Pilot) : 0f;
        }

        /// <summary>The raw value, in its own units (metres, degrees…).</summary>
        protected abstract float GetValue(IUtilityBrain brain, IShipPilotView pilot);
    }

    /// <summary>
    /// A graph Value about one target (distance to it, angle off the nose), using the pilot's perceived view of it. Under
    /// a For Each it is read once per target. Scores 0 with no pilot, no target, or a target that can't be tracked.
    /// </summary>
    [Serializable]
    public abstract class ShipTargetValue : IUtilityValueProvider, IReadsTarget
    {
        public float GetValue(IUtilityBrain brain)
        {
            AIShipPilot pilot = brain.Agent.GetCachedComponent<AIShipPilot>();
            if (pilot == null || pilot.Pilot == null || !pilot.Pilot.TryPerceive(brain.Target, out ShipSnapshot target))
                return 0f;
            return GetValue(brain, pilot.Pilot, in target);
        }

        /// <summary>The raw value for <paramref name="target"/>, in its own units.</summary>
        protected abstract float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target);
    }
}
