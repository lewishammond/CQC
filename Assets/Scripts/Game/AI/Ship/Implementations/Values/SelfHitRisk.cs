using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Risk (0..1) that a shot fired now comes back on us: flying into our own bullet while braking or reversing, or the
    /// splash of a shot bursting too close. Uses the pilot's last Move intent as where we are about to fly. Pair it with
    /// Own Health under a Max so the risk only matters as health drops.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Weapons/Self Hit Risk", "Risk that firing now hurts us (0 = safe, 1 = we'd hit ourselves).",
         Unit = "risk", Min = 0f, Max = 1f)]
    public sealed class SelfHitRisk : ShipValueProvider
    {
        [Tooltip("Our hit radius, metres.")]
        public float OwnRadius = 0.75f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            ShipSnapshot self = pilot.Self;
            MoveIntent move = pilot.Intent.Move;
            Vector2 planned = ShotAssessment.PlannedVelocity(in self, in move, pilot.Kinematics);
            return ShotAssessment.SelfHitRisk(in self, planned, pilot.Kinematics, pilot.Armament, OwnRadius, true,
                OwnBody(brain));
        }

        private static Unity.U2D.Physics.PhysicsBody OwnBody(IUtilityBrain brain)
        {
            ShipThreatMemory memory = brain.Agent.GetCachedComponent<ShipThreatMemory>();
            return memory != null ? memory.OwnBody : default;
        }
    }
}
