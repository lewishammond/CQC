using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Roams the arena when there is nothing to fight, so the ship keeps moving instead of sitting still. Has no
    /// target; it is the fallback when no other move scores.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Wander", order = -823)]
    public sealed class Wander : ShipMoveBehaviour<Wander.State>
    {
        /// <summary>Per-ship runtime values.</summary>
        public sealed class State
        {
            public bool HasHome;
            /// <summary>Where the ship first started wandering; waypoints stay near it.</summary>
            public Vector2 Home;
            public Vector2 Waypoint;
            /// <summary>Game time to give up on the waypoint and pick another.</summary>
            public float GiveUpAt;
        }

        [Tooltip("Waypoints are picked within this many metres of where the ship started wandering.")]
        [SerializeField, Min(1f)] private float roamRadius = 25f;

        [Tooltip("Pick a new waypoint after this many seconds even if we haven't reached it.")]
        [SerializeField, Min(0.5f)] private float giveUpSeconds = 6f;

        [Tooltip("Metres from the waypoint that count as there.")]
        [SerializeField, Min(0.1f)] private float arriveRadius = 3f;

        [Tooltip("0 = drift lazily, 1 = as fast as possible.")]
        [SerializeField, Range(0f, 1f)] private float urgency = 0.3f;

        protected override void Enter(in ShipPilotContext ctx, State state)
        {
            if (!state.HasHome)
            {
                state.HasHome = true;
                state.Home = ctx.Self.Position;
            }
            PickWaypoint(in ctx, state);
        }

        protected override void Tick(in ShipPilotContext ctx, State state, ref MoveIntent move)
        {
            bool arrived = Vector2.Distance(ctx.Self.Position, state.Waypoint) <= arriveRadius;
            if (arrived || ctx.Time >= state.GiveUpAt)
                PickWaypoint(in ctx, state);

            move.GoTo(state.Waypoint, urgency, arriveRadius * 0.5f);
        }

        private void PickWaypoint(in ShipPilotContext ctx, State state)
        {
            state.Waypoint = state.Home + ctx.Random.InsideUnitCircle() * roamRadius;
            state.GiveUpAt = ctx.Time + giveUpSeconds;
        }
    }
}
