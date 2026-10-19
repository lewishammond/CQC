using CQC.Game.Physics;
using Unity.Collections;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// The physics questions bots ask: can I see that, and how far until I hit a wall? Only static geometry blocks
    /// (walls, destructible terrain); ships, bullets and debris don't. Uses temporary native memory, so no garbage.
    /// </summary>
    public static class BotPhysics
    {
        private static PhysicsQuery.QueryFilter TerrainFilter => new(
            PhysicsMask.All,
            PhysicsMask.All,
            PhysicsWorld.IgnoreFilter.IgnoreTriggerShapes | PhysicsWorld.IgnoreFilter.IgnoreDynamicBodies |
            PhysicsWorld.IgnoreFilter.IgnoreKinematicBodies);

        /// <summary>Whether nothing static stands between <paramref name="from"/> and <paramref name="to"/>.</summary>
        public static bool HasLineOfSight(Vector2 from, Vector2 to)
        {
            var world = PhysicsStepper2D.World;
            if (!world.isValid)
                return true;
            var translation = to - from;
            if (translation.sqrMagnitude < 0.0001f)
                return true;

            var hits = world.CastRay(new PhysicsQuery.CastRayInput { origin = from, translation = translation },
                TerrainFilter, PhysicsQuery.WorldCastMode.Closest, Allocator.Temp);
            bool clear = hits.Length == 0;
            if (hits.IsCreated)
                hits.Dispose();
            return clear;
        }

        /// <summary>
        /// Sweeps a circle of <paramref name="radius"/> from <paramref name="from"/> along <paramref name="translation"/>;
        /// returns the free fraction of the way (1 = nothing in the way).
        /// </summary>
        public static float SweepFraction(Vector2 from, Vector2 translation, float radius)
        {
            var world = PhysicsStepper2D.World;
            if (!world.isValid || translation.sqrMagnitude < 0.0001f)
                return 1f;

            var hits = world.CastGeometry(new CircleGeometry { center = from, radius = radius }, translation,
                TerrainFilter, PhysicsQuery.WorldCastMode.Closest, Allocator.Temp);
            float fraction = hits.Length > 0 ? Mathf.Clamp01(hits[0].fraction) : 1f;
            if (hits.IsCreated)
                hits.Dispose();
            return fraction;
        }
    }
}
