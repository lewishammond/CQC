using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Pure maths that keeps a hill holder's move points inside the ring: clamp a point to a share of the radius, and
    /// pull the point back toward the centre when the ship's momentum would carry it out. Allocation-free.
    /// </summary>
    public static class HillGeometry
    {
        /// <summary>
        /// <paramref name="point"/> if it lies within <paramref name="share"/> × <paramref name="radius"/> of
        /// <paramref name="centre"/>, else the point on that circle in its direction (the centre for a point on it).
        /// </summary>
        public static Vector2 ClampInside(Vector2 centre, float radius, Vector2 point, float share)
        {
            float limit = Mathf.Max(0f, radius * share);
            Vector2 offset = point - centre;
            float distance = offset.magnitude;
            if (distance <= limit)
                return point;
            return distance > 1e-4f ? centre + offset * (limit / distance) : centre;
        }

        /// <summary>
        /// True when a ship at <paramref name="position"/> moving at <paramref name="velocity"/> would be past
        /// <paramref name="share"/> × <paramref name="radius"/> from <paramref name="centre"/> in
        /// <paramref name="lookSeconds"/>, while moving outward.
        /// </summary>
        public static bool WillDriftOut(Vector2 centre, float radius, Vector2 position, Vector2 velocity, float lookSeconds,
            float share)
        {
            Vector2 outward = position - centre;
            if (Vector2.Dot(outward, velocity) <= 0f)
                return false;
            float limit = radius * share;
            return (position + velocity * Mathf.Max(0f, lookSeconds) - centre).sqrMagnitude > limit * limit;
        }

        /// <summary>
        /// The point to fly at so the ship stays in the ring: <paramref name="desired"/> clamped to
        /// <paramref name="share"/> of the radius, swapped for a point near the centre on the far side of the ship's
        /// drift when its momentum would carry it past that share.
        /// </summary>
        public static Vector2 KeepInside(Vector2 centre, float radius, Vector2 position, Vector2 velocity, float lookSeconds,
            float share, Vector2 desired)
        {
            Vector2 clamped = ClampInside(centre, radius, desired, share);
            if (!WillDriftOut(centre, radius, position, velocity, lookSeconds, share))
                return clamped;
            // Aim back across the centre against the drift so the brake points inward.
            Vector2 drift = velocity.sqrMagnitude > 1e-6f ? velocity.normalized : (position - centre).normalized;
            return centre - drift * (radius * share * 0.5f);
        }

        /// <summary>
        /// A waiting spot on a ring <paramref name="standoff"/> metres outside the hill's edge, on our side of it
        /// (toward <paramref name="position"/>), turned <paramref name="driftDegrees"/> round the ring.
        /// </summary>
        public static Vector2 StagingSpot(Vector2 centre, float radius, float standoff, Vector2 position, float driftDegrees)
        {
            Vector2 side = position - centre;
            side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector2.up;
            float angle = driftDegrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            Vector2 turned = new(side.x * cos - side.y * sin, side.x * sin + side.y * cos);
            return centre + turned * (radius + Mathf.Max(0f, standoff));
        }

        /// <summary>
        /// Whether a bot outside the hill should wait at the staging ring instead of diving in: our side already has
        /// <paramref name="maxAlliesInside"/> ships in it (don't send the whole team), or <paramref name="crowd"/> or more
        /// rivals are in it (crowded: pick them off as they come and go). Never when we are already inside.
        /// </summary>
        public static bool ShouldStage(bool inHill, int alliesInside, int rivalsInside, int maxAlliesInside, int crowd)
        {
            // Never wait outside an empty hill, nor leave one we are in.
            if (inHill || alliesInside + rivalsInside <= 0)
                return false;
            return alliesInside >= maxAlliesInside || rivalsInside >= crowd;
        }
    }
}
