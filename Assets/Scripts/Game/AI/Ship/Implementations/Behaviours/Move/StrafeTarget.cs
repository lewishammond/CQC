using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Circles the Move channel's target while staying out of its gun arc: the target is slow and close, so orbit it
    /// and keep behind or beside its nose (see the Heading To Us value) instead of in front of it.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Strafe Target", order = -832)]
    public sealed class StrafeTarget : ShipMoveBehaviour<StrafeTarget.State>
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
