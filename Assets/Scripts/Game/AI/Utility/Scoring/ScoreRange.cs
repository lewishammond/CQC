using System.Diagnostics;
using Debug = UnityEngine.Debug;

namespace CQC.Game.AI.Utility.Scoring
{
    /// <summary>
    /// Every node outputs a score in 0..1. These checks raise an assertion when one does not (development builds and
    /// the Editor only; compiled out otherwise). Callers still clamp, so a bad node never breaks a decision.
    /// </summary>
    public static class ScoreRange
    {
        // Smooth custom-point curves overshoot by a hair between keys; that is harmless once clamped, so only flag
        // real excursions. Matches the editor's ResponseCurves.StaysInScoreRange check.
        private const float Tolerance = 0.001f;

        public static bool Contains(float score) => score >= -Tolerance && score <= 1f + Tolerance;

        [Conditional("UNITY_ASSERTIONS")]
        public static void Assert(float score, string node, string what)
        {
            if (!Contains(score))
                Debug.LogAssertion($"Utility AI: {node} {what} is {score}, outside 0..1. It has been clamped.");
        }
    }
}
