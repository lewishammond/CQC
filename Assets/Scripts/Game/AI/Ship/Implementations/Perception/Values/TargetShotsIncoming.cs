using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Damage from the target's own shots in flight that are on course to hit us soon, as a share of our current health.
    /// Ranks who is shooting at us right now.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Threat/Target Shots Incoming", "Damage from this target's shots on course to hit us soon, as a share of our current health.",
         Unit = "x health", Min = 0f, Max = 1f)]
    public sealed class TargetShotsIncoming : ShipTargetValue
    {
        [Tooltip("Our hit radius, metres.")]
        public float OwnRadius = 0.75f;

        [Tooltip("How far ahead to look, seconds.")]
        public float Horizon = 0.75f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            ShipHealth health = brain.Agent.GetCachedComponent<ShipHealth>();
            float current = health != null ? Mathf.Max(1f, health.Current) : 100f;
            ShipSnapshot self = pilot.Self;
            return ShotAssessment.IncomingDamage(in self, brain.Agent.Owner, OwnRadius, Horizon, brain.Target) / current;
        }
    }
}
