using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Flies to where the Move channel's target was last seen, then sweeps the area to find it again (see the
    /// Seconds Since Seen value).
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Search Last Known", order = -825)]
    public sealed class SearchLastKnown : ShipMoveBehaviour<SearchLastKnown.State>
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
