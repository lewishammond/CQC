using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Flies after the Move channel's target.</summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Chase Target", order = -833)]
    public sealed class ChaseTarget : ShipMoveBehaviour<ChaseTarget.State>
    {
        /// <summary>Per-ship runtime values.</summary>
        public sealed class State
        {
        }

        protected override void Tick(in ShipPilotContext ctx, State s, ref MoveIntent move)
        {
        }
    }
}
