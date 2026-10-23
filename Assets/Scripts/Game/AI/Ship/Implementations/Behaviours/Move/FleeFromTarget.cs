using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Runs from the Move channel's target to put as much distance between us and it as possible, keeping the escape
    /// path clear of walls and out of its gun arc.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Flee From Target", order = -831)]
    public sealed class FleeFromTarget : ShipMoveBehaviour<FleeFromTarget.State>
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
