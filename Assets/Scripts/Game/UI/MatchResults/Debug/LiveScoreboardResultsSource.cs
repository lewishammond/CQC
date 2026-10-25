using CQC.Game.Match;
using CQC.Game.MatchResults;
using CQC.Game.MatchEnd;
using UnityEngine;

namespace CQC.Game.UI.MatchResults.Debug
{
    /// <summary>
    /// Results from the running match's real scoreboard, when this scene is loaded into a match. Scores as they stand
    /// if the match is still going. No playlist standings: nothing records playlist points for real yet.
    /// </summary>
    public sealed class LiveScoreboardResultsSource : MonoBehaviour, IMatchResultsSource
    {
        public bool TryGetReport(out MatchResultsReport report)
        {
            report = null;
            return MatchRunner.HasInstance && MatchRunnerResults.TryCreateReport(MatchRunner.Instance, out report);
        }
    }
}
