using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Match;
using CQC.Game.MatchResults;
using Game.Player;
using UnityEngine;

namespace CQC.Game.UI.MatchResults.Debug
{
    /// <summary>
    /// Results from the running match's real scoreboard, when this scene is loaded into a match. Scores as they stand
    /// if the match is still going. No playlist standings: nothing records playlist points for real yet.
    /// </summary>
    public sealed class LiveScoreboardResultsSource : MonoBehaviour, IMatchResultsSource
    {
        private readonly Dictionary<IScoreable, float> m_Scores = new();

        public bool TryGetReport(out MatchResultsReport report)
        {
            report = null;
            if (!MatchRunner.HasInstance)
                return false;
            var runner = MatchRunner.Instance;
            var scoreboard = runner.GameMode?.Scoreboard;
            var description = runner.Description;
            if (scoreboard == null || description == null || runner.Players == null || runner.Players.Count == 0)
                return false;

            var result = ScoreboardResults.Create(scoreboard, description.ScoreFormat, Participants(scoreboard, runner));
            report = new MatchResultsReport
            {
                ModeName = description.Name,
                ThemeColor = description.ThemeColor,
                ModeIcon = description.Icon,
                Result = result,
            };
            return true;
        }

        // Team modes score teams; everything else scores the pilots.
        private List<IScoreable> Participants(GameModes.Modes.Rules.IScoreboard scoreboard, MatchRunner runner)
        {
            var participants = new List<IScoreable>();
            if ((runner.Description.ModeFlags & IGameModeDescription.GameModeFlags.TeamBased) != 0)
            {
                m_Scores.Clear();
                scoreboard.ReadScores(m_Scores);
                foreach (var key in m_Scores.Keys)
                {
                    if (key is ITeam)
                        participants.Add(key);
                }
                if (participants.Count > 0)
                    return participants;
            }
            foreach (var player in runner.Players)
                participants.Add(player);
            return participants;
        }
    }
}
