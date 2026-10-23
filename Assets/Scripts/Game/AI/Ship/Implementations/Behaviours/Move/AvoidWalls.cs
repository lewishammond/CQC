using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Steers away from nearby walls and out of corners. The top-priority move whenever a wall is close (see the
    /// Wall Distance value), so the ship never grinds along the arena edge.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Avoid Walls", order = -830)]
    public sealed class AvoidWalls : ShipMoveBehaviour<AvoidWalls.State>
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
