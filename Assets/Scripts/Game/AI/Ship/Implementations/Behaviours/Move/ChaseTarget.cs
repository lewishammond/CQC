using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Flies after the Move channel's target, slowing to stop at a follow distance from it.</summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Chase Target", order = -833)]
    public sealed class ChaseTarget : ShipTargetMoveBehaviour<NoState>
    {
        [Tooltip("Stop this many metres short of the target.")]
        [SerializeField, Min(0f)] private float followDistance = 6f;

        [Tooltip("0 = drift after it lazily, 1 = as fast as possible.")]
        [SerializeField, Range(0f, 1f)] private float urgency = 1f;

        protected override void Tick(in ShipPilotContext ctx, NoState state, in ShipSnapshot target, ref MoveIntent move)
        {
            move.GoTo(target.Position, urgency, followDistance);
        }
    }
}
