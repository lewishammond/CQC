using Unity.Scripting.LifecycleManagement;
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

        [Tooltip("Extra feel range per m/s of speed, in seconds of travel, so fast ships notice walls in time to brake.")]
        [SerializeField, Min(0f)] private float lookAheadSeconds = 0.6f;

        [Tooltip("How much closing speed on the wall (as a share of top speed) adds to urgency. Higher = brakes harder and earlier.")]
        [SerializeField, Min(0f)] private float closingUrgency = 1f;

        [Tooltip("Speed of the escape as a share of top speed. Low = brake and ease out; high = bolt away (and risk the next rock).")]
        [SerializeField, Range(0.05f, 1f)] private float escapeSpeed = 0.35f;

        [Tooltip("How far an escape direction must be clear, in metres, before we take it.")]
        [SerializeField, Min(0.5f)] private float clearLength = 4f;

        [NoAutoStaticsCleanup] // Immutable turn table.
        private static readonly float[] EscapeTurns = { 25f, 50f, 80f, 115f, 150f };

        protected override void Enter(in ShipPilotContext ctx, State state) =>
            state.OwnBody = WallProbe.FindOwnBody(ctx.Owner);

        protected override void Tick(in ShipPilotContext ctx, State state, ref MoveIntent move)
        {
            Vector2 velocity = ctx.Self.Velocity;
            // Faster ships feel further ahead, so they have room to brake.
            float length = probeLength + velocity.magnitude * lookAheadSeconds;
            Vector2 push = WallProbe.PushAwayFromWalls(ctx.Self.Position, length, probeCount, state.OwnBody);
            if (Steering.IsZero(push))
                return;

            Vector2 away = push.normalized;
            Vector2 travel = Steering.SafeNormalize(velocity);
            // Keep only the part of our momentum that slides along the wall, never the part carrying us into it.
            float into = Vector2.Dot(travel, away);
            Vector2 slide = into < 0f ? travel - into * away : travel;
            Vector2 escape = (away + slide * keepMomentum).normalized;
            // In a rock field "away from this rock" can point at the next one: take the nearest open direction.
            escape = WallProbe.ClearestDirection(ctx.Self.Position, escape, clearLength, EscapeTurns, state.OwnBody);

            // Closing fast on the wall is urgent even while it is still a little way off.
            float closing = Mathf.Max(0f, -Vector2.Dot(velocity, away)) / Mathf.Max(0.1f, ctx.Kinematics.TopSpeed);
            float urgency = Mathf.Clamp01(push.magnitude + closing * closingUrgency);
            // Urgency is how hard to brake and turn; the escape itself stays slow, so it never launches us into more rocks.
            move.Fly(escape * (ctx.Kinematics.TopSpeed * escapeSpeed), urgency);
            // Already an escape: navigation must not second-guess it.
            move.Direct = true;
        }
    }
}
