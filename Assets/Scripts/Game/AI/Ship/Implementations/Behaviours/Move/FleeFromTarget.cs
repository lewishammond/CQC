using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Runs from the Move channel's target to put as much distance between us and it as possible, keeping the escape
    /// path clear of walls and out of its gun arc.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Flee From Target", order = -831)]
    public sealed class FleeFromTarget : ShipTargetMoveBehaviour<FleeFromTarget.State>
    {
        /// <summary>Per-ship runtime values.</summary>
        public sealed class State
        {
            public PhysicsBody OwnBody;
        }

        [Tooltip("Metres of clear space wanted ahead of the escape direction.")]
        [SerializeField, Min(1f)] private float lookAhead = 10f;

        [Tooltip("Angles off straight-away to try when a wall is in the way, in order, in degrees. Each is tried both ways.")]
        [SerializeField] private float[] escapeAngles = { 30f, 60f, 90f, 135f };

        [Tooltip("How much to bend the escape sideways out of the target's line of fire rather than straight down it (0..1).")]
        [SerializeField, Range(0f, 1f)] private float dodgeOutOfGunLine = 0.3f;

        protected override void Enter(in ShipPilotContext ctx, State state) =>
            state.OwnBody = WallProbe.FindOwnBody(ctx.Owner);

        protected override void Tick(in ShipPilotContext ctx, State state, in ShipSnapshot target, ref MoveIntent move)
        {
            Vector2 away = Steering.Direction(target.Position, ctx.Self.Position, ctx.Self.Forward);

            // Running straight down its nose keeps us in its sights; bend the escape off to our side of the gun line.
            Vector2 sideways = Steering.LeftOf(away) * TargetPrediction.SideSign(in target, ctx.Self.Position);
            away = (away + sideways * dodgeOutOfGunLine).normalized;

            Vector2 escape = WallProbe.ClearestDirection(ctx.Self.Position, away, lookAhead, escapeAngles, state.OwnBody);
            move.Fly(escape * ctx.Kinematics.TopSpeed, 1f);
        }
    }
}
