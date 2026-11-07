using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Waits on a ring just outside a crowded hill, on our side of it (the nearest point on the ring), while
    /// the Facing and Shoot brains pick off ships going in or out. Pick it with the Current Hill target
    /// and gate it with Stage Outside Hill. Re-checks that rule itself: when it no longer holds (or the gate failed to
    /// compile in), it flies into the hill instead, so a broken gate can never strand bots outside.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/KOTH/Stage At Hill", order = -815)]
    public sealed class StageAtHill : ShipTargetMoveBehaviour<StageAtHill.State>
    {
        /// <summary>Per-ship runtime values.</summary>
        public sealed class State
        {
            public ShipMovement Self;
            public bool LookedUp;
        }

        [Tooltip("Metres outside the hill's edge to wait.")]
        [SerializeField, Min(0f)] private float standoff = 9f;

        [Tooltip("Hill radius assumed when the target isn't a hill, in metres.")]
        [SerializeField, Min(0.1f)] private float fallbackRadius = 8f;

        [Tooltip("0 = drift there lazily, 1 = as fast as possible.")]
        [SerializeField, Range(0f, 1f)] private float urgency = 0.6f;

        [Tooltip("Stop within this many metres of the waiting spot.")]
        [SerializeField, Min(0f)] private float arriveRadius = 2f;

        protected override void Tick(in ShipPilotContext ctx, State state, in ShipSnapshot target, ref MoveIntent move)
        {
            if (!state.LookedUp)
            {
                state.LookedUp = true;
                state.Self = ctx.Owner != null ? ctx.Owner.GetComponentInParent<ShipMovement>() : null;
            }

            float radius = ctx.Target.Source is HillObjective hill && hill.Radius > 0f ? hill.Radius : fallbackRadius;
            if (!StageOutsideHill.ShouldStageNow(state.Self))
            {
                // Nothing to wait for: go and take the hill.
                move.GoTo(target.Position, 1f, radius * 0.5f);
                return;
            }

            // Our own bearing from the hill: the nearest point on the ring, so we settle instead of circling.
            Vector2 spot = HillGeometry.StagingSpot(target.Position, radius, standoff, ctx.Self.Position, 0f);
            move.GoTo(spot, urgency, arriveRadius);
        }
    }
}
