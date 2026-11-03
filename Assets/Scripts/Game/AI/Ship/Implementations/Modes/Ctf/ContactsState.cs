using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>Per-ship cache of the perception component, for behaviours that look at contacts.</summary>
    public sealed class ContactsState
    {
        public ShipPerception Perception;
        public bool LookedUp;

        public ShipPerception Get(GameObject owner)
        {
            if (!LookedUp)
            {
                LookedUp = true;
                Perception = owner != null ? owner.GetComponent<ShipPerception>() : null;
            }
            return Perception;
        }

        /// <summary>The nearest known hostile to <paramref name="point"/>, by last-seen position.</summary>
        public bool TryNearestHostile(GameObject owner, Vector2 point, out Vector2 position)
        {
            position = default;
            ShipPerception perception = Get(owner);
            if (perception == null)
                return false;
            float best = float.PositiveInfinity;
            IReadOnlyList<ShipContact> contacts = perception.Contacts;
            for (int i = 0; i < contacts.Count; i++)
            {
                if (contacts[i].IsTeammate)
                    continue;
                float distance = (contacts[i].LastSeen.Position - point).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    position = contacts[i].LastSeen.Position;
                }
            }
            return best < float.PositiveInfinity;
        }
    }
}
