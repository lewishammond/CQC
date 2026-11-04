using System;
using UnityEngine;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Passes when this AI has a rough bearing on a ship it can't see (its off-screen arrow). Bearings exist only while no
    /// enemy is in sight.
    /// </summary>
    [Serializable, UtilityPrecondition("Ship/Perception/Has Bearing", "This AI has a rough direction to a (hostile, unless Include Teammates) ship it can't see.")]
    public sealed class HasBearing : IPrecondition
    {
        [Tooltip("Also count bearings on ships of this AI's team (team modes). Off = hostile ships only.")]
        public bool IncludeTeammates;

        public bool IsMet(IUtilityBrain brain)
        {
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            return perception != null && perception.TryGetStrongestBearing(IncludeTeammates, out _);
        }
    }
}
