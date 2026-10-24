using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Flies to where the Move channel's target will be rather than where it is (lead pursuit), to catch a fast or
    /// fleeing target that Chase Target would trail behind.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Intercept Target", order = -827)]
    public sealed class InterceptTarget : ShipTargetMoveBehaviour<NoState>
    {
        [Tooltip("Never lead further ahead than this many seconds of the target's flight.")]
        [SerializeField, Min(0f)] private float maxLeadSeconds = 1.5f;

        [Tooltip("Metres from the meeting point that count as there.")]
        [SerializeField, Min(0f)] private float arriveRadius = 2f;

        protected override void Tick(in ShipPilotContext ctx, NoState state, in ShipSnapshot target, ref MoveIntent move)
        {
            Vector2 meetingPoint = TargetPrediction.InterceptPoint(ctx.Self.Position, in target,
                ctx.Kinematics.TopSpeed, maxLeadSeconds);
            move.GoTo(meetingPoint, 1f, arriveRadius);
        }
    }
}
