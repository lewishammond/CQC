using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Swings wide around the Move channel's target to reach its tail, staying out of its gun arc on the way in
    /// rather than orbiting at a fixed radius like Strafe Target.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Flank Target", order = -826)]
    public sealed class FlankTarget : ShipMoveBehaviour<FlankTarget.State>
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
