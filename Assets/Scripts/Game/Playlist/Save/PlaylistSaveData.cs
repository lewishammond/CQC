using System;
using System.Collections.Generic;

namespace CQC.Game.Playlists.Save
{
    /// <summary>On-disk form of a <see cref="Playlist"/>. Content is referenced by stable content IDs.</summary>
    [Serializable]
    public sealed class PlaylistSaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string name;
        /// <summary>UTC, round-trip ("o") format.</summary>
        public string savedAt;
        public List<Entry> entries = new();

        [Serializable]
        public sealed class Entry
        {
            /// <summary><see cref="GameModes.GameModeDescription.ContentId"/>.</summary>
            public string mode;
            /// <summary><see cref="Maps.Map.ContentId"/>, or empty for a random map.</summary>
            public string map;
            /// <summary><see cref="Maps.MapVariant.ContentId"/>, or empty for a random map.</summary>
            public string variant;
            /// <summary>Names at save time; only for reading the file and for warnings when content is missing.</summary>
            public string modeName;
            public string mapName;
        }
    }
}
