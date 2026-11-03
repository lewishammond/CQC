using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Steers away from nearby walls and out of corners. The top-priority move whenever a wall is close (see the
    /// Wall Distance value), so the ship never grinds along the arena edge.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Avoid Walls", order = -830)]
    public sealed class AvoidWalls : ShipMoveBehaviour<AvoidWalls.State>
    {
        /// <summary>Per-ship runtime values.</summary>
        public sealed class State
        {
            public PhysicsBody OwnBody;
        }

        [Tooltip("How far out to feel for walls, in metres.")]
        [SerializeField, Min(1f)] private float probeLength = 8f;

        [Tooltip("How many feelers, spread evenly around the ship.")]
        [SerializeField, Range(4, 32)] private int probeCount = 12;

        [Tooltip("How much to keep the current direction of travel while pushing off (0..1). Lower = straight away from the wall.")]
        [SerializeField, Range(0f, 1f)] private float keepMomentum = 0.5f;

        protected override void Enter(in ShipPilotContext ctx, State state) =>
            state.OwnBody = WallProbe.FindOwnBody(ctx.Owner);

        protected override void Tick(in ShipPilotContext ctx, State state, ref MoveIntent move)
        {
            Vector2 push = WallProbe.PushAwayFromWalls(ctx.Self.Position, probeLength, probeCount, state.OwnBody);
            if (Steering.IsZero(push))
                return;

            Vector2 travel = Steering.SafeNormalize(ctx.Self.Velocity);
            Vector2 escape = (push.normalized + travel * keepMomentum).normalized;
            float urgency = Mathf.Clamp01(push.magnitude);
            move.Fly(escape * (ctx.Kinematics.TopSpeed * urgency), urgency);
            // Already an escape: navigation must not second-guess it.
            move.Direct = true;
        }
    }
}
