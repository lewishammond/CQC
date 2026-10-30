using Unity.Collections;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Physics
{
    /// <summary>Small Physics Core helpers shared by gameplay code.</summary>
    public static class PhysicsUtils
    {
        /// <summary>
        /// The physics body behind <paramref name="obj"/> (a GameObject or one of its components). Uses GetComponent, so
        /// call it once and cache the result, not once per check.
        /// </summary>
        public static PhysicsBody BodyOf(Object obj)
        {
            GameObject go = obj is Component c ? c.gameObject : obj as GameObject;
            var pose = go != null ? go.GetComponent<PhysicsPose>() : null;
            return pose != null ? pose.body : default;
        }

        /// <summary>
        /// Casts a ray from <paramref name="from"/> to <paramref name="to"/> and returns the nearest hit that isn't
        /// <paramref name="ignoreA"/> or <paramref name="ignoreB"/>. False when nothing is in between.
        /// </summary>
        public static bool TryRaycastBetween(PhysicsWorld world, Vector2 from, Vector2 to,
            PhysicsBody ignoreA, PhysicsBody ignoreB, PhysicsQuery.QueryFilter filter,
            out PhysicsQuery.WorldCastResult result)
        {
            Vector2 delta = to - from;
            var input = new PhysicsQuery.CastRayInput { origin = from, translation = delta };

            // AllSorted returns every hit nearest-first, so the first one that isn't an ignored body is the blocker.
            using var hits = world.CastRay(input, filter, PhysicsQuery.WorldCastMode.AllSorted, Allocator.Temp);

            for (var i = 0; i < hits.Length; i++)
            {
                if (!hits[i].shape.isValid)
                    continue;

                var body = hits[i].shape.body;
                if (body == ignoreA || body == ignoreB)
                    continue;

                result = hits[i];
                return true;
            }

            result = default;
            return false; // nothing between the two positions
        }
    }
}
