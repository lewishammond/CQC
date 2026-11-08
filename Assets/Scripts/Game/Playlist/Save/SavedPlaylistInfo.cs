using System;

namespace CQC.Game.Playlists.Save
{
    public enum PlaylistSource
    {
        Local,
        Workshop
    }

    /// <summary>What a library knows about one saved playlist without loading its content.</summary>
    public sealed class SavedPlaylistInfo
    {
        /// <summary>Library-specific key: the save name for local saves, the published file ID for the Workshop.</summary>
        public string Id { get; }
        public string DisplayName { get; }
        public int EntryCount { get; }
        public DateTime? SavedAtUtc { get; }
        public PlaylistSource Source { get; }
        /// <summary>False while a Workshop item is still downloading.</summary>
        public bool IsReady { get; }

        public SavedPlaylistInfo(string id, string displayName, int entryCount, DateTime? savedAtUtc, PlaylistSource source, bool isReady = true)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DisplayName = displayName ?? string.Empty;
            EntryCount = entryCount;
            SavedAtUtc = savedAtUtc;
            Source = source;
            IsReady = isReady;
        }
    }
}
