using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Keeps the Move channel's target at a preferred distance: backs off when it is too close and closes in when
    /// it is too far, so we fight at the range our guns like best.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Hold Range", order = -829)]
    public sealed class HoldRange : ShipMoveBehaviour<HoldRange.State>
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
