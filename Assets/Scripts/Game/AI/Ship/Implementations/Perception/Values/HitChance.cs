using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Chance (0..1) that a primary shot fired along our barrel right now lands on the target, as the pilot perceives it:
    /// how close it would pass, how far the target could dodge in the flight time, and whether a wall is in the way.
    /// 0 when it is out of reach.
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Weapons/Hit Chance", "Chance a shot fired now hits the target (0..1).",
         Unit = "chance", Min = 0f, Max = 1f)]
    public sealed class HitChance : ShipTargetValue
    {
        [Tooltip("The target's hit radius, metres.")]
        public float TargetRadius = 0.75f;

        [Tooltip("How hard targets can change course, m/s². Higher = long shots count as less likely.")]
        public float DodgeAcceleration = 10f;

        [Tooltip("Raycast for walls between us and where the shot meets the target.")]
        public bool CheckLineOfFire = true;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot, in ShipSnapshot target)
        {
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            PhysicsBody targetBody = perception != null && perception.TryGet(brain.Target, out ShipContact contact) ? contact.Body : default;
            ShipSnapshot self = pilot.Self;
            return ShotAssessment.HitChance(in self, in target, pilot.Armament, TargetRadius, DodgeAcceleration, CheckLineOfFire,
                OwnBody(brain), targetBody);
        }

        private static Unity.U2D.Physics.PhysicsBody OwnBody(IUtilityBrain brain)
        {
            ShipThreatMemory memory = brain.Agent.GetCachedComponent<ShipThreatMemory>();
            return memory != null ? memory.OwnBody : default;
        }
    }
}
