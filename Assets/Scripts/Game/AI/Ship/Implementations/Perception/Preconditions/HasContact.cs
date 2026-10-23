using System;
using System.Collections.Generic;
using UnityEngine;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Passes when this AI knows about any ship: remembered, or (with Visible Only) seen on the latest scan.</summary>
    [Serializable, UtilityPrecondition("Ship/Perception/Has Contact", "This AI knows about at least one ship.")]
    public sealed class HasContact : IPrecondition
    {
        [Tooltip("Only count contacts seen on the latest scan, not ones remembered.")]
        public bool VisibleOnly;

        public bool IsMet(IUtilityBrain brain)
        {
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            if (perception == null)
                return false;

            IReadOnlyList<ShipContact> contacts = perception.Contacts;
            if (!VisibleOnly)
                return contacts.Count > 0;

            for (int i = 0; i < contacts.Count; i++)
            {
                if (contacts[i].IsVisible)
                    return true;
            }

            return false;
        }
    }
}
