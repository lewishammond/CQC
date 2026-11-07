using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Waits on a ring just outside a crowded hill, on our side of it (the nearest point on the ring), while
    /// the Facing and Shoot brains pick off ships going in or out. Pick it with the Current Hill target
    /// and gate it with Stage Outside Hill.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/KOTH/Stage At Hill", order = -815)]
    public sealed class StageAtHill : ShipTargetMoveBehaviour<NoState>
    {
        [Tooltip("Metres outside the hill's edge to wait.")]
        [SerializeField, Min(0f)] private float standoff = 9f;

        [Tooltip("Hill radius assumed when the target isn't a hill, in metres.")]
        [SerializeField, Min(0.1f)] private float fallbackRadius = 8f;

        [Tooltip("0 = drift there lazily, 1 = as fast as possible.")]
        [SerializeField, Range(0f, 1f)] private float urgency = 0.6f;

        [Tooltip("Stop within this many metres of the waiting spot.")]
        [SerializeField, Min(0f)] private float arriveRadius = 2f;

        protected override void Tick(in ShipPilotContext ctx, NoState state, in ShipSnapshot target, ref MoveIntent move)
        {
            float radius = ctx.Target.Source is HillObjective hill && hill.Radius > 0f ? hill.Radius : fallbackRadius;
            // Our own bearing from the hill: the nearest point on the ring, so we settle instead of circling.
            Vector2 spot = HillGeometry.StagingSpot(target.Position, radius, standoff, ctx.Self.Position, 0f);
            move.GoTo(spot, urgency, arriveRadius);
        }
    }
}
