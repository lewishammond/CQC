using System;
using System.Collections.Generic;
using UnityEngine;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Passes when this AI knows about any ship: remembered, or (with Visible Only) seen on the latest scan.</summary>
    [Serializable, UtilityPrecondition("Ship/Perception/Has Contact", "This AI knows about at least one (hostile, unless Include Teammates) ship.")]
    public sealed class HasContact : IPrecondition
    {
        [Tooltip("Only count contacts seen on the latest scan, not ones remembered.")]
        public bool VisibleOnly;

        [Tooltip("Also count ships on this AI's team (team modes). Off = hostile ships only.")]
        public bool IncludeTeammates;

        public bool IsMet(IUtilityBrain brain)
        {
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            if (perception == null)
                return false;

            IReadOnlyList<ShipContact> contacts = perception.Contacts;
            for (int i = 0; i < contacts.Count; i++)
            {
                if (VisibleOnly && !contacts[i].IsVisible)
                    continue;
                if (!IncludeTeammates && contacts[i].IsTeammate)
                    continue;
                return true;
            }

            return false;
        }
    }
}
