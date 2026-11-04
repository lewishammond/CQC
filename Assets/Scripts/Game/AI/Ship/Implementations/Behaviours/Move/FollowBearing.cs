using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Heads the way the nearest-feeling enemy's bearing points (the AI's off-screen arrow, see
    /// <see cref="ShipPerception.Bearings"/>), so a ship that sees nobody works its way towards the fight instead of
    /// wandering. Has no target: a bearing is only a rough direction. The goal is a point a little way along the bearing,
    /// re-picked when the bearing has swung far enough or a while has passed, so the slowly drifting error reads as a pilot
    /// correcting course. Navigation flies around rocks on the way.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Follow Bearing", order = -824)]
    public sealed class FollowBearing : ShipMoveBehaviour<FollowBearing.State>
    {
        /// <summary>Per-ship runtime values.</summary>
        public sealed class State
        {
            public ShipPerception Perception;
            /// <summary>The ship we're heading for, kept while its bearing stays about as strong as the rest.</summary>
            public Object Source;
            public Vector2 Direction;
            public Vector2 Goal;
            public bool HasGoal;
            /// <summary>Game time to re-pick the goal even if the bearing hasn't swung.</summary>
            public float RepickAt;
        }

        [Tooltip("Metres along the bearing to aim for. Further = straighter flight, nearer = follows the bearing more closely.")]
        [SerializeField, Min(1f)] private float leadDistance = 30f;

        [Tooltip("Re-pick the goal when the bearing has swung by more than this many degrees.")]
        [SerializeField, Range(0f, 90f)] private float repickDegrees = 12f;

        [Tooltip("Re-pick the goal after this many seconds anyway.")]
        [SerializeField, Min(0.1f)] private float repickSeconds = 2f;

        [Tooltip("Switch to another ship only when its bearing feels at least this much nearer (0..1) than the current one's.")]
        [SerializeField, Range(0f, 1f)] private float switchMargin = 0.25f;

        [Tooltip("How hard to fly when the ship feels far (0 = drift lazily, 1 = as fast as possible).")]
        [SerializeField, Range(0f, 1f)] private float farUrgency = 0.5f;

        [Tooltip("How hard to fly when the ship feels near.")]
        [SerializeField, Range(0f, 1f)] private float nearUrgency = 0.75f;

        protected override void Enter(in ShipPilotContext ctx, State state)
        {
            if (state.Perception == null && ctx.Owner != null)
                state.Perception = ctx.Owner.GetComponentInParent<ShipPerception>();
            state.Source = null;
            state.HasGoal = false;
        }

        protected override void Tick(in ShipPilotContext ctx, State state, ref MoveIntent move)
        {
            if (TryPickBearing(state, out ShipBearing bearing))
            {
                bool swung = !state.HasGoal || Vector2.Angle(state.Direction, bearing.Direction) > repickDegrees;
                if (swung || ctx.Time >= state.RepickAt)
                {
                    state.Direction = bearing.Direction;
                    state.Goal = ctx.Self.Position + bearing.Direction * leadDistance;
                    state.HasGoal = true;
                    state.RepickAt = ctx.Time + repickSeconds;
                }

                move.GoTo(state.Goal, Mathf.Lerp(farUrgency, nearUrgency, bearing.Strength));
                return;
            }

            // Bearing gone (an enemy came into sight, or none left): keep going until the brain picks something else.
            if (state.HasGoal)
                move.GoTo(state.Goal, farUrgency);
        }

        /// <summary>The current ship's bearing, unless another feels clearly nearer.</summary>
        private bool TryPickBearing(State state, out ShipBearing bearing)
        {
            bearing = default;
            ShipPerception perception = state.Perception;
            if (perception == null || !perception.TryGetStrongestBearing(false, out ShipBearing strongest))
                return false;

            var bearings = perception.Bearings;
            for (int i = 0; i < bearings.Count; i++)
            {
                if (bearings[i].Source == state.Source && !bearings[i].IsTeammate
                    && strongest.Strength - bearings[i].Strength < switchMargin)
                {
                    bearing = bearings[i];
                    return true;
                }
            }

            bearing = strongest;
            state.Source = strongest.Source;
            return true;
        }
    }
}
