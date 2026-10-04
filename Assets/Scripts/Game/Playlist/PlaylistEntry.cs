using System;
using CQC.Game.GameModes;
using CQC.Game.Maps;

namespace CQC.Game.Playlists
{
    /// <summary>
    /// One match in a <see cref="Playlist"/>: a game mode and either a map with one of its variants, or "Random".
    /// The map is stored alongside the variant because maps can share variant assets.
    /// </summary>
    public sealed class PlaylistEntry
    {
        /// <summary>A random map, rolled when the match starts.</summary>
        public PlaylistEntry(GameModeDescription mode) : this(mode, null, null) { }

        /// <param name="map">The chosen map, or null for a random map rolled when the match starts.</param>
        /// <param name="variant">The chosen variant of <paramref name="map"/>; null exactly when <paramref name="map"/> is.</param>
        public PlaylistEntry(GameModeDescription mode, Map map, MapVariant variant)
        {
            Mode = mode != null ? mode : throw new ArgumentNullException(nameof(mode));
            if ((map == null) != (variant == null))
                throw new ArgumentException("A map and its variant are chosen together, or neither for a random map.");
            Map = map;
            Variant = variant;
        }

        public GameModeDescription Mode { get; }

        /// <summary>The chosen map, or null when <see cref="IsRandomMap"/>.</summary>
        public Map Map { get; }

        /// <summary>The chosen variant of <see cref="Map"/>, or null when <see cref="IsRandomMap"/>.</summary>
        public MapVariant Variant { get; }

        public bool IsRandomMap => Map == null;

        /// <summary>Player counts this entry can be played with; see <see cref="PlaylistRules.RangeOf(GameModeDescription, Map)"/>.</summary>
        public PlayerRange PlayerRange => PlaylistRules.RangeOf(Mode, Map);
    }
}
