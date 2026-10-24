using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// How much damage is on its way: shots in flight (not ours) set to pass within our radius, plus their splash, in the
    /// next few seconds, as a share of our current health. 0 = nothing incoming, 1 or more = enough to kill us.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Threat/Incoming Fire", "Damage from shots on course to hit us soon, as a share of our current health (1 = lethal).",
         Unit = "x health", Min = 0f, Max = 1f)]
    public sealed class IncomingFire : ShipValueProvider
    {
        [Tooltip("Our hit radius, metres.")]
        public float OwnRadius = 0.75f;

        [Tooltip("How far ahead to look, seconds.")]
        public float Horizon = 0.75f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            ShipHealth health = brain.Agent.GetCachedComponent<ShipHealth>();
            float current = health != null ? Mathf.Max(1f, health.Current) : 100f;
            ShipSnapshot self = pilot.Self;
            return ShotAssessment.IncomingDamage(in self, brain.Agent.Owner, OwnRadius, Horizon) / current;
        }
    }
}
