using Unity.Mathematics;
using Unity.U2D.Physics;

namespace CQC.Game.AI.Ship.Navigation
{
    /// <summary>
    /// What kind of obstacle a body is to a pilot. <b>Small</b> obstacles (static or kinematic bodies whose bounds fit
    /// within a radius, such as small asteroids) can be brushed past at a low speed for a small hit, so navigation may
    /// plan through them. Everything else (big rocks, stations, ships, anything that moves under physics) is a wall.
    /// Burst-safe: used by the navigation jobs and by main-thread probes alike.
    /// </summary>
    public static class NavObstacles
    {
        /// <summary>True when <paramref name="body"/> is fixed in place and fits within <paramref name="radius"/> metres.</summary>
        public static bool IsSmall(PhysicsBody body, float radius)
        {
            if (radius <= 0f || !body.isValid || body.type == PhysicsBody.BodyType.Dynamic)
                return false;
            float2 extents = body.GetAABB().extents;
            return math.max(extents.x, extents.y) <= radius;
        }
    }
}
