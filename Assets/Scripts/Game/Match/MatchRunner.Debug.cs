#if UNITY_EDITOR || CQC_DEBUG_ALLOW_MATCH_CHEATS

namespace CQC.Game.Match
{
    public sealed partial class MatchRunner
    {
        /// <summary>
        /// Cheat: ends the running match now, through the same end sequence as a time or kill limit. Scores stand as
        /// they are. Not in release builds; the menu item lives in <c>CQC.Game.Match.Cheats</c>.
        /// </summary>
        public void ForceEndMatch()
        {
            if (IsRunning)
                EndMatch();
        }
    }
}

#endif
