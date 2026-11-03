using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Flies the move intent like a tidy pilot: cruises toward the point, starts braking just early enough to stop at the
    /// arrive radius, and steers out unwanted sideways slide. Writes the move stick only; pair it with
    /// <see cref="AimTranslator"/> for the aim stick and trigger.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Translators/Arrive", order = -830)]
    public sealed class ArriveTranslator : ShipIntentTranslator<NoState>
    {
        [Tooltip("Cruise speed at urgency 0, as a fraction of top speed. Urgency 1 always cruises at top speed.")]
        [SerializeField, Range(0f, 1f)] private float lazySpeed = 0.4f;

        [Tooltip("How much of the ship's braking power to plan with. Below 1 starts braking earlier, leaving room for error.")]
        [SerializeField, Range(0.1f, 1f)] private float brakingMargin = 0.8f;

        [Tooltip("How hard to push against velocity that isn't the wanted velocity (sideways slide, overshoot). 0 = ignore it.")]
        [SerializeField, Range(0f, 3f)] private float slideCorrection = 1f;

        [Tooltip("Metres past the arrive radius that still count as arrived, so the ship settles instead of twitching.")]
        [SerializeField, Min(0f)] private float arrivedSlack = 0.25f;

        protected override void Translate(in ShipPilotContext ctx, NoState state, ref ShipControls controls)
        {
            ShipIntent intent = ctx.Intent;
            controls.Move = MoveStick(in ctx, in intent.Move);
        }

        private Vector2 MoveStick(in ShipPilotContext ctx, in MoveIntent move)
        {
            switch (move.Mode)
            {
                case MoveMode.AtVelocity:
                    return StickForVelocity(in ctx, Limit(move.Velocity, move.SpeedLimit));

                case MoveMode.ToPoint:
                    if (TryGetArrivalVelocity(in ctx, in move, out Vector2 wanted))
                        return StickForVelocity(in ctx, wanted);

                    // Arrived. With flight assist a released stick brakes on its own; without it, actively stop.
                    return ctx.Kinematics.FlightAssistOn ? Vector2.zero : StickForVelocity(in ctx, Vector2.zero);

                default:
                    return Vector2.zero;
            }
        }

        /// <summary>The velocity to fly toward the point with, or false once inside the arrive radius.</summary>
        private bool TryGetArrivalVelocity(in ShipPilotContext ctx, in MoveIntent move, out Vector2 wanted)
        {
            wanted = Vector2.zero;
            Vector2 toPoint = move.Point - ctx.Self.Position;
            float distance = toPoint.magnitude;
            float distanceLeft = distance - move.ArriveRadius;
            if (distanceLeft <= arrivedSlack)
                return false;
            // A waypoint on a longer path: brake for the end of the path, not for this point.
            if (move.BrakeDistance > distanceLeft)
                distanceLeft = move.BrakeDistance;

            IShipKinematics kinematics = ctx.Kinematics;
            float cruiseSpeed = kinematics.TopSpeed * Mathf.Lerp(lazySpeed, 1f, move.Urgency);

            // Released, the ship stops from top speed in Stop Time, so it brakes at about TopSpeed / StopTime.
            // From speed v it needs v² / (2 · braking) metres to stop, so the fastest speed that still stops in
            // distanceLeft is sqrt(2 · braking · distanceLeft).
            float braking = kinematics.TopSpeed / Mathf.Max(0.05f, kinematics.StopTime) * brakingMargin;
            float stoppableSpeed = Mathf.Sqrt(2f * braking * distanceLeft);

            float speed = Mathf.Min(cruiseSpeed, stoppableSpeed);
            if (move.SpeedLimit > 0f)
                speed = Mathf.Min(speed, move.SpeedLimit);
            wanted = toPoint / distance * speed;
            return true;
        }

        private static Vector2 Limit(Vector2 velocity, float speedLimit)
            => speedLimit > 0f ? Vector2.ClampMagnitude(velocity, speedLimit) : velocity;

        /// <summary>
        /// With flight assist the stick asks for a velocity: the ship settles at stick × top speed, less when thrusting
        /// sideways or backwards to the nose. So aim the stick at the wanted velocity, plus a push against any error.
        /// </summary>
        private Vector2 StickForVelocity(in ShipPilotContext ctx, Vector2 wanted)
        {
            IShipKinematics kinematics = ctx.Kinematics;
            if (kinematics.TopSpeed <= 0f)
                return Vector2.zero;

            Vector2 error = wanted - ctx.Self.Velocity;
            Vector2 push = wanted + error * slideCorrection;
            if (Steering.IsZero(push))
                return Vector2.zero;

            // Thrusting sideways or backwards to the nose is weaker, so push harder to get the same velocity.
            float efficiency = Mathf.Max(0.1f, kinematics.ThrustEfficiency(ctx.Self.Forward, push.normalized));
            return Vector2.ClampMagnitude(push / (kinematics.TopSpeed * efficiency), 1f);
        }
    }
}
