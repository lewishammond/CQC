namespace CQC.Game.Playlists.Save
{
    public enum PlaylistSkipReason
    {
        /// <summary>The game mode isn't in this build's content at all.</summary>
        Missing,
        /// <summary>The mode exists but the saved map, or every map Random could pick, isn't offered in this build.</summary>
        Unavailable,
        /// <summary>Playable, but shares no player count with the entries before it.</summary>
        PlayerCounts
    }

    /// <summary>A saved entry that couldn't be loaded, with the names recorded at save time.</summary>
    public readonly struct SkippedPlaylistEntry
    {
        public string ModeName { get; }
        public string MapName { get; }
        public PlaylistSkipReason Reason { get; }

        public SkippedPlaylistEntry(string modeName, string mapName, PlaylistSkipReason reason)
        {
            ModeName = modeName ?? string.Empty;
            MapName = mapName ?? string.Empty;
            Reason = reason;
        }
    }
}
