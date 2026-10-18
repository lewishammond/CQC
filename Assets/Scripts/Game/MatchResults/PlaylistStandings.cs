using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.MatchResults
{
    /// <summary>Fixed points per placement: 1st, 2nd, 3rd... Placements past the end get the last value.</summary>
    [NoAutoStaticsCleanup] // Immutable default only.
    public sealed class PlacementPoints : IPlaylistScoring
    {
        public static readonly PlacementPoints Default = new(10, 6, 4, 2);

        private readonly int[] m_Points;

        public PlacementPoints(params int[] points)
        {
            if (points == null || points.Length == 0)
                throw new ArgumentException("Give at least one placement's points.", nameof(points));
            m_Points = (int[])points.Clone();
        }

        public int PointsFor(int placement, int entrants) => m_Points[Math.Clamp(placement - 1, 0, m_Points.Length - 1)];
    }

    /// <summary>
    /// The standard <see cref="IPlaylistStandings"/>. Modes score in different units, so each match gives pilots
    /// playlist points for their placement (<see cref="IPlaylistScoring"/>); in a team match every pilot on a team gets
    /// the team's points.
    /// </summary>
    public sealed class PlaylistStandings : IPlaylistStandings
    {
        private sealed class Standing : IPlaylistStanding
        {
            private readonly List<int> m_Placements = new();

            public ResultPilot Pilot { get; set; }
            public IReadOnlyList<int> MatchPlacements => m_Placements;
            public int Wins { get; private set; }

            // Pads matches this pilot missed with 0, then records their placement in match number match (0-based).
            public void SetPlacement(int match, int placement)
            {
                while (m_Placements.Count <= match)
                    m_Placements.Add(0);
                if (placement > 0 && m_Placements[match] == 0)
                {
                    m_Placements[match] = placement;
                    if (placement == 1)
                        Wins++;
                }
            }

            public int Total { get; set; }
            public int LastPoints { get; set; }
            public int PreviousTotal => Total - LastPoints;
            public int Placement { get; set; }
            public int PreviousPlacement { get; set; }
        }

        private readonly IPlaylistScoring m_Scoring;
        private readonly List<Standing> m_Rows = new();
        private readonly List<IPlaylistStanding> m_RowsView = new();
        private readonly List<IPlaylistStanding> m_PreviousView = new();

        public PlaylistStandings(int matchCount, IPlaylistScoring scoring = null)
        {
            if (matchCount < 1)
                throw new ArgumentOutOfRangeException(nameof(matchCount), "A playlist has at least one match.");

            MatchCount = matchCount;
            m_Scoring = scoring ?? PlacementPoints.Default;
        }

        public int MatchCount { get; }
        public int MatchesPlayed { get; private set; }
        public bool IsComplete => MatchesPlayed >= MatchCount;

        /// <summary>Leader first. Ties keep their previous order.</summary>
        public IReadOnlyList<IPlaylistStanding> Rows => m_RowsView;

        public IReadOnlyList<IPlaylistStanding> PreviousOrder => m_PreviousView;

        public int PointsFor(int placement) => m_Scoring.PointsFor(placement, m_Rows.Count);

        /// <summary>Adds a finished match's points.</summary>
        /// <exception cref="InvalidOperationException">Every match has already been recorded.</exception>
        public void Record(IMatchResult result)
        {
            if (result == null)
                throw new ArgumentNullException(nameof(result));
            if (IsComplete)
                throw new InvalidOperationException($"All {MatchCount} matches have already been recorded.");

            foreach (var row in m_Rows)
                row.LastPoints = 0;

            int entrants = result.Entries.Count;
            int match = MatchesPlayed;
            foreach (var entry in result.Entries)
            {
                int points = m_Scoring.PointsFor(entry.Placement, entrants);
                foreach (var pilot in entry.Pilots)
                {
                    var row = FindOrAdd(pilot);
                    row.Pilot = pilot;
                    row.LastPoints += points;
                    row.Total += points;
                    row.SetPlacement(match, entry.Placement);
                }
            }
            foreach (var row in m_Rows)
                row.SetPlacement(match, 0);
            MatchesPlayed++;

            // Previous order first, then the new order sorted from it, so a tie stays where it was.
            SortByTotal(previous: true);
            m_PreviousView.Clear();
            m_PreviousView.AddRange(m_Rows);
            SortByTotal(previous: false);
            m_RowsView.Clear();
            m_RowsView.AddRange(m_Rows);
        }

        private Standing FindOrAdd(ResultPilot pilot)
        {
            foreach (var row in m_Rows)
            {
                if (row.Pilot.Id == pilot.Id)
                    return row;
            }
            var added = new Standing { Pilot = pilot };
            m_Rows.Add(added);
            return added;
        }

        private void SortByTotal(bool previous)
        {
            var order = new List<(Standing Row, int Index)>(m_Rows.Count);
            for (int i = 0; i < m_Rows.Count; i++)
                order.Add((m_Rows[i], i));
            order.Sort((a, b) =>
            {
                int byTotal = TotalOf(b.Row, previous).CompareTo(TotalOf(a.Row, previous));
                return byTotal != 0 ? byTotal : a.Index.CompareTo(b.Index);
            });

            for (int i = 0; i < order.Count; i++)
            {
                var row = order[i].Row;
                bool tied = i > 0 && TotalOf(m_Rows[i - 1], previous) == TotalOf(row, previous);
                int placement = tied ? PlacementOf(m_Rows[i - 1], previous) : i + 1;
                m_Rows[i] = row;
                if (previous)
                    row.PreviousPlacement = placement;
                else
                    row.Placement = placement;
            }
        }

        private static int TotalOf(Standing row, bool previous) => previous ? row.PreviousTotal : row.Total;
        private static int PlacementOf(Standing row, bool previous) => previous ? row.PreviousPlacement : row.Placement;
    }
}
