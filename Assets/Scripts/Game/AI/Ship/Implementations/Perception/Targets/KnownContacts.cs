using System;
using System.Collections.Generic;
using UnityEngine;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Runtime;
using Object = UnityEngine.Object;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>Lists the ships this AI knows about, for a utility's For Each.</summary>
    [Serializable, UtilityTargetSource("Ship/Perception/Known Contacts", "Every ship this AI currently knows about (hostile only unless Include Teammates).")]
    public sealed class KnownContacts : IUtilityTargetSource
    {
        [Tooltip("Only list contacts seen on the latest scan, not ones remembered.")]
        public bool VisibleOnly;

        [Tooltip("Also list ships on this AI's team (team modes). Off = hostile ships only.")]
        public bool IncludeTeammates;

        public void GetTargets(IUtilityBrain brain, List<Object> targets)
        {
            ShipPerception perception = brain.Agent.GetCachedComponent<ShipPerception>();
            if (perception == null)
                return;

            IReadOnlyList<ShipContact> contacts = perception.Contacts;
            for (int i = 0; i < contacts.Count; i++)
            {
                ShipContact contact = contacts[i];
                if (VisibleOnly && !contact.IsVisible)
                    continue;
                if (!IncludeTeammates && contact.IsTeammate)
                    continue;
                targets.Add(contact.Source);
            }
        }
    }
}
