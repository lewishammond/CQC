using CQC.Game.AI.Utility.Curves;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Default curves for "how sloppy at each skill". Humanisers, filters and behaviours read the curve at the pilot's
    /// skill (<c>ctx.Skill</c>, 0..1) and get 0..1 back: 1 = the full amount of error, 0 = none.
    /// </summary>
    public static class SkillCurve
    {
        /// <summary>Full error at skill 0, none at skill 1, in a straight line. Reshape it in the inspector.</summary>
        public static ResponseCurve Falling() =>
            new(new ShapedResponseCurve(ResponseShape.Linear, 0f, 1f, flip: true));

        /// <summary>
        /// True when a curve's output is small enough to count as "no error at all", so a stage can skip its work and
        /// leave the input exactly as it was.
        /// </summary>
        public static bool IsOff(float amount) => amount <= 0.001f;
    }
}
