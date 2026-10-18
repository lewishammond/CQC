namespace CQC.Game.MatchResults
{
    /// <summary>Where the playlist leader stands with matches still to play.</summary>
    public enum LeaderState
    {
        /// <summary>Still catchable, or the lead is shared, or the playlist is over.</summary>
        Open,
        /// <summary>Winning the next match wins the playlist.</summary>
        MatchPoint,
        /// <summary>Nobody can catch the leader any more.</summary>
        Uncatchable,
    }

    /// <summary>Talking points the standings can call out between matches.</summary>
    public static class PlaylistInsights
    {
        /// <summary>
        /// The leader's state. Uncatchable when the lead beats what 2nd could gain from every match left; match point
        /// when winning the next match (with 2nd coming second) would make it so.
        /// </summary>
        public static LeaderState Leader(IPlaylistStandings standings)
        {
            if (standings == null || standings.Rows.Count < 2 || standings.IsComplete)
                return LeaderState.Open;
            int lead = standings.Rows[0].Total - standings.Rows[1].Total;
            if (lead <= 0)
                return LeaderState.Open;

            int remaining = standings.MatchCount - standings.MatchesPlayed;
            int best = standings.PointsFor(1);
            if (lead > remaining * best)
                return LeaderState.Uncatchable;
            if (lead + best - standings.PointsFor(2) > (remaining - 1) * best)
                return LeaderState.MatchPoint;
            return LeaderState.Open;
        }

        /// <summary>
        /// The closest race near the top: the highest pair of neighbouring pilots within <paramref name="within"/>
        /// points of each other (but not tied). False when nobody is that close, or the playlist is over.
        /// </summary>
        public static bool TryGetRivalry(IPlaylistStandings standings, int within, out IPlaylistStanding chaser,
            out IPlaylistStanding ahead, out int gap)
        {
            chaser = ahead = null;
            gap = 0;
            if (standings == null || standings.IsComplete)
                return false;
            for (int i = 1; i < standings.Rows.Count; i++)
            {
                int difference = standings.Rows[i - 1].Total - standings.Rows[i].Total;
                if (difference > 0 && difference <= within)
                {
                    ahead = standings.Rows[i - 1];
                    chaser = standings.Rows[i];
                    gap = difference;
                    return true;
                }
            }
            return false;
        }
    }
}
