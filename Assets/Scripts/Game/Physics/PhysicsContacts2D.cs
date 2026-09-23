using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Physics
{
    public static class PhysicsContacts2D
    {
        /// <summary>Gets the first manifold point of a contact and its normal, which points from shape A to shape B.</summary>
        public static bool TryGetFirstPoint(in PhysicsEvents.ContactBeginEvent beginEvent, out Vector2 point, out Vector2 normal)
        {
            point = default;
            normal = default;

            PhysicsShape.ContactId contactId = beginEvent.contactId;
            if (!contactId.isValid)
                return false;

            PhysicsShape.ContactManifold manifold = contactId.contact.manifold;
            if (manifold.pointCount == 0)
                return false;

            point = manifold[0].pointA;
            normal = manifold.normal;
            return true;
        }
    }
}
