using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Flies to where the Move channel's target will be rather than where it is (lead pursuit), to catch a fast or
    /// fleeing target that Chase Target would trail behind.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Intercept Target", order = -827)]
    public sealed class InterceptTarget : ShipMoveBehaviour<InterceptTarget.State>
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
