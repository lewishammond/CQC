using System.Collections.Generic;
using CQC.Game.Loading;
using CQC.Game.Localization;
using CQC.Game.MatchResults;
using CQC.Game.Playlists;

namespace CQC.Game.MatchEnd
{
    /// <summary>
    /// Adds the active playlist to a results report: records the match into the playlist's standings, and previews
    /// the matches still to come. Does nothing outside a playlist.
    /// </summary>
    public static class PlaylistResults
    {
        public static void AddTo(MatchResultsReport report)
        {
            var playlist = GameStartupInfo.CurrentPlaylist;
            if (report?.Result == null || playlist == null || playlist.IsEmpty)
                return;

            report.Standings = GameStartupInfo.RecordPlaylistResult(report.Result);
            int next = GameStartupInfo.PlaylistIndex + 1;
            if (next >= playlist.Count)
                return;

            report.NextMatch = Preview(playlist[next]);
            var later = new List<INextMatchPreview>();
            for (int i = next + 1; i < playlist.Count; i++)
                later.Add(Preview(playlist[i]));
            report.LaterMatches = later;
        }

        private static INextMatchPreview Preview(PlaylistEntry entry)
        {
            string mapName = entry.IsRandomMap
                ? TextTables.Ui("MapSelect.MapSelectController.randomThumbnailName")
                : entry.Variant.DisplayName;
            return new NextMatchPreview(entry.Mode.Name, entry.Mode.Icon, entry.Mode.ThemeColor, mapName,
                entry.IsRandomMap ? null : entry.Variant.Preview);
        }
    }
}
