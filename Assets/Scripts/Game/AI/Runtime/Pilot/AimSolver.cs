using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>Where to aim so a projectile meets a moving target.</summary>
    public static class AimSolver
    {
        /// <summary>
        /// Solves the intercept for a projectile fired from <paramref name="shooterPosition"/> at
        /// <paramref name="projectileSpeed"/>, also carrying <paramref name="inheritedVelocity"/> (the shooter's own
        /// velocity, for guns that add it). Returns false — and the target's current position — when no shot can
        /// connect within <paramref name="maxTime"/>.
        /// </summary>
        public static bool TryIntercept(Vector2 shooterPosition, Vector2 inheritedVelocity, float projectileSpeed,
            Vector2 targetPosition, Vector2 targetVelocity, float maxTime, out Vector2 aimPoint, out float time)
        {
            aimPoint = targetPosition;
            time = 0f;
            if (projectileSpeed <= 0.001f)
                return false;

            // In the frame moving with the inherited velocity, the projectile flies at projectileSpeed.
            var offset = targetPosition - shooterPosition;
            var relativeVelocity = targetVelocity - inheritedVelocity;
            float a = Vector2.Dot(relativeVelocity, relativeVelocity) - projectileSpeed * projectileSpeed;
            float b = 2f * Vector2.Dot(offset, relativeVelocity);
            float c = Vector2.Dot(offset, offset);

            float t;
            if (Mathf.Abs(a) < 1e-5f) {
                if (Mathf.Abs(b) < 1e-5f)
                    return false;
                t = -c / b;
            } else {
                float discriminant = b * b - 4f * a * c;
                if (discriminant < 0f)
                    return false;
                float root = Mathf.Sqrt(discriminant);
                float t1 = (-b - root) / (2f * a);
                float t2 = (-b + root) / (2f * a);
                t = t1 > 0f && (t1 < t2 || t2 <= 0f) ? t1 : t2;
            }

            if (t <= 0f || t > maxTime)
                return false;
            time = t;
            // The point to point the gun at, in world space: where the target will be, minus where the
            // inherited velocity alone would carry the projectile.
            aimPoint = targetPosition + relativeVelocity * t;
            return true;
        }
    }
}
