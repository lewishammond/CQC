using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace CQC.Game.Playlists.Save
{
    /// <summary>Converts playlists to and from <see cref="PlaylistSaveData"/> JSON.</summary>
    public static class PlaylistSerializer
    {
        /// <summary>File inside each playlist save.</summary>
        public const string FileName = "playlist";
        public const string SaveNamePrefix = "playlist-";
        // Platform Toolkit save names are [a-z0-9-] and some platforms cap the length, so keep them short.
        public const int MaxSaveNameLength = 32;

        public static PlaylistSaveData ToSaveData(Playlist playlist, DateTime savedAtUtc)
        {
            if (playlist == null)
                throw new ArgumentNullException(nameof(playlist));

            var data = new PlaylistSaveData {
                name = playlist.Name,
                savedAt = savedAtUtc.ToString("o", CultureInfo.InvariantCulture)
            };
            foreach (var entry in playlist.Entries) {
                if (string.IsNullOrEmpty(entry.Mode.ContentId))
                    Debug.LogWarning($"[Playlist] '{entry.Mode.Name}' has no content ID; run CQC/Content/Sync Content IDs.", entry.Mode);
                if (entry.Map != null && (string.IsNullOrEmpty(entry.Map.ContentId) || string.IsNullOrEmpty(entry.Variant.ContentId)))
                    Debug.LogWarning($"[Playlist] '{entry.Map.name}' or '{entry.Variant.name}' has no content ID; run CQC/Content/Sync Content IDs.", entry.Map);

                data.entries.Add(new PlaylistSaveData.Entry {
                    mode = entry.Mode.ContentId,
                    map = entry.Map != null ? entry.Map.ContentId : string.Empty,
                    variant = entry.Variant != null ? entry.Variant.ContentId : string.Empty,
                    modeName = entry.Mode.Name,
                    mapName = entry.Map != null ? $"{entry.Map.DisplayName} ({entry.Variant.VariantName})" : "Random"
                });
            }
            return data;
        }

        public static string ToJson(Playlist playlist, DateTime savedAtUtc)
            => JsonUtility.ToJson(ToSaveData(playlist, savedAtUtc), true);

        public static byte[] ToBytes(Playlist playlist, DateTime savedAtUtc)
            => Encoding.UTF8.GetBytes(ToJson(playlist, savedAtUtc));

        /// <summary>
        /// Rebuilds a playlist. Entries whose content can't be found, or that no longer share a player count with the
        /// rest, are skipped, described in <paramref name="warnings"/> and listed in <paramref name="skipped"/>. Returns
        /// false only for unreadable data.
        /// </summary>
        public static bool TryFromJson(string json, IPlaylistContentResolver resolver, out Playlist playlist, List<string> warnings = null,
            List<SkippedPlaylistEntry> skipped = null)
        {
            if (resolver == null)
                throw new ArgumentNullException(nameof(resolver));

            playlist = null;
            PlaylistSaveData data;
            try {
                data = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<PlaylistSaveData>(json);
            } catch (ArgumentException e) {
                warnings?.Add($"Unreadable playlist: {e.Message}");
                return false;
            }
            if (data == null || data.entries == null) {
                warnings?.Add("Unreadable playlist: empty data.");
                return false;
            }
            if (data.version > PlaylistSaveData.CurrentVersion)
                warnings?.Add($"Playlist was saved by a newer version ({data.version}); reading what is understood.");

            playlist = new Playlist { Name = data.name };
            foreach (var saved in data.entries) {
                if (saved == null)
                    continue;
                if (!resolver.TryGetMode(saved.mode, out var mode)) {
                    warnings?.Add($"Skipped '{saved.modeName}': game mode not found.");
                    skipped?.Add(new SkippedPlaylistEntry(saved.modeName, saved.mapName, PlaylistSkipReason.Missing));
                    continue;
                }
                Maps.Map map = null;
                Maps.MapVariant variant = null;
                if (!string.IsNullOrEmpty(saved.map)
                    && (!resolver.TryGetMap(mode, saved.map, out map) || !resolver.TryGetMapVariant(mode, map, saved.variant, out variant))) {
                    // Dev-only and other unlisted maps aren't offered by the mode in this build, so they land here too.
                    warnings?.Add($"Skipped '{saved.modeName}' on '{saved.mapName}': map not offered in this build.");
                    skipped?.Add(new SkippedPlaylistEntry(saved.modeName, saved.mapName, PlaylistSkipReason.Unavailable));
                    continue;
                }
                if (PlaylistRules.RangeOf(mode, map).IsEmpty) {
                    warnings?.Add($"Skipped '{saved.modeName}' on '{saved.mapName}': no map it can be played on in this build.");
                    skipped?.Add(new SkippedPlaylistEntry(saved.modeName, saved.mapName, PlaylistSkipReason.Unavailable));
                    continue;
                }
                if (!playlist.CanAdd(mode, map)) {
                    warnings?.Add($"Skipped '{saved.modeName}' on '{saved.mapName}': player counts don't match the rest.");
                    skipped?.Add(new SkippedPlaylistEntry(saved.modeName, saved.mapName, PlaylistSkipReason.PlayerCounts));
                    continue;
                }
                playlist.Add(mode, map, variant);
            }
            return true;
        }

        /// <summary>Reads just the name, entry count and save time, for listing saves. False for unreadable data.</summary>
        public static bool TryReadInfo(byte[] bytes, string id, PlaylistSource source, out SavedPlaylistInfo info)
        {
            info = null;
            PlaylistSaveData data;
            try {
                data = bytes == null || bytes.Length == 0 ? null : JsonUtility.FromJson<PlaylistSaveData>(Encoding.UTF8.GetString(bytes));
            } catch (ArgumentException) {
                return false;
            }
            if (data == null || data.entries == null)
                return false;
            DateTime? savedAt = DateTime.TryParse(data.savedAt, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var parsed)
                ? parsed
                : null;
            info = new SavedPlaylistInfo(id, data.name, data.entries.Count, savedAt, source);
            return true;
        }

        public static bool TryFromBytes(byte[] bytes, IPlaylistContentResolver resolver, out Playlist playlist, List<string> warnings = null,
            List<SkippedPlaylistEntry> skipped = null)
            => TryFromJson(bytes != null ? Encoding.UTF8.GetString(bytes) : null, resolver, out playlist, warnings, skipped);

        /// <summary>
        /// A Platform Toolkit save name for <paramref name="displayName"/>: "playlist-" plus a lowercase [a-z0-9-] slug,
        /// with "-2", "-3"… appended when it is already in <paramref name="existing"/>.
        /// </summary>
        public static string ToSaveName(string displayName, ICollection<string> existing = null)
        {
            var slug = new StringBuilder();
            bool lastWasHyphen = true;
            foreach (char raw in displayName ?? string.Empty) {
                char c = char.ToLowerInvariant(raw);
                if (c is >= 'a' and <= 'z' or >= '0' and <= '9') {
                    slug.Append(c);
                    lastWasHyphen = false;
                } else if (!lastWasHyphen) {
                    slug.Append('-');
                    lastWasHyphen = true;
                }
            }
            string body = slug.ToString().Trim('-');
            if (body.Length == 0)
                body = "untitled";

            const int suffixRoom = 3;
            int maxBody = MaxSaveNameLength - SaveNamePrefix.Length - suffixRoom;
            if (body.Length > maxBody)
                body = body.Substring(0, maxBody).TrimEnd('-');

            string name = SaveNamePrefix + body;
            if (existing == null || !existing.Contains(name))
                return name;
            for (int i = 2; i < 100; i++) {
                string candidate = $"{name}-{i}";
                if (!existing.Contains(candidate))
                    return candidate;
            }
            return $"{name}-{DateTime.UtcNow.Ticks % 100}";
        }
    }
}
