using System;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Passes when the Move behaviour flying the ship right now has this stance (Attack, Evade, Travel). Reads the pilot,
    /// so it follows whatever really drives the Move channel, including forced behaviours in the preview.
    /// </summary>
    [Serializable, UtilityPrecondition("Ship/Move/Move Stance Is", "The running Move behaviour is attacking, evading or travelling.")]
    public sealed class MoveStanceIs : IPrecondition
    {
        [Tooltip("The stance to check for.")]
        public MoveStance Stance = MoveStance.Attack;

        [Tooltip("Pass when the stance is anything else instead (or nothing is moving the ship).")]
        public bool Not;

        public bool IsMet(IUtilityBrain brain)
        {
            AIShipPilot pilot = brain.Agent.GetCachedComponent<AIShipPilot>();
            bool matches = pilot != null && pilot.Pilot != null
                           && pilot.Pilot.GetActiveBehaviour(ShipChannel.Move) is IMoveStance moving
                           && moving.Stance == Stance;
            return matches != Not;
        }
    }
}
