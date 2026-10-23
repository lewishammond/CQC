using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Charges straight into the Move channel's target at full speed to finish off a badly damaged ship (see the
    /// Target Health and Own Health values).
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Ram Target", order = -824)]
    public sealed class RamTarget : ShipMoveBehaviour<RamTarget.State>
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
