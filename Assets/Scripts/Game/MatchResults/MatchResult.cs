using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using UnityEngine;

namespace CQC.Game.MatchResults
{
    /// <summary>The standard <see cref="IMatchResultEntry"/>; <see cref="MatchResult"/> gives it its placement.</summary>
    public sealed class MatchResultEntry : IMatchResultEntry
    {
        /// <summary>A pilot's own result.</summary>
        /// <param name="isOut">Didn't finish (<see cref="MatchScoreFormat.FinishTime"/>) or ran out of lives.</param>
        /// <param name="tiebreak">Breaks equal scores, higher first, e.g. seconds survived before running out of lives.</param>
        public MatchResultEntry(ResultPilot pilot, float value, bool isOut = false, float tiebreak = 0f)
            : this(pilot.Name, pilot.Color, new[] { pilot }, false, value, isOut, tiebreak)
        {
        }

        /// <summary>A team's result, shared by every pilot in <paramref name="pilots"/>.</summary>
        public MatchResultEntry(string teamName, Color teamColor, IReadOnlyList<ResultPilot> pilots, float value,
            bool isOut = false, float tiebreak = 0f)
            : this(teamName, teamColor, pilots, true, value, isOut, tiebreak)
        {
        }

        private MatchResultEntry(string name, Color color, IReadOnlyList<ResultPilot> pilots, bool isTeam, float value,
            bool isOut, float tiebreak)
        {
            if (pilots == null || pilots.Count == 0)
                throw new ArgumentException("A result needs at least one pilot.", nameof(pilots));

            Name = name ?? string.Empty;
            Color = color;
            Pilots = pilots;
            IsTeam = isTeam;
            Value = value;
            IsOut = isOut;
            Tiebreak = tiebreak;
        }

        public string Name { get; }
        public Color Color { get; }
        public IReadOnlyList<ResultPilot> Pilots { get; }
        public bool IsTeam { get; }
        public float Value { get; }
        public bool IsOut { get; }

        /// <summary>Breaks equal scores, higher first.</summary>
        public float Tiebreak { get; }

        public int Placement { get; internal set; }
    }

    /// <summary>
    /// The standard <see cref="IMatchResult"/>: ranks its entries for the format (most first, or fastest first for
    /// <see cref="MatchScoreFormat.FinishTime"/>; out entries last). Tied entries share a placement.
    /// </summary>
    public sealed class MatchResult : IMatchResult
    {
        private readonly List<IMatchResultEntry> m_Entries = new();

        public MatchResult(MatchScoreFormat format, IEnumerable<MatchResultEntry> entries)
        {
            if (entries == null)
                throw new ArgumentNullException(nameof(entries));

            Format = format;
            // Stable, so tied entries keep the order they were given in.
            var order = new List<(MatchResultEntry Entry, int Index)>();
            foreach (var entry in entries)
                order.Add((entry ?? throw new ArgumentException("Entries can't be null.", nameof(entries)), order.Count));
            if (order.Count == 0)
                throw new ArgumentException("A result needs at least one entry.", nameof(entries));

            IsTeamResult = order[0].Entry.IsTeam;
            foreach (var (entry, _) in order)
            {
                if (entry.IsTeam != IsTeamResult)
                    throw new ArgumentException("Entries must be all pilots or all teams.", nameof(entries));
            }

            order.Sort((a, b) =>
            {
                int byScore = Compare(format, a.Entry, b.Entry);
                return byScore != 0 ? byScore : a.Index.CompareTo(b.Index);
            });

            for (int i = 0; i < order.Count; i++)
            {
                var entry = order[i].Entry;
                bool tiedWithAbove = i > 0 && Compare(format, order[i - 1].Entry, entry) == 0;
                entry.Placement = tiedWithAbove ? order[i - 1].Entry.Placement : i + 1;
                m_Entries.Add(entry);
            }
        }

        public MatchScoreFormat Format { get; }
        public IReadOnlyList<IMatchResultEntry> Entries => m_Entries;
        public bool IsTeamResult { get; }

        /// <summary>Negative when <paramref name="a"/> ranks above <paramref name="b"/>; 0 when they tie.</summary>
        public static int Compare(MatchScoreFormat format, MatchResultEntry a, MatchResultEntry b)
        {
            // Out (no finish, no lives) always ranks below in (finished, alive).
            if (a.IsOut != b.IsOut)
                return a.IsOut ? 1 : -1;

            int byValue = 0;
            if (format == MatchScoreFormat.FinishTime)
            {
                // Pilots who didn't finish have no time to compare.
                if (!a.IsOut)
                    byValue = a.Value.CompareTo(b.Value);
            }
            else
            {
                byValue = b.Value.CompareTo(a.Value);
            }
            return byValue != 0 ? byValue : b.Tiebreak.CompareTo(a.Tiebreak);
        }

        /// <summary>The (first) winner of any result.</summary>
        public static IMatchResultEntry WinnerOf(IMatchResult result) => result.Entries[0];

        /// <summary>More than one entry of <paramref name="result"/> shares first place.</summary>
        public static bool IsDraw(IMatchResult result)
            => result.Entries.Count > 1 && result.Entries[1].Placement == 1;

        /// <summary>
        /// How full <paramref name="entry"/>'s score bar is, 0 to 1, where the best score in <paramref name="result"/>
        /// fills it. The fastest time fills it for <see cref="MatchScoreFormat.FinishTime"/>; out entries are empty.
        /// </summary>
        public static float BarFill(IMatchResult result, IMatchResultEntry entry)
        {
            if (result == null || entry == null || entry.IsOut)
                return 0f;

            if (result.Format == MatchScoreFormat.FinishTime)
            {
                float fastest = float.MaxValue;
                foreach (var other in result.Entries)
                {
                    if (!other.IsOut)
                        fastest = Mathf.Min(fastest, other.Value);
                }
                return entry.Value > 0f ? Mathf.Clamp01(fastest / entry.Value) : 1f;
            }

            float best = 0f;
            foreach (var other in result.Entries)
                best = Mathf.Max(best, other.Value);
            return best > 0f ? Mathf.Clamp01(entry.Value / best) : 0f;
        }
    }
}
