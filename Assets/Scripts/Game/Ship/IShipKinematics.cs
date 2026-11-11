using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// What a ship's handling can do, read-only. Lets steering code plan with the ship's real limits (how fast, how quickly
    /// it turns) rather than guessing. Values come from the ship's movement profile and change when the profile does.
    /// </summary>
    public interface IShipKinematics
    {
        /// <summary>Cruise top speed, units per second.</summary>
        float TopSpeed { get; }

        /// <summary>Seconds from rest to top speed.</summary>
        float AccelerationTime { get; }

        /// <summary>Seconds from top speed to rest with no input.</summary>
        float StopTime { get; }

        /// <summary>Fastest spin the ship allows, degrees per second.</summary>
        float MaxTurnRate { get; }

        /// <summary>Roughly how long the nose takes to settle on a new aim, seconds.</summary>
        float TurnSettleTime { get; }

        /// <summary>Speed multiplier when thrusting sideways to the nose (0..1).</summary>
        float StrafeEfficiency { get; }

        /// <summary>Speed multiplier when thrusting backwards (0..1).</summary>
        float ReverseEfficiency { get; }

        bool FlightAssistOn { get; }

        /// <summary>True when the ship can dash right now (has the energy for one).</summary>
        bool CanAffordDash { get; }

        /// <summary>Sideways speed a dash adds, units per second.</summary>
        float DashSpeed { get; }

        /// <summary>
        /// Speed multiplier for thrusting along <paramref name="direction"/> while the nose points along
        /// <paramref name="nose"/> (both unit vectors): 1 forward, <see cref="StrafeEfficiency"/> side-on,
        /// <see cref="ReverseEfficiency"/> backwards. The same rule the flight model uses.
        /// </summary>
        float ThrustEfficiency(Vector2 nose, Vector2 direction) =>
            ShipFlightModel.FacingEfficiency(Vector2.Dot(nose, direction), StrafeEfficiency, ReverseEfficiency);
    }
}
