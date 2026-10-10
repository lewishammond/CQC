using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>Pure heading math for <see cref="ShipSpeedLines"/>, kept separate so it can be EditMode tested.</summary>
    internal static class SpeedLinesMath
    {
        /// <summary>
        /// Eases unit direction <paramref name="current"/> towards <paramref name="target"/> over roughly
        /// <paramref name="smoothing"/> seconds and returns it normalised. 0 snaps straight to the target.
        /// </summary>
        internal static Vector2 SmoothDirection(Vector2 current, Vector2 target, float smoothing, float deltaTime)
        {
            if (smoothing <= 0f)
                return target;

            var eased = Vector2.Lerp(current, target, 1f - Mathf.Exp(-deltaTime / smoothing));
            return eased.sqrMagnitude > 1e-6f ? eased.normalized : target;
        }

        internal static Vector2 HeadingToDirection(float headingDegrees)
        {
            float radians = headingDegrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
        }

        /// <summary>
        /// The Speed property that makes particles move at <paramref name="shipSpeed"/> on screen while the
        /// effect's clock runs at <paramref name="timeScale"/>. With the clock stopped it holds at
        /// <paramref name="slowTimeSpeed"/> so nothing divides by zero.
        /// </summary>
        internal static float CompensatedSpeed(float shipSpeed, float timeScale, float slowTimeSpeed) =>
            timeScale > 0f ? shipSpeed / timeScale : Mathf.Max(0f, slowTimeSpeed);

        // Default fastest per-particle parallax (multiple of the Speed property) when none is given.
        private const float k_MaxParticleSpeedFactor = 1.25f;
        // The graph never sets size, so particles keep VFX Graph's default of 0.1 and scale multiplies that.
        internal const float k_ParticleSize = 0.1f;
        // The graph adds this to a particle's Y scale so a still particle is a square dot, not nothing.
        internal const float k_DotScale = 0.3f;

        /// <summary>
        /// The graph's "Speed Scale" that makes the longest line <paramref name="maxLength"/> world units
        /// at <paramref name="maxSpeed"/>. The graph sets a line's Y scale to
        /// dot + (Speed × particle parallax)² × Speed Scale × a random 0.01-1, on top of the default
        /// particle size; <paramref name="maxParallax"/> is the largest parallax a particle can get.
        /// </summary>
        internal static float SpeedScaleForLength(float maxLength, float maxSpeed, float maxParallax = k_MaxParticleSpeedFactor)
        {
            float fastest = Mathf.Max(0.01f, maxSpeed * maxParallax);
            float stretch = Mathf.Max(0f, maxLength / k_ParticleSize - k_DotScale);
            return stretch / (fastest * fastest);
        }

        /// <summary>
        /// Half the extent, along unit <paramref name="direction"/>, of an axis-aligned view with the given
        /// half-width and half-height.
        /// </summary>
        internal static float ViewHalfExtent(Vector2 direction, float halfWidth, float halfHeight) =>
            Mathf.Abs(direction.x) * halfWidth + Mathf.Abs(direction.y) * halfHeight;

        /// <summary>
        /// How deep (from the front edge of a <paramref name="viewLength"/>-long view) lines should spawn so
        /// the view stays evenly filled: lines that travel <paramref name="travelPerLife"/> before dying
        /// cover that much themselves, so only the rest needs spawning into. At rest it is the whole view.
        /// </summary>
        internal static float SpawnBandLength(float viewLength, float travelPerLife) =>
            Mathf.Clamp(viewLength - Mathf.Max(0f, travelPerLife), 0f, Mathf.Max(0f, viewLength));

        /// <summary>
        /// Where <paramref name="ray"/> meets the plane z = <paramref name="planeZ"/>, as an XY point. False when the
        /// ray runs parallel to the plane or points away from it (a corner of the view above the horizon).
        /// </summary>
        internal static bool TryIntersectPlaneZ(Ray ray, float planeZ, out Vector2 point)
        {
            point = default;
            float dz = ray.direction.z;
            if (Mathf.Abs(dz) < 1e-6f)
                return false;

            float distance = (planeZ - ray.origin.z) / dz;
            if (distance <= 0f)
                return false;

            Vector3 hit = ray.origin + ray.direction * distance;
            point = new Vector2(hit.x, hit.y);
            return true;
        }

        /// <summary>
        /// The span of the view whose corners on the play plane are <paramref name="c0"/>-<paramref name="c3"/>,
        /// measured from <paramref name="origin"/>: along unit <paramref name="travel"/> as a centre offset and
        /// half-length, and across it as a half-width about the travel axis (the spawn line stays centred on
        /// that axis, so the half-width reaches the furthest corner on either side).
        /// </summary>
        internal static void ViewSpanFromCorners(Vector2 origin, Vector2 travel, Vector2 c0, Vector2 c1, Vector2 c2,
            Vector2 c3, out float centreOffset, out float halfLength, out float halfWidth)
        {
            var across = new Vector2(-travel.y, travel.x);
            float minAlong = float.MaxValue, maxAlong = float.MinValue, maxAcross = 0f;
            Accumulate(c0);
            Accumulate(c1);
            Accumulate(c2);
            Accumulate(c3);

            centreOffset = (minAlong + maxAlong) * 0.5f;
            halfLength = (maxAlong - minAlong) * 0.5f;
            halfWidth = maxAcross;

            void Accumulate(Vector2 corner)
            {
                Vector2 offset = corner - origin;
                float along = Vector2.Dot(offset, travel);
                minAlong = Mathf.Min(minAlong, along);
                maxAlong = Mathf.Max(maxAlong, along);
                maxAcross = Mathf.Max(maxAcross, Mathf.Abs(Vector2.Dot(offset, across)));
            }
        }

        /// <summary>Speed at which a particle crosses <paramref name="distance"/> in <paramref name="seconds"/>.</summary>
        internal static float PrewarmSweepSpeed(float distance, float seconds) =>
            Mathf.Max(0f, distance) / Mathf.Max(0.01f, seconds);
    }
}
