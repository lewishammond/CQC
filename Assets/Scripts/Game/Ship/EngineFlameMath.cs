using System.Runtime.CompilerServices;
using UnityEngine;

[assembly: InternalsVisibleTo("CQC.Game.Ship.Tests")]

namespace CQC.Game.Ship
{
    /// <summary>
    /// Pure throttle-to-visual mapping for <see cref="Engine"/>, kept separate from the
    /// MonoBehaviour so it can be covered by EditMode tests without a scene. The per-particle
    /// shaping math (stream position, taper) mirrors what <c>EngineEmissionJob</c> computes in
    /// Burst; these versions exist so that math can be verified without running a job.
    /// </summary>
    internal static class EngineFlameMath
    {
        internal static float ClampThrottle(float throttle) => Mathf.Clamp01(throttle);

        /// <summary>Smoothly eases the displayed throttle toward the target throttle.</summary>
        internal static float SmoothThrottle(float current, float target, float response, float deltaTime)
        {
            if (response <= 0f)
                return target;

            float t = 1f - Mathf.Exp(-response * deltaTime);
            return Mathf.Lerp(current, target, t);
        }

        internal static float PixelsToUnits(float pixels, float pixelsPerUnit)
        {
            if (pixelsPerUnit <= 0f)
                return 0f;

            return pixels / pixelsPerUnit;
        }

        /// <summary>Interpolates an idle/max pair by throttle (0-1).</summary>
        internal static float Lerp01ByThrottle(float idleValue, float maxValue, float throttle) =>
            Mathf.LerpUnclamped(idleValue, maxValue, ClampThrottle(throttle));

        /// <summary>
        /// The signed, centred position (-1 at the leftmost stream, +1 at the rightmost, 0 for a
        /// single stream) of a stream index across the nozzle width.
        /// </summary>
        internal static float StreamCentre(int streamIndex, int streamCount)
        {
            if (streamCount <= 1)
                return 0f;

            return (streamIndex / (float)(streamCount - 1)) * 2f - 1f;
        }

        /// <summary>
        /// The lifetime (and so travel distance, at roughly constant speed) of a particle at lateral
        /// position <paramref name="u"/> across the nozzle (-1..1, 0 = centre). Particles nearer the
        /// edge live for less time, so each stream tapers to a point instead of a constant-width bar.
        /// </summary>
        internal static float TaperedLifetime(float u, float taperExponent, float baseLifetime)
        {
            float taper = Mathf.Pow(1f - Mathf.Clamp01(Mathf.Abs(u)), Mathf.Max(0.01f, taperExponent));
            return Mathf.Max(0.001f, baseLifetime * taper);
        }

        /// <summary>
        /// The spawn position of the k-th of <paramref name="count"/> particles emitted this frame,
        /// interpolated between last frame's and this frame's emitter position and pushed forward by
        /// the emitter's own velocity, so a fast-moving emitter doesn't leave gaps ("beads") between
        /// per-frame bursts.
        /// </summary>
        internal static Vector2 SubFrameSpawnPosition(Vector2 previousPosition, Vector2 currentPosition,
            Vector2 emitterVelocity, float t, float deltaTime)
        {
            var basePosition = Vector2.LerpUnclamped(previousPosition, currentPosition, t);
            return basePosition + emitterVelocity * ((1f - t) * deltaTime);
        }
    }
}
