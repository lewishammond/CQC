using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Roams the arena when there is nothing to fight, so the ship keeps moving instead of sitting still. Has no
    /// target; it is the fallback when no other move scores.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Wander", order = -823)]
    public sealed class Wander : ShipMoveBehaviour<Wander.State>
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
