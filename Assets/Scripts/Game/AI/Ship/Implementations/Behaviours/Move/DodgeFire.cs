using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Jinks sideways across the Move channel's target's aim line in short bursts while it is pointing at us (see
    /// the Heading To Us value), to spoil its shots.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/Dodge Fire", order = -828)]
    public sealed class DodgeFire : ShipMoveBehaviour<DodgeFire.State>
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
