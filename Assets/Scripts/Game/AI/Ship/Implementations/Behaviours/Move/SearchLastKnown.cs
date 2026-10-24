using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Flies to where the Move channel's target was last seen, then sweeps the area to find it again (see the
    /// Seconds Since Seen value). While the target is only remembered, its perceived snapshot stays frozen at the
    /// last sighting, so that is where we search.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Search Last Known", order = -825)]
    public sealed class SearchLastKnown : ShipTargetMoveBehaviour<SearchLastKnown.State>
    {
        /// <summary>Per-ship runtime values.</summary>
        public sealed class State
        {
            /// <summary>-1 = still flying to the last-known spot; 0+ = which sweep point we're heading for.</summary>
            public int SweepIndex;
            /// <summary>Which way round the sweep goes, +1 or -1.</summary>
            public float SweepDirection;
            /// <summary>Starting angle of the sweep, so ships don't all search the same way.</summary>
            public float SweepStartDegrees;
        }

        [Tooltip("How far around the last-known spot to sweep, in metres.")]
        [SerializeField, Min(0f)] private float sweepRadius = 10f;

        [Tooltip("How many points the sweep circle has.")]
        [SerializeField, Range(3, 12)] private int sweepPoints = 6;

        [Tooltip("Metres from a point that count as there.")]
        [SerializeField, Min(0.1f)] private float arriveRadius = 2f;

        [Tooltip("0 = drift around lazily, 1 = search as fast as possible.")]
        [SerializeField, Range(0f, 1f)] private float urgency = 0.6f;

        protected override void Enter(in ShipPilotContext ctx, State state)
        {
            state.SweepIndex = -1;
            state.SweepDirection = ctx.Random.Sign();
            state.SweepStartDegrees = ctx.Random.Range(0f, 360f);
        }

        protected override void Tick(in ShipPilotContext ctx, State state, in ShipSnapshot target, ref MoveIntent move)
        {
            Vector2 lastKnown = target.Position;
            Vector2 goal = state.SweepIndex < 0 ? lastKnown : SweepPoint(state, lastKnown);

            if (Vector2.Distance(ctx.Self.Position, goal) <= arriveRadius)
            {
                state.SweepIndex = (state.SweepIndex + 1) % sweepPoints;
                goal = SweepPoint(state, lastKnown);
            }

            move.GoTo(goal, urgency, arriveRadius * 0.5f);
        }

        private Vector2 SweepPoint(State state, Vector2 centre)
        {
            float degrees = state.SweepStartDegrees + state.SweepDirection * state.SweepIndex * (360f / sweepPoints);
            return centre + Steering.FromHeading(degrees) * sweepRadius;
        }
    }
}
