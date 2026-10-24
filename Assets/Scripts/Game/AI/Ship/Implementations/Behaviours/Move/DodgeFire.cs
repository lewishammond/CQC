using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Jinks sideways across the Move channel's target's aim line in short bursts while it is pointing at us (see
    /// the Heading To Us value), to spoil its shots.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Dodge Fire", order = -828)]
    public sealed class DodgeFire : ShipTargetMoveBehaviour<DodgeFire.State>
    {
        /// <summary>Per-ship runtime values.</summary>
        public sealed class State
        {
            /// <summary>+1 = jinking to the left of its aim line, -1 = to the right.</summary>
            public float Side;
            /// <summary>Game time the current burst ends and the next one picks a side.</summary>
            public float BurstEndsAt;
        }

        [Tooltip("Shortest burst before possibly changing side, in seconds.")]
        [SerializeField, Min(0.05f)] private float minBurstSeconds = 0.35f;

        [Tooltip("Longest burst before changing side, in seconds.")]
        [SerializeField, Min(0.05f)] private float maxBurstSeconds = 0.8f;

        [Tooltip("Chance a new burst switches side (0..1). Lower = harder to predict but drifts further.")]
        [SerializeField, Range(0f, 1f)] private float switchChance = 0.7f;

        [Tooltip("How much of the jink keeps closing distance rather than going purely sideways (0..1).")]
        [SerializeField, Range(0f, 1f)] private float keepClosing = 0.2f;

        protected override void Enter(in ShipPilotContext ctx, State state)
        {
            state.Side = ctx.Random.Sign();
            state.BurstEndsAt = ctx.Time + ctx.Random.Range(minBurstSeconds, maxBurstSeconds);
        }

        protected override void Tick(in ShipPilotContext ctx, State state, in ShipSnapshot target, ref MoveIntent move)
        {
            if (ctx.Time >= state.BurstEndsAt)
            {
                if (ctx.Random.Chance(switchChance))
                    state.Side = -state.Side;
                state.BurstEndsAt = ctx.Time + ctx.Random.Range(minBurstSeconds, maxBurstSeconds);
            }

            Vector2 toTarget = Steering.Direction(ctx.Self.Position, target.Position, ctx.Self.Forward);

            // Across its line of fire, i.e. at right angles to the line between us.
            Vector2 across = Steering.LeftOf(toTarget) * state.Side;
            Vector2 jink = (across + toTarget * keepClosing).normalized;
            move.Fly(jink * ctx.Kinematics.TopSpeed, 1f);
        }
    }
}
