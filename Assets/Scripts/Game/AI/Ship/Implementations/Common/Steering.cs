using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Plain 2D geometry for steering, shared by behaviours and humanisers. XY plane, angles in degrees, positive =
    /// counter-clockwise, 0 = +Y (the same convention as <see cref="ShipSnapshot.HeadingDegrees"/>).
    /// </summary>
    public static class Steering
    {
        /// <summary>Vectors (offsets, velocities, sticks) shorter than this are treated as zero: they have no usable direction.</summary>
        public const float ZeroLength = 0.01f;

        /// <summary>True when <paramref name="vector"/> is too short to have a usable direction.</summary>
        public static bool IsZero(Vector2 vector) => vector.sqrMagnitude < ZeroLength * ZeroLength;

        /// <summary><paramref name="direction"/> turned by <paramref name="degrees"/> (positive = counter-clockwise).</summary>
        public static Vector2 Rotate(Vector2 direction, float degrees)
        {
            float radians = degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians);
            float cos = Mathf.Cos(radians);
            return new Vector2(direction.x * cos - direction.y * sin, direction.x * sin + direction.y * cos);
        }

        /// <summary>The unit vector pointing <paramref name="degrees"/> from +Y.</summary>
        public static Vector2 FromHeading(float degrees) => Rotate(Vector2.up, degrees);

        /// <summary>Positive when <paramref name="offset"/> points to the left of <paramref name="forward"/>, negative to the right.</summary>
        public static float SideOf(Vector2 forward, Vector2 offset) => forward.x * offset.y - forward.y * offset.x;

        /// <summary>+1 when <paramref name="offset"/> is on the left of <paramref name="forward"/>, -1 on the right (dead ahead counts as left).</summary>
        public static float SideSign(Vector2 forward, Vector2 offset) => SideOf(forward, offset) >= 0f ? 1f : -1f;

        /// <summary>The unit vector 90° to the left of <paramref name="forward"/>.</summary>
        public static Vector2 LeftOf(Vector2 forward) => new(-forward.y, forward.x);

        /// <summary>The unit direction from <paramref name="from"/> to <paramref name="to"/>, or <paramref name="fallback"/> when they overlap.</summary>
        public static Vector2 Direction(Vector2 from, Vector2 to, Vector2 fallback)
        {
            Vector2 offset = to - from;
            float length = offset.magnitude;
            return length > ZeroLength ? offset / length : fallback;
        }

        /// <summary><paramref name="vector"/> normalised, or zero when it is too short to have a direction.</summary>
        public static Vector2 SafeNormalize(Vector2 vector)
        {
            float length = vector.magnitude;
            return length > ZeroLength ? vector / length : Vector2.zero;
        }

        /// <summary>
        /// A point on the circle of <paramref name="radius"/> around <paramref name="centre"/>,
        /// <paramref name="degreesAhead"/> round from where <paramref name="from"/> is now. Steer at it to orbit;
        /// positive goes counter-clockwise.
        /// </summary>
        public static Vector2 OrbitPoint(Vector2 centre, Vector2 from, float radius, float degreesAhead)
        {
            Vector2 outward = Direction(centre, from, Vector2.up);
            return centre + Rotate(outward, degreesAhead) * radius;
        }
    }
}
