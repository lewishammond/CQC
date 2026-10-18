using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.MatchResults
{
    /// <summary>Everything the results screen shows after one match.</summary>
    public sealed class MatchResultsReport
    {
        public string ModeName;
        /// <summary>The mode's theme colour, for frames, accents and the dim.</summary>
        public Color ThemeColor;
        public Sprite ModeIcon;
        public IMatchResult Result;
        /// <summary>Playlist totals including this match; null outside a playlist.</summary>
        public IPlaylistStandings Standings;
        /// <summary>Highlights from this match, shown as cards after the scores; null or empty for none.</summary>
        public IReadOnlyList<IMatchAward> Awards;
        /// <summary>The playlist's next match, shown last; null after the last match or outside a playlist.</summary>
        public INextMatchPreview NextMatch;
        /// <summary>The playlist's matches after <see cref="NextMatch"/>, in order, shown smaller beneath it; null or empty for none.</summary>
        public IReadOnlyList<INextMatchPreview> LaterMatches;
        /// <summary>
        /// After a playlist's last match: each champion's best moment (e.g. "Best match: Deathmatch, 14 kills"),
        /// matched to them by pilot id. Null or missing entries show none.
        /// </summary>
        public IReadOnlyList<IMatchAward> ChampionHighlights;
    }

    /// <summary>
    /// Where the results screen gets its data. Implement it over the real match flow; the debug scene ships a mock and
    /// a live-scoreboard source.
    /// </summary>
    public interface IMatchResultsSource
    {
        /// <summary>False when there is nothing to show (e.g. no match has been played).</summary>
        bool TryGetReport(out MatchResultsReport report);
    }
}
