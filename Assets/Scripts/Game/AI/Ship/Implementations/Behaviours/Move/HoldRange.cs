using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Keeps the Move channel's target at a preferred distance: backs off when it is too close and closes in when
    /// it is too far, so we fight at the range our guns like best.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Hold Range", order = -829)]
    public sealed class HoldRange : ShipTargetMoveBehaviour<NoState>
    {
        [Tooltip("The distance to keep from the target, in metres.")]
        [SerializeField, Min(0f)] private float preferredRange = 12f;

        [Tooltip("Metres either side of the preferred range that are close enough.")]
        [SerializeField, Min(0f)] private float tolerance = 2f;

        protected override void Tick(in ShipPilotContext ctx, NoState state, in ShipSnapshot target, ref MoveIntent move)
        {
            Vector2 awayFromTarget = Steering.Direction(target.Position, ctx.Self.Position, -ctx.Self.Forward);

            // The spot at the preferred range, on the line from the target through us.
            Vector2 spot = target.Position + awayFromTarget * preferredRange;

            // Hurry more the further off the range we are.
            float distance = Vector2.Distance(ctx.Self.Position, target.Position);
            float rangeError = Mathf.Abs(distance - preferredRange);
            float urgency = Mathf.Clamp01(rangeError / Mathf.Max(1f, preferredRange * 0.5f));

            move.GoTo(spot, urgency, tolerance);
        }
    }
}
