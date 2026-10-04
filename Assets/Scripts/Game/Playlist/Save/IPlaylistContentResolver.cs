using CQC.Game.GameModes;
using CQC.Game.Maps;

namespace CQC.Game.Playlists.Save
{
    /// <summary>Turns saved content IDs back into assets.</summary>
    public interface IPlaylistContentResolver
    {
        bool TryGetMode(string contentId, out GameModeDescription mode);

        /// <summary>Only maps <paramref name="mode"/> allows are found.</summary>
        bool TryGetMap(GameModeDescription mode, string contentId, out Map map);

        /// <summary>Only variants of <paramref name="map"/> that <paramref name="mode"/> allows are found.</summary>
        bool TryGetMapVariant(GameModeDescription mode, Map map, string contentId, out MapVariant variant);
    }

    /// <summary>
    /// Resolves through the <see cref="GameModeDatabase"/>; maps and variants are looked up in the mode's allowed maps, so no
    /// separate map database (which would pull every map's previews into Demo builds) is needed.
    /// </summary>
    public sealed class GameModeDatabaseResolver : IPlaylistContentResolver
    {
        private readonly GameModeDatabase m_Database;

        public GameModeDatabaseResolver(GameModeDatabase database)
        {
            m_Database = database != null ? database : throw new System.ArgumentNullException(nameof(database));
        }

        public bool TryGetMode(string contentId, out GameModeDescription mode)
        {
            if (!string.IsNullOrEmpty(contentId)) {
                foreach (var candidate in m_Database.GameModes) {
                    if (candidate != null && candidate.ContentId == contentId) {
                        mode = candidate;
                        return true;
                    }
                }
            }
            mode = null;
            return false;
        }

        public bool TryGetMap(GameModeDescription mode, string contentId, out Map map)
        {
            map = FindChoice(mode, contentId)?.Map;
            return map != null;
        }

        public bool TryGetMapVariant(GameModeDescription mode, Map map, string contentId, out MapVariant variant)
        {
            variant = null;
            var choice = map != null ? FindChoice(mode, map.ContentId) : null;
            if (choice != null && !string.IsNullOrEmpty(contentId))
                variant = choice.Variants.Find(v => v != null && v.ContentId == contentId);
            return variant != null;
        }

        private static MapChoice FindChoice(GameModeDescription mode, string mapContentId)
        {
            if (mode == null || string.IsNullOrEmpty(mapContentId))
                return null;
            var choices = new System.Collections.Generic.List<MapChoice>();
            mode.GetMapChoices(choices);
            return choices.Find(c => c.Map != null && c.Map.ContentId == mapContentId);
        }
    }
}
