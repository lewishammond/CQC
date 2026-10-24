using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Questions behaviours ask about a target ship: where it will be, how long to reach it, whether we are in front
    /// of its guns. Pass the target as the pilot perceives it (<c>ctx.Target.Perceived</c>).
    /// </summary>
    public static class TargetPrediction
    {
        /// <summary>Where the target will be in <paramref name="seconds"/> if it keeps its current velocity.</summary>
        public static Vector2 PositionIn(in ShipSnapshot target, float seconds) =>
            target.Position + target.Velocity * seconds;

        /// <summary>
        /// Roughly how long we need to reach the target flying at <paramref name="ourSpeed"/>: its distance over our
        /// speed, capped at <paramref name="maxSeconds"/>. Good enough for lead pursuit without solving the exact
        /// intercept.
        /// </summary>
        public static float SecondsToReach(Vector2 from, in ShipSnapshot target, float ourSpeed, float maxSeconds)
        {
            float distance = Vector2.Distance(from, target.Position);
            return Mathf.Min(maxSeconds, distance / Mathf.Max(1f, ourSpeed));
        }

        /// <summary>Where to fly to meet the target: its position after the time we need to get there.</summary>
        public static Vector2 InterceptPoint(Vector2 from, in ShipSnapshot target, float ourSpeed, float maxLeadSeconds) =>
            PositionIn(in target, SecondsToReach(from, in target, ourSpeed, maxLeadSeconds));

        /// <summary>Degrees between the target's nose and the direction to <paramref name="point"/>: 0 = it points right at it, 180 = directly away.</summary>
        public static float AngleOffNose(in ShipSnapshot target, Vector2 point) =>
            Vector2.Angle(target.Forward, point - target.Position);

        /// <summary>True when <paramref name="point"/> is within <paramref name="halfAngle"/> degrees of the target's nose.</summary>
        public static bool IsInGunArc(in ShipSnapshot target, Vector2 point, float halfAngle) =>
            AngleOffNose(in target, point) < halfAngle;

        /// <summary>The spot <paramref name="distance"/> metres behind the target's tail.</summary>
        public static Vector2 TailPoint(in ShipSnapshot target, float distance) =>
            target.Position - target.Forward * distance;

        /// <summary>+1 when <paramref name="point"/> is on the target's left, -1 on its right.</summary>
        public static float SideSign(in ShipSnapshot target, Vector2 point) =>
            Steering.SideSign(target.Forward, point - target.Position);

        /// <summary>
        /// Which way to fire so a shot hits the target if it keeps its velocity. Matches how shots really fly: they
        /// leave <paramref name="muzzle"/> at the weapon's muzzle speed plus the shooter's own velocity, in a straight
        /// line, for the weapon's lifetime. False when no shot can reach it (too fast, or out of range); aim straight at
        /// it then.
        /// </summary>
        /// <param name="fireDirection">Unit direction the shot must leave in.</param>
        /// <param name="seconds">Shot flight time to the hit.</param>
        public static bool FiringSolution(Vector2 muzzle, Vector2 shooterVelocity, in ShipSnapshot target,
            float projectileSpeed, float projectileLifetime, out Vector2 fireDirection, out float seconds)
        {
            fireDirection = Vector2.zero;
            seconds = 0f;
            if (projectileSpeed <= 0f)
                return false;

            // The shot inherits our velocity, so in our frame it flies at muzzle speed and the target moves at the
            // difference. Solve |offset + relative · t| = speed · t for the first t > 0:
            // (relative² − speed²) t² + 2 (offset · relative) t + offset² = 0.
            Vector2 offset = target.Position - muzzle;
            Vector2 relative = target.Velocity - shooterVelocity;
            float a = Vector2.Dot(relative, relative) - projectileSpeed * projectileSpeed;
            float b = 2f * Vector2.Dot(offset, relative);
            float c = Vector2.Dot(offset, offset);

            float t;
            if (Mathf.Abs(a) < 1e-4f)
            {
                // Target moving away exactly as fast as the shot: only a closing target can be hit.
                if (b >= 0f)
                    return false;
                t = -c / b;
            }
            else
            {
                float discriminant = b * b - 4f * a * c;
                if (discriminant < 0f)
                    return false;

                float root = Mathf.Sqrt(discriminant);
                float first = (-b - root) / (2f * a);
                float second = (-b + root) / (2f * a);
                if (first > second)
                    (first, second) = (second, first);
                t = first > 0f ? first : second;
                if (t <= 0f)
                    return false;
            }

            if (projectileLifetime > 0f && t > projectileLifetime)
                return false;

            Vector2 aim = offset + relative * t;
            if (Steering.IsZero(aim))
                return false;

            fireDirection = aim.normalized;
            seconds = t;
            return true;
        }

        /// <summary>
        /// <see cref="FiringSolution(Vector2, Vector2, in ShipSnapshot, float, float, out Vector2, out float)"/> with
        /// <paramref name="armament"/>'s primary weapon fired by <paramref name="self"/>.
        /// </summary>
        public static bool FiringSolution(in ShipSnapshot self, in ShipSnapshot target, IShipArmament armament,
            out Vector2 fireDirection, out float seconds)
        {
            fireDirection = Vector2.zero;
            seconds = 0f;
            return armament != null && FiringSolution(armament.PrimaryMuzzlePosition, self.Velocity, in target,
                armament.PrimaryProjectileSpeed, armament.PrimaryProjectileLifetime, out fireDirection, out seconds);
        }

        /// <summary>
        /// The nose direction that points the gun along <paramref name="fireDirection"/>, allowing for a barrel that
        /// isn't lined up with the nose (<paramref name="barrel"/> = the weapon's current fire direction).
        /// </summary>
        public static Vector2 NoseForFireDirection(Vector2 nose, Vector2 barrel, Vector2 fireDirection)
        {
            if (Steering.IsZero(barrel))
                return fireDirection;
            float barrelOffset = Vector2.SignedAngle(nose, barrel);
            return Steering.Rotate(fireDirection, -barrelOffset);
        }
    }
}
