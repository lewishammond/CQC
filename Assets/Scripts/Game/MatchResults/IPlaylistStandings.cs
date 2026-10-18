using System.Collections.Generic;

namespace CQC.Game.MatchResults
{
    /// <summary>One pilot's running playlist total, as of the latest match.</summary>
    public interface IPlaylistStanding
    {
        ResultPilot Pilot { get; }
        int Total { get; }

        /// <summary>Points the latest match gave.</summary>
        int LastPoints { get; }

        /// <summary>The total before the latest match.</summary>
        int PreviousTotal { get; }

        /// <summary>1 for the leader; tied totals share a placement.</summary>
        int Placement { get; }

        /// <summary>Placement before the latest match.</summary>
        int PreviousPlacement { get; }

        /// <summary>The pilot's placement in each recorded match, in order; 0 for a match they weren't in.</summary>
        IReadOnlyList<int> MatchPlacements { get; }

        /// <summary>Matches the pilot won (or shared first in).</summary>
        int Wins { get; }
    }

    /// <summary>Playlist scores across matches, as the results screen shows them after each match.</summary>
    public interface IPlaylistStandings
    {
        int MatchCount { get; }
        int MatchesPlayed { get; }

        /// <summary>The latest match was the playlist's last.</summary>
        bool IsComplete { get; }

        /// <summary>Leader first.</summary>
        IReadOnlyList<IPlaylistStanding> Rows { get; }

        /// <summary>The same rows in their order before the latest match.</summary>
        IReadOnlyList<IPlaylistStanding> PreviousOrder { get; }

        /// <summary>Points a match placement is worth in this playlist (1 for the winner).</summary>
        int PointsFor(int placement);
    }

    /// <summary>How many playlist points a match placement is worth. Swap it to change the playlist's scoring.</summary>
    public interface IPlaylistScoring
    {
        /// <param name="placement">1 for the winner.</param>
        /// <param name="entrants">Pilots, or teams in a team match, that took part.</param>
        int PointsFor(int placement, int entrants);
    }
}
