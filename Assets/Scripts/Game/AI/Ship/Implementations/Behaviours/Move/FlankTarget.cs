using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Swings wide around the Move channel's target to reach its tail, staying out of its gun arc on the way in
    /// rather than orbiting at a fixed radius like Strafe Target.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Flank Target", order = -826)]
    public sealed class FlankTarget : ShipTargetMoveBehaviour<NoState>
    {
        [Tooltip("Aim for this many metres behind the target's tail.")]
        [SerializeField, Min(0f)] private float tailDistance = 7f;

        [Tooltip("Half the width of the target's gun arc, in degrees off its nose. Inside it we swing out wide first.")]
        [SerializeField, Range(0f, 180f)] private float gunArcHalfAngle = 40f;

        [Tooltip("How far out to the side to swing while getting out of the gun arc, in metres.")]
        [SerializeField, Min(0f)] private float swingWidth = 10f;

        [Tooltip("Metres from the tail spot that count as there.")]
        [SerializeField, Min(0f)] private float arriveRadius = 1.5f;

        protected override void Tick(in ShipPilotContext ctx, NoState state, in ShipSnapshot target, ref MoveIntent move)
        {
            Vector2 us = ctx.Self.Position;

            if (!TargetPrediction.IsInGunArc(in target, us, gunArcHalfAngle))
            {
                move.GoTo(TargetPrediction.TailPoint(in target, tailDistance), 1f, arriveRadius);
                return;
            }

            // In front of its guns: get out sideways first, on whichever side we're already on.
            float side = TargetPrediction.SideSign(in target, us);
            Vector2 wideSpot = target.Position + Steering.LeftOf(target.Forward) * (side * swingWidth);
            move.GoTo(wideSpot, 1f, arriveRadius);
        }
    }
}
