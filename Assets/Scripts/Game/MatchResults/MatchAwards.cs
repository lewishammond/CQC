using System.Collections.Generic;
using CQC.Game.GameModes;
using UnityEngine;

namespace CQC.Game.MatchResults
{
    /// <summary>
    /// Per-pilot stats from one match, looked up by the stat ids that <see cref="MatchAwardDefinition"/>s rank by.
    /// Gameplay implements it; the debug scene uses a mock.
    /// </summary>
    public interface IMatchStats
    {
        /// <summary>False when the stat wasn't recorded for this pilot (they can't win that award).</summary>
        bool TryGetStat(string statId, int pilotId, out float value);
    }

    /// <summary>A team's MVP award. Cards show the team's colour as well as the pilot's.</summary>
    public interface ITeamMvpAward : IMatchAward
    {
        string TeamName { get; }
        Color TeamColor { get; }
    }

    /// <summary>The standard <see cref="ITeamMvpAward"/>.</summary>
    public sealed class TeamMvpAward : ITeamMvpAward
    {
        public TeamMvpAward(string title, ResultPilot pilot, string detail, string teamName, Color teamColor)
        {
            Title = title ?? string.Empty;
            Pilot = pilot;
            Detail = detail ?? string.Empty;
            TeamName = teamName ?? string.Empty;
            TeamColor = teamColor;
        }

        public string Title { get; }
        public ResultPilot Pilot { get; }
        public string Detail { get; }
        public string TeamName { get; }
        public Color TeamColor { get; }
    }

    /// <summary>Hands out a mode's authored awards from a match's stats.</summary>
    public static class MatchAwardPicker
    {
        /// <summary>
        /// Up to <paramref name="maxAwards"/> awards: each team's MVP first (team results with a
        /// <paramref name="teamMvp"/> award), then the mode's <paramref name="awards"/> in priority order. Each award
        /// goes to the pilot with the best stat; ties and awards nobody qualifies for are skipped. Pilots who already
        /// have an award only get another when no one else is left to give it to, and never a second card for the same
        /// stat (a team MVP for kills already says what "Most kills" would).
        /// </summary>
        public static List<IMatchAward> Pick(IMatchResult result, IReadOnlyList<MatchAwardDefinition> awards,
            MatchAwardDefinition teamMvp, IMatchStats stats, int maxAwards)
        {
            var picked = new List<IMatchAward>();
            if (result == null || stats == null || maxAwards <= 0)
                return picked;

            var awarded = new HashSet<int>();
            var shown = new HashSet<(string, int)>();
            if (result.IsTeamResult && teamMvp != null)
            {
                foreach (var team in result.Entries)
                {
                    if (picked.Count >= maxAwards)
                        break;
                    if (TryBest(teamMvp, team.Pilots, stats, out var pilot, out float value))
                    {
                        picked.Add(new TeamMvpAward(teamMvp.Title(team.Name), pilot, teamMvp.Detail(value), team.Name, team.Color));
                        awarded.Add(pilot.Id);
                        shown.Add((teamMvp.StatId, pilot.Id));
                    }
                }
            }

            var everyone = new List<ResultPilot>();
            foreach (var entry in result.Entries)
                everyone.AddRange(entry.Pilots);

            // First pass gives each award to the best pilot without one yet; leftovers go to the overall best.
            var deferred = new List<(MatchAwardDefinition Award, ResultPilot Pilot, float Value)>();
            if (awards != null)
            {
                foreach (var award in awards)
                {
                    if (award == null || picked.Count >= maxAwards)
                        continue;
                    if (!TryBest(award, everyone, stats, out var pilot, out float value) || shown.Contains((award.StatId, pilot.Id)))
                        continue;
                    if (awarded.Contains(pilot.Id))
                    {
                        deferred.Add((award, pilot, value));
                        continue;
                    }
                    picked.Add(new MatchAward(award.Title(), pilot, award.Detail(value)));
                    awarded.Add(pilot.Id);
                    shown.Add((award.StatId, pilot.Id));
                }
            }
            foreach (var (award, pilot, value) in deferred)
            {
                if (picked.Count >= maxAwards)
                    break;
                picked.Add(new MatchAward(award.Title(), pilot, award.Detail(value)));
            }
            return picked;
        }

        // The single best pilot for an award; false on a tie for best or when nobody qualifies.
        private static bool TryBest(MatchAwardDefinition award, IReadOnlyList<ResultPilot> pilots, IMatchStats stats,
            out ResultPilot best, out float bestValue)
        {
            best = default;
            bestValue = 0f;
            bool found = false;
            bool tied = false;
            foreach (var pilot in pilots)
            {
                if (!stats.TryGetStat(award.StatId, pilot.Id, out float value))
                    continue;
                if (!found || award.IsBetter(value, bestValue))
                {
                    best = pilot;
                    bestValue = value;
                    found = true;
                    tied = false;
                }
                else if (Mathf.Approximately(value, bestValue))
                {
                    tied = true;
                }
            }
            return found && !tied && award.Qualifies(bestValue);
        }
    }
}
