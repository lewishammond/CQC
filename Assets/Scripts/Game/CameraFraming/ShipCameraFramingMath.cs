using UnityEngine;

namespace CQC.Game.CameraFraming
{
    /// <summary>The framing sums behind <see cref="ShipCameraFraming"/>, kept pure so they can be tested.</summary>
    public static class ShipCameraFramingMath
    {
        /// <summary>
        /// How far the camera must pull back (1 = not at all) so a point <paramref name="offset"/> from the view
        /// centre, plus <paramref name="padding"/>, fits on screen. <paramref name="halfHeight"/> is half the visible
        /// height at zoom 1 and <paramref name="aspect"/> is width over height.
        /// </summary>
        public static float FitZoom(Vector2 offset, float padding, float halfHeight, float aspect)
        {
            if (halfHeight <= 0f || aspect <= 0f)
                return 1f;

            float needY = (Mathf.Abs(offset.y) + padding) / halfHeight;
            float needX = (Mathf.Abs(offset.x) + padding) / (halfHeight * aspect);
            return Mathf.Max(1f, Mathf.Max(needX, needY));
        }

        /// <summary>1 well inside <paramref name="radius"/>, easing to 0 over the last <paramref name="fade"/> metres.</summary>
        public static float RadiusWeight(float distance, float radius, float fade)
        {
            if (radius <= 0f)
                return 0f;

            fade = Mathf.Clamp(fade, 0.0001f, radius);
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((radius - distance) / fade));
        }

        /// <summary>1 right after a hit, falling to 0 once <paramref name="memory"/> seconds have passed.</summary>
        public static float AttackerRecency(float secondsSinceHit, float memory)
        {
            if (memory <= 0f || secondsSinceHit < 0f)
                return 0f;

            return 1f - Mathf.Clamp01(secondsSinceHit / memory);
        }

        /// <summary>
        /// Speed pull-back: 1 below <paramref name="start"/> × top speed, 1 + <paramref name="amount"/> at
        /// <paramref name="full"/> × top speed, shaped by <paramref name="curve"/> in between.
        /// </summary>
        public static float SpeedZoom(float speed, float topSpeed, float start, float full, float amount, AnimationCurve curve)
        {
            if (topSpeed <= 0f || full <= start)
                return 1f;

            float t = Mathf.InverseLerp(start * topSpeed, full * topSpeed, speed);
            float shaped = curve != null && curve.length > 0 ? Mathf.Clamp01(curve.Evaluate(t)) : t;
            return 1f + shaped * amount;
        }

        /// <summary>Limits a lean to <paramref name="maxLength"/> metres in any direction.</summary>
        public static Vector2 ClampLean(Vector2 lean, float maxLength) =>
            Vector2.ClampMagnitude(lean, Mathf.Max(0f, maxLength));
    }
}
