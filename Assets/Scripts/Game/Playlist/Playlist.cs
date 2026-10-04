using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;

namespace CQC.Game.Playlists
{
    /// <summary>
    /// Ordered list of matches to play with the same group of players. Every entry must share at least one player
    /// count with the rest, so <see cref="PlayerRange"/> is never empty while the playlist has entries.
    /// </summary>
    public sealed class Playlist
    {
        private readonly List<PlaylistEntry> m_Entries = new();

        /// <summary>Raised after entries are added, removed or cleared.</summary>
        public event Action Changed;

        /// <summary>Player-facing name, set when the playlist is saved. Null until then.</summary>
        public string Name { get; set; }

        public IReadOnlyList<PlaylistEntry> Entries => m_Entries;
        public int Count => m_Entries.Count;
        public bool IsEmpty => m_Entries.Count == 0;
        public PlaylistEntry this[int index] => m_Entries[index];

        /// <summary>Player counts every entry allows. <see cref="Playlists.PlayerRange.Any"/> while empty.</summary>
        public PlayerRange PlayerRange {
            get {
                var range = PlayerRange.Any;
                foreach (var entry in m_Entries)
                    range = range.Intersect(entry.PlayerRange);
                return range;
            }
        }

        /// <param name="map">The chosen map, or null for a random map.</param>
        public bool CanAdd(GameModeDescription mode, Map map)
            => mode != null && PlayerRange.Overlaps(PlaylistRules.RangeOf(mode, map));

        public bool CanAdd(PlaylistEntry entry) => entry != null && PlayerRange.Overlaps(entry.PlayerRange);

        /// <exception cref="InvalidOperationException">The entry shares no player count with the playlist.</exception>
        public void Add(PlaylistEntry entry)
        {
            if (entry == null)
                throw new ArgumentNullException(nameof(entry));
            if (!CanAdd(entry))
                throw new InvalidOperationException(
                    $"'{entry.Mode.Name}' needs {entry.PlayerRange} players but the playlist allows {PlayerRange}.");

            m_Entries.Add(entry);
            Changed?.Invoke();
        }

        /// <param name="map">The chosen map, or null (with a null <paramref name="variant"/>) for a random map.</param>
        public PlaylistEntry Add(GameModeDescription mode, Map map, MapVariant variant)
        {
            var entry = new PlaylistEntry(mode, map, variant);
            Add(entry);
            return entry;
        }

        public void RemoveAt(int index)
        {
            m_Entries.RemoveAt(index);
            Changed?.Invoke();
        }

        /// <summary>Removes the newest entry. Returns false when empty.</summary>
        public bool RemoveLast()
        {
            if (m_Entries.Count == 0)
                return false;
            RemoveAt(m_Entries.Count - 1);
            return true;
        }

        public void Clear()
        {
            if (m_Entries.Count == 0 && Name == null)
                return;
            m_Entries.Clear();
            Name = null;
            Changed?.Invoke();
        }
    }
}
