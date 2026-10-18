using System.Collections.Generic;
using CQC.Game.GameModes;
using UnityEngine;

namespace CQC.Game.MatchResults
{
    /// <summary>One line of a match's results: a single pilot, or a team and its pilots.</summary>
    public interface IMatchResultEntry
    {
        /// <summary>The pilot's callsign, or the team's name.</summary>
        string Name { get; }

        /// <summary>The pilot's or team's colour.</summary>
        Color Color { get; }

        /// <summary>The pilot, or every pilot on the team. Never empty.</summary>
        IReadOnlyList<ResultPilot> Pilots { get; }

        bool IsTeam { get; }

        /// <summary>The score, in the units of the result's <see cref="MatchScoreFormat"/>.</summary>
        float Value { get; }

        /// <summary>Didn't finish the course, or ran out of lives.</summary>
        bool IsOut { get; }

        /// <summary>1 for the winner. Entries that tie share a placement (1, 1, 3).</summary>
        int Placement { get; }
    }

    /// <summary>A finished match's scores, ranked. What the results screen shows for the match itself.</summary>
    public interface IMatchResult
    {
        MatchScoreFormat Format { get; }

        /// <summary>All pilots or all teams, best first, each with its <see cref="IMatchResultEntry.Placement"/>.</summary>
        IReadOnlyList<IMatchResultEntry> Entries { get; }

        bool IsTeamResult { get; }
    }
}
