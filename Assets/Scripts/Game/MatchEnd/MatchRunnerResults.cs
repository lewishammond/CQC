using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Match;
using CQC.Game.MatchResults;
using Game.Player;
using UnityEngine;

namespace CQC.Game.MatchEnd
{
    /// <summary>
    /// Builds a results report from a <see cref="MatchRunner"/>'s scoreboard: the final scores once the match has
    /// ended, the scores as they stand while it runs. Players and bots both take part. Fills in the mode's title and the
    /// match scores only.
    /// </summary>
    public static class MatchRunnerResults
    {
        /// <param name="ships">Optional: each pilot's loaded ship sprite.</param>
        public static bool TryCreateReport(MatchRunner runner, out MatchResultsReport report,
            Func<IScoreable, Sprite> ships = null)
        {
            report = null;
            var scoreboard = runner != null ? runner.GameMode?.Scoreboard : null;
            var description = runner != null ? runner.Description : null;
            if (scoreboard == null || description == null || runner.Players == null || runner.Players.Count == 0)
                return false;

            var result = ScoreboardResults.Create(scoreboard, description.ScoreFormat, Participants(scoreboard, runner),
                ships: ships);
            if (result.Entries.Count == 0)
                return false;

            report = new MatchResultsReport
            {
                ModeName = description.Name,
                ThemeColor = description.ThemeColor,
                ModeIcon = description.Icon,
                Result = result,
            };
            return true;
        }

        // Team modes score teams; everything else scores the pilots, players first, then the bots.
        private static List<IScoreable> Participants(IScoreboard scoreboard, MatchRunner runner)
        {
            var participants = new List<IScoreable>();
            if (runner.GameMode != null && runner.GameMode.UsesTeams)
            {
                // Both teams always show, even one that never scored.
                if (MatchContext.TryGetInstance(out var teamMatch))
                {
                    foreach (var team in teamMatch.Teams)
                        participants.Add(team);
                }
                var scores = new Dictionary<IScoreable, float>();
                scoreboard.ReadScores(scores);
                foreach (var key in scores.Keys)
                {
                    if (key is ITeam && !participants.Contains(key))
                        participants.Add(key);
                }
                if (participants.Count > 0)
                    return participants;
            }
            foreach (var player in runner.Players)
                participants.Add(player);
            // Bots aren't players; they're only known as the scorers registered for their ships.
            if (MatchContext.TryGetInstance(out var match))
            {
                foreach (var scoreable in match.Scoreables)
                {
                    if (scoreable is not ITeam && !participants.Contains(scoreable))
                        participants.Add(scoreable);
                }
            }
            return participants;
        }
    }
}
