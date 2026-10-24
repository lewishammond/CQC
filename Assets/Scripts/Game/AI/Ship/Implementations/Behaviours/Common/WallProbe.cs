using CQC.Game.Physics;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Feels for walls with raycasts, for behaviours that steer around them. Anything solid counts, other ships
    /// included; the ship's own body is ignored. Look the body up once with <see cref="FindOwnBody"/> (in
    /// <c>Enter</c>) and keep it in the behaviour's state.
    /// </summary>
    public static class WallProbe
    {
        /// <summary>The ship's own physics body, so probes don't hit it. Uses GetComponent; call once and keep it.</summary>
        public static PhysicsBody FindOwnBody(GameObject owner)
        {
            if (owner == null)
                return default;
            var pose = owner.GetComponentInChildren<PhysicsPose>();
            return pose != null ? pose.body : default;
        }

        /// <summary>How far the ship can fly along <paramref name="direction"/> before hitting something, up to <paramref name="length"/>.</summary>
        public static float ClearDistance(Vector2 from, Vector2 direction, float length, PhysicsBody ownBody)
        {
            bool hit = PhysicsUtils.TryRaycastBetween(PhysicsStepper2D.World, from, from + direction * length,
                ownBody, default, PhysicsQuery.QueryFilter.defaultFilter, out PhysicsQuery.WorldCastResult result);
            return hit ? result.fraction * length : length;
        }

        /// <summary>
        /// <paramref name="preferred"/> if it is clear for <paramref name="length"/> metres; otherwise the first of
        /// <paramref name="turnAngles"/> (each tried left then right) that is, or the clearest direction tried.
        /// </summary>
        public static Vector2 ClearestDirection(Vector2 from, Vector2 preferred, float length, float[] turnAngles,
            PhysicsBody ownBody)
        {
            Vector2 best = preferred;
            float bestClearance = ClearDistance(from, preferred, length, ownBody);
            if (bestClearance >= length)
                return preferred;

            for (int i = 0; i < turnAngles.Length; i++)
            {
                for (int turn = 1; turn >= -1; turn -= 2)
                {
                    Vector2 candidate = Steering.Rotate(preferred, turnAngles[i] * turn);
                    float clearance = ClearDistance(from, candidate, length, ownBody);
                    if (clearance >= length)
                        return candidate;
                    if (clearance > bestClearance)
                    {
                        best = candidate;
                        bestClearance = clearance;
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Feelers spread evenly around the ship; each one touching a wall pushes the opposite way, harder the closer
        /// the wall. Zero when nothing is within <paramref name="length"/>; up to about 1 per touching feeler.
        /// </summary>
        public static Vector2 PushAwayFromWalls(Vector2 from, float length, int feelerCount, PhysicsBody ownBody)
        {
            Vector2 push = Vector2.zero;
            for (int i = 0; i < feelerCount; i++)
            {
                Vector2 feeler = Steering.FromHeading(i * 360f / feelerCount);
                float closeness = 1f - ClearDistance(from, feeler, length, ownBody) / length;
                push -= feeler * closeness;
            }
            return push;
        }

        /// <summary>The distance to the nearest wall in any of <paramref name="feelerCount"/> directions, up to <paramref name="length"/>.</summary>
        public static float NearestWall(Vector2 from, float length, int feelerCount, PhysicsBody ownBody)
        {
            float nearest = length;
            for (int i = 0; i < feelerCount; i++)
            {
                Vector2 feeler = Steering.FromHeading(i * 360f / feelerCount);
                nearest = Mathf.Min(nearest, ClearDistance(from, feeler, length, ownBody));
            }
            return nearest;
        }
    }
}
