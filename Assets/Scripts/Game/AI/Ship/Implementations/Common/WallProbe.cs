using CQC.Game.AI.Ship.Navigation;
using CQC.Game.Physics;
using CQC.Game.Ship;
using Unity.Collections;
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
        /// How far a hull of <paramref name="radius"/> can travel along <paramref name="direction"/> before hitting
        /// something, up to <paramref name="length"/>. Small fixed rocks (see <see cref="NavObstacles.IsSmall"/>) within
        /// <paramref name="ignoreSmallerThan"/> don't count, since navigation brushes past those on purpose.
        /// Ships (<see cref="ShipRegistry.IsShipBody"/>) and projectiles never count: they are not walls. Drifting rocks still do.
        /// </summary>
        public static float ClearAlongTravel(Vector2 from, Vector2 direction, float radius, float length, float ignoreSmallerThan,
            PhysicsBody ownBody)
        {
            if (length <= 1e-3f || direction.sqrMagnitude < 1e-6f)
                return length;
            CircleGeometry hull = CircleGeometry.Create(radius, from);
            NativeArray<PhysicsQuery.WorldCastResult> hits = PhysicsStepper2D.World.CastGeometry(hull, direction.normalized * length,
                PhysicsQuery.QueryFilter.defaultFilter, PhysicsQuery.WorldCastMode.AllSorted, Allocator.Temp);
            float clear = length;
            for (int i = 0; i < hits.Length; i++)
            {
                PhysicsShape shape = hits[i].shape;
                if (!shape.isValid || shape.isTrigger)
                    continue;
                PhysicsBody body = shape.body;
                // Ships aren't walls: they move, and Dodge/Ram/navigation deal with them. Drifting rocks still count.
                if (body == ownBody || NavObstacles.IsSmall(body, ignoreSmallerThan) || ShipRegistry.IsShipBody(body) || IsProjectile(body))
                    continue;
                clear = hits[i].fraction * length;
#if CQC_SIM_HARNESS
                RecordHit(body);
#endif
                break;
            }
            if (hits.IsCreated)
                hits.Dispose();
            return clear;
        }

        // Shots in flight aren't walls either: swerving from every passing bullet made holders flip-flop.
        private static bool IsProjectile(PhysicsBody body)
        {
            Transform t = body.isValid ? body.transformObject : null;
            return t != null && t.TryGetComponent(out IProjectile _);
        }

#if CQC_SIM_HARNESS
        /// <summary>Dev only (sim harness): what <see cref="ClearAlongTravel"/> hit, by object name and body type. Read and clear it between runs.</summary>
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        public static readonly System.Collections.Generic.Dictionary<string, int> SimHitCounts = new();

        private static void RecordHit(PhysicsBody body)
        {
            Transform t = body.isValid ? body.transformObject : null;
            string name = t == null ? "<none>" : t.root.name + "/" + t.name;
            name = System.Text.RegularExpressions.Regex.Replace(name, @"(\(Clone\)|\s*\(\d+\)|_\d+)", "") + " [" + body.type + "]";
            SimHitCounts.TryGetValue(name, out int n);
            SimHitCounts[name] = n + 1;
        }
#endif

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
