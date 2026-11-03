using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Charges straight into the Move channel's target at full speed to finish off a badly damaged ship (see the
    /// Target Health and Own Health values).
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Ram Target", order = -824)]
    public sealed class RamTarget : ShipTargetMoveBehaviour<NoState>
    {
        [Tooltip("Aim this many seconds ahead of the target so a moving one doesn't slip past.")]
        [SerializeField, Min(0f)] private float leadSeconds = 0.3f;

        protected override void Tick(in ShipPilotContext ctx, NoState state, in ShipSnapshot target, ref MoveIntent move)
        {
            Vector2 impactPoint = TargetPrediction.PositionIn(in target, leadSeconds);
            Vector2 charge = Steering.Direction(ctx.Self.Position, impactPoint, ctx.Self.Forward);

            // Fly rather than GoTo: no slowing down on arrival.
            move.Fly(charge * ctx.Kinematics.TopSpeed, 1f);
            // Ramming means hitting things: skip obstacle avoidance.
            move.Direct = true;
        }
    }
}
