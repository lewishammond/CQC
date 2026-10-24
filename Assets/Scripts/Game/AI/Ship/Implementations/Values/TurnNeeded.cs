using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Runtime;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// How sharply the ship has to change direction: degrees between where it is travelling and where the Move behaviour
    /// wants to go. 0 when it has nowhere to go or is barely moving (any direction is fine from a standstill).
    /// </summary>
    [Serializable, UtilityValueProvider("Ship/Move/Turn Needed", "Degrees between our travel and where the movement wants to go.",
         Unit = "°", Min = 0f, Max = 180f)]
    public sealed class TurnNeeded : ShipValueProvider
    {
        [Tooltip("Below this speed (m/s) there is no travel direction to turn from, so this reads 0.")]
        public float MinSpeed = 3f;

        protected override float GetValue(IUtilityBrain brain, IShipPilotView pilot)
        {
            ShipSnapshot self = pilot.Self;
            if (self.Velocity.sqrMagnitude < MinSpeed * MinSpeed)
                return 0f;

            MoveIntent move = pilot.Intent.Move;
            Vector2 wanted = move.Mode switch
            {
                MoveMode.ToPoint => move.Point - self.Position,
                MoveMode.AtVelocity => move.Velocity,
                _ => Vector2.zero
            };

            return Steering.IsZero(wanted) ? 0f : Vector2.Angle(self.Velocity, wanted);
        }
    }
}
