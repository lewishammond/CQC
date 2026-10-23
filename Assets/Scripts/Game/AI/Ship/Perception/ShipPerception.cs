using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// What this AI ship knows exists, before any decision: the contacts its sensors have noticed and not yet forgotten.
    /// Graph nodes read it through <c>brain.Agent.GetCachedComponent&lt;ShipPerception&gt;()</c>.
    /// </summary>
    public sealed class ShipPerception : MonoBehaviour
    {
        private readonly List<ShipContact> m_Contacts = new();

        /// <summary>Every known contact. Index it with a for loop; foreach through the interface allocates.</summary>
        public IReadOnlyList<ShipContact> Contacts => m_Contacts;

        /// <summary>The contact for <paramref name="source"/>, if this AI knows about it.</summary>
        public bool TryGet(Object source, out ShipContact contact)
        {
            for (int i = 0; i < m_Contacts.Count; i++)
            {
                if (m_Contacts[i].Source == source)
                {
                    contact = m_Contacts[i];
                    return true;
                }
            }

            contact = default;
            return false;
        }
    }
}
