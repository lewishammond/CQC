using UnityEngine;

namespace CQC.Game.MatchResults
{
    /// <summary>The playlist's next match, shown as a closing card that bridges into loading.</summary>
    public interface INextMatchPreview
    {
        string ModeName { get; }
        Sprite ModeIcon { get; }
        /// <summary>The next mode's theme colour; the screen hands over to it.</summary>
        Color ThemeColor { get; }
        /// <summary>The map's name; empty when the map is rolled at random.</summary>
        string MapName { get; }
        /// <summary>The map's preview; null when unknown or random.</summary>
        Sprite MapPreview { get; }
    }

    /// <summary>The standard <see cref="INextMatchPreview"/>.</summary>
    public sealed class NextMatchPreview : INextMatchPreview
    {
        public NextMatchPreview(string modeName, Sprite modeIcon, Color themeColor, string mapName, Sprite mapPreview)
        {
            ModeName = modeName ?? string.Empty;
            ModeIcon = modeIcon;
            ThemeColor = themeColor;
            MapName = mapName ?? string.Empty;
            MapPreview = mapPreview;
        }

        public string ModeName { get; }
        public Sprite ModeIcon { get; }
        public Color ThemeColor { get; }
        public string MapName { get; }
        public Sprite MapPreview { get; }
    }
}
