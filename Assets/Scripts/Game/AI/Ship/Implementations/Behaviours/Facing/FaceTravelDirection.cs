using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Points the nose where this tick's Move intent wants to go: at the move point, or along the wanted velocity. Thrust
    /// is strongest out of the back, so this is the fastest way to get going, to change direction hard, and the natural
    /// look while wandering. With nowhere to go it keeps the nose along the ship's travel.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Facing/Face Travel Direction", order = -827)]
    public sealed class FaceTravelDirection : ShipFacingBehaviour<NoState>
    {
        [Tooltip("Degrees off the travel direction that count as facing it; the aim translator holds the nose still inside it.")]
        [SerializeField, Range(0f, 20f)] private float tolerance = 3f;

        [Tooltip("With nowhere to go, below this speed (m/s) the nose stays where it is instead of following the drift.")]
        [SerializeField, Min(0f)] private float minDriftSpeed = 2f;

        protected override void Tick(in ShipPilotContext ctx, NoState state, ref FacingIntent facing)
        {
            Vector2 wanted = WantedDirection(in ctx);
            if (Steering.IsZero(wanted) && ctx.Self.Velocity.sqrMagnitude > minDriftSpeed * minDriftSpeed)
                wanted = ctx.Self.Velocity;

            if (!Steering.IsZero(wanted))
                facing.Face(wanted.normalized, tolerance);
        }

        /// <summary>Where the Move intent wants to go, unnormalised; zero when it's unset or already there.</summary>
        private static Vector2 WantedDirection(in ShipPilotContext ctx)
        {
            MoveIntent move = ctx.Intent.Move;
            switch (move.Mode)
            {
                case MoveMode.ToPoint:
                    Vector2 toPoint = move.Point - ctx.Self.Position;
                    return toPoint.sqrMagnitude > move.ArriveRadius * move.ArriveRadius ? toPoint : Vector2.zero;
                case MoveMode.AtVelocity:
                    return move.Velocity;
                default:
                    return Vector2.zero;
            }
        }
    }
}
