using UnityEngine;

namespace CQC.Game.UI.MatchIntro
{
    /// <summary>
    /// The intro's beat grid. Every beat of the intro starts on a quarter-beat so the whole thing reads as one
    /// rhythm, and music or stings can later lock to the same grid.
    /// </summary>
    public static class MatchIntroTiming
    {
        /// <summary><paramref name="seconds"/> rounded up to the next quarter of <paramref name="beat"/>.</summary>
        public static float OnGrid(float seconds, float beat)
        {
            float quarter = Mathf.Max(0.01f, beat * 0.25f);
            // Small tolerance so values already on the grid don't get bumped a whole quarter by float error.
            return Mathf.Ceil(seconds / quarter - 0.0001f) * quarter;
        }

        /// <summary>True when <paramref name="seconds"/> sits on a quarter-beat.</summary>
        public static bool IsOnGrid(float seconds, float beat)
        {
            float quarters = seconds / (beat * 0.25f);
            return Mathf.Abs(quarters - Mathf.Round(quarters)) < 0.001f;
        }
    }
}
